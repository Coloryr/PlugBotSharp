using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GitHubCardPlugin;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Tests;

/// <summary>
/// GitHubCardPlugin：仓库解析、GitHub 接口、HTML 卡片、插件端到端
/// </summary>
public class GitHubCardPluginTests : ComponentTestBase
{
    private static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03];

    private const string RepoJson = """
        {
          "name": "Hello-World",
          "full_name": "octocat/Hello-World",
          "owner": {
            "login": "octocat",
            "avatar_url": "https://avatars.githubusercontent.com/u/583231?v=4"
          },
          "description": "My first repository",
          "html_url": "https://github.com/octocat/Hello-World",
          "stargazers_count": 1234,
          "forks_count": 56,
          "subscribers_count": 7,
          "open_issues_count": 8,
          "language": "C#",
          "license": { "spdx_id": "MIT", "name": "MIT License" },
          "topics": ["dotnet", "test"],
          "archived": false,
          "private": false,
          "default_branch": "main",
          "homepage": "",
          "created_at": "2020-01-01T00:00:00Z",
          "updated_at": "2024-01-01T00:00:00Z",
          "pushed_at": "2024-01-02T00:00:00Z",
          "size": 1024
        }
        """;

    [Theory]
    [InlineData("octocat/Hello-World", "octocat", "Hello-World")]
    [InlineData("https://github.com/octocat/Hello-World", "octocat", "Hello-World")]
    [InlineData("https://github.com/octocat/Hello-World/tree/main", "octocat", "Hello-World")]
    [InlineData("https://github.com/octocat/Hello-World/issues/1", "octocat", "Hello-World")]
    [InlineData("git@github.com:octocat/Hello-World.git", "octocat", "Hello-World")]
    [InlineData("github.com/octocat/Hello-World.git", "octocat", "Hello-World")]
    [InlineData("  octocat/Hello.World  ", "octocat", "Hello.World")]
    public void Repository_input_is_parsed(string input, string owner, string name)
    {
        Assert.True(GitHubRepoRef.TryParse(input, out var repo));
        Assert.Equal(owner, repo.Owner);
        Assert.Equal(name, repo.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Hello-World")]
    [InlineData("https://gitlab.com/octocat/Hello-World")]
    [InlineData("https://github.com/only-one")]
    [InlineData("octocat/Hello World")]
    [InlineData("../etc/passwd")]
    public void Invalid_repository_input_is_rejected(string input)
    {
        Assert.False(GitHubRepoRef.TryParse(input, out _));
    }

    [Theory]
    [InlineData("/gh octocat/Hello-World")]
    [InlineData("/github https://github.com/octocat/Hello-World")]
    [InlineData("/仓库 octocat/Hello-World")]
    public void Command_is_parsed(string text)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Render, command.Kind);
        Assert.Equal("octocat/Hello-World", command.Repo!.FullName);
    }

    [Theory]
    [InlineData("/gh readme octocat/Hello-World", "octocat/Hello-World")]
    [InlineData("/gh octocat/Hello-World readme", "octocat/Hello-World")]
    [InlineData("/gh readme https://github.com/octocat/Hello-World", "octocat/Hello-World")]
    public void Readme_command_is_parsed(string text, string fullName)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Readme, command.Kind);
        Assert.Equal(fullName, command.Repo!.FullName);
    }

    [Theory]
    [InlineData("/gh dark octocat/Hello-World", "dark")]
    [InlineData("/gh octocat/Hello-World light", "light")]
    [InlineData("/gh readme dark octocat/Hello-World", "dark")]
    [InlineData("/gh octocat/Hello-World readme light", "light")]
    public void Theme_token_is_parsed(string text, string theme)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(theme, command.Theme);
    }

    [Fact]
    public void Theme_token_can_be_used_with_last_repo_readme()
    {
        var command = GitHubCardCommandParser.Parse("/gh readme light", GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Readme, command.Kind);
        Assert.Null(command.Repo);
        Assert.Equal("light", command.Theme);
    }

    [Theory]
    [InlineData("/gh dark")]
    [InlineData("/gh dark light octocat/Hello-World")]
    [InlineData("/gh readme dark light")]
    public void Bad_theme_usage_is_rejected(string text)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Invalid, command.Kind);
    }

    [Fact]
    public void Readme_command_can_use_the_last_repo()
    {
        var command = GitHubCardCommandParser.Parse("/gh readme", GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Readme, command.Kind);
        Assert.Null(command.Repo);
    }

    [Theory]
    [InlineData("/gh")]
    [InlineData("/gh help")]
    [InlineData("/gh 帮助")]
    public void Empty_or_help_shows_usage(string text)
    {
        Assert.Equal(GitHubCardCommandKind.Help,
            GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads()).Kind);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("/ghx octocat/Hello-World")]
    [InlineData("/gh not-a-repo")]
    [InlineData("/gh octocat/Hello-World extra")]
    public void Other_or_invalid_messages_are_rejected(string text)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.NotEqual(GitHubCardCommandKind.Render, command.Kind);
    }

    [Fact]
    public void Longest_head_wins()
    {
        var command = GitHubCardCommandParser.Parse("/github octocat/Hello-World", ["/gh", "/github"]);

        Assert.Equal(GitHubCardCommandKind.Render, command.Kind);
    }

    [Fact]
    public void Text_is_extracted_from_a_list_message()
    {
        var text = GitHubCardText.Extract(new ListMessage(
            new MentionMessage("bot"),
            new TextMessage("/gh octocat/Hello-World")));

        Assert.Equal("/gh octocat/Hello-World", text.Trim());
    }

    [Fact]
    public async Task Client_reads_the_repository_and_headers()
    {
        var handler = new StubHandler(_ => Json(RepoJson));
        using var client = new GitHubRepoClient(handler);

        var info = await client.GetAsync("token123", new GitHubRepoRef("octocat", "Hello-World"), false, false, 5000);

        Assert.Equal("octocat/Hello-World", info.FullName);
        Assert.Equal("My first repository", info.Description);
        Assert.Equal(1234, info.Stars);
        Assert.Equal(56, info.Forks);
        Assert.Equal(7, info.Watchers);
        Assert.Equal(8, info.OpenIssues);
        Assert.Equal("C#", info.Language);
        Assert.Equal("MIT", info.License);
        Assert.Equal(new[] { "dotnet", "test" }, info.Topics);
        Assert.Equal("main", info.DefaultBranch);
        Assert.Equal("https://avatars.githubusercontent.com/u/583231?v=4", info.AvatarUrl);
        Assert.Equal("Bearer token123", handler.LastAuthorization);
        Assert.Equal("https://api.github.com/repos/octocat/Hello-World", handler.LastUri!.ToString());
    }

    [Fact]
    public async Task Client_fetches_rendered_readme_html()
    {
        var handler = new StubHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/readme", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<div class=\"markdown-body\"><h1>Hi</h1></div>",
                        Encoding.UTF8, "text/html")
                }
                : Json(RepoJson));

        using var client = new GitHubRepoClient(handler);

        var info = await client.GetAsync("", new GitHubRepoRef("octocat", "Hello-World"), false, true, 5000);

        Assert.Contains("<h1>Hi</h1>", info.ReadmeHtml);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Client_embeds_the_avatar_as_data_uri()
    {
        var handler = new StubHandler(request =>
            request.RequestUri!.Host == "avatars.githubusercontent.com"
                ? Image([1, 2, 3, 4], "image/png")
                : Json(RepoJson));

        using var client = new GitHubRepoClient(handler);

        var info = await client.GetAsync("", new GitHubRepoRef("octocat", "Hello-World"), true, false, 5000);

        Assert.StartsWith("data:image/png;base64,", info.AvatarDataUri);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Client_maps_http_errors()
    {
        using var notFound = new GitHubRepoClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        var notFoundError = await Assert.ThrowsAsync<GitHubApiException>(() => notFound.GetAsync(
            "", new GitHubRepoRef("a", "b"), false, false, 5000));

        Assert.Contains("不存在", notFoundError.Message);

        using var unauthorized = new GitHubRepoClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var unauthorizedError = await Assert.ThrowsAsync<GitHubApiException>(() => unauthorized.GetAsync(
            "", new GitHubRepoRef("a", "b"), false, false, 5000));

        Assert.Contains("Token", unauthorizedError.Message);
    }

    [Fact]
    public async Task Client_reports_rate_limits()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
        response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");

        using var client = new GitHubRepoClient(new StubHandler(_ => response));

        var error = await Assert.ThrowsAsync<GitHubApiException>(() => client.GetAsync(
            "", new GitHubRepoRef("a", "b"), false, false, 5000));

        Assert.Contains("限流", error.Message);
    }

    [Fact]
    public async Task Client_rejects_bad_json()
    {
        using var client = new GitHubRepoClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not json", Encoding.UTF8, "application/json")
        }));

        var error = await Assert.ThrowsAsync<GitHubApiException>(() => client.GetAsync(
            "", new GitHubRepoRef("a", "b"), false, false, 5000));

        Assert.Contains("格式", error.Message);
    }

    [Fact]
    public void Html_escapes_description_and_contains_links()
    {
        var info = SampleInfo() with { Description = "<script>alert(1)</script>" };
        var html = GitHubCardHtml.Build(info, new GitHubCardConfig(), new DateTimeOffset(2024, 1, 3, 0, 0, 0, TimeSpan.Zero));

        Assert.Contains("octocat", html);
        Assert.Contains("Hello-World", html);
        Assert.Contains("1.2k", html);
        Assert.Contains("https://github.com/octocat/Hello-World", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("dotnet", html);
        Assert.Contains("MIT", html);
    }

    [Fact]
    public void Html_supports_light_theme_and_letter_avatar()
    {
        var info = SampleInfo() with { AvatarDataUri = "" };
        var html = GitHubCardHtml.Build(info, new GitHubCardConfig { Theme = "light" }, DateTimeOffset.UtcNow);

        Assert.Contains("--bg:#f6f8fa", html);
        Assert.Contains("avatar-letter", html);
        Assert.Contains(">O<", html);
    }

    [Fact]
    public void Html_command_theme_overrides_config()
    {
        var info = SampleInfo() with
        {
            ReadmeHtml = "<div class=\"markdown-body\"><h1>标题</h1></div>"
        };
        var config = new GitHubCardConfig { Theme = "dark" };

        var card = GitHubCardHtml.Build(info, config, DateTimeOffset.UtcNow, "light");
        var readme = GitHubCardHtml.BuildReadme(info, config, "light");

        Assert.Contains("--bg:#f6f8fa", card);
        Assert.Contains("--bg:#f6f8fa", readme);
    }

    [Fact]
    public void Html_respects_topic_and_description_limits()
    {
        var info = SampleInfo() with { Description = "1234567890", Topics = ["one", "two"] };
        var html = GitHubCardHtml.Build(info, new GitHubCardConfig
        {
            MaxDescriptionLength = 4,
            ShowTopics = false
        }, DateTimeOffset.UtcNow);

        Assert.Contains("1234…", html);
        Assert.DoesNotContain(">one<", html);
        Assert.DoesNotContain(">two<", html);
    }

    [Fact]
    public void Html_renders_readme_as_a_separate_page()
    {
        var info = SampleInfo() with
        {
            ReadmeHtml = "<div class=\"markdown-body\"><h1>标题</h1><p>正文</p></div>"
        };

        var html = GitHubCardHtml.BuildReadme(info, new GitHubCardConfig { ReadmeMaxHeight = 500 });

        Assert.Contains("<div class=\"readme-card readme-page\">", html);
        Assert.Contains("<h1>标题</h1>", html);
        Assert.Contains("max-height:500px", html);
        Assert.Contains("readme-more", html);
    }

    [Fact]
    public void Html_card_and_readme_are_separate()
    {
        var info = SampleInfo() with
        {
            ReadmeHtml = "<div class=\"markdown-body\"><h1>标题</h1></div>"
        };

        var card = GitHubCardHtml.Build(info, new GitHubCardConfig(), DateTimeOffset.UtcNow);

        Assert.DoesNotContain("<div class=\"readme-card", card);

        var empty = GitHubCardHtml.BuildReadme(SampleInfo(), new GitHubCardConfig());

        Assert.Contains("没有 README", empty);
    }

    [Fact]
    public void Formatting_helpers_work()
    {
        var now = new DateTimeOffset(2024, 1, 10, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal("999", GitHubCardHtml.FormatCount(999));
        Assert.Equal("1.2k", GitHubCardHtml.FormatCount(1234));
        Assert.Equal("2.5m", GitHubCardHtml.FormatCount(2_500_000));
        Assert.Equal("2 天前", GitHubCardHtml.Relative(now.AddDays(-2), now));
        Assert.Equal("2.0 MB", GitHubCardHtml.FormatSize(2048));
        Assert.Equal("2.0 GB", GitHubCardHtml.FormatSize(2 * 1024 * 1024));
    }

    [Fact]
    public async Task Plugin_replies_with_an_image()
    {
        var client = new FakeClient();
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat/Hello-World");

            var image = Assert.IsType<ImageFileMessage>(Assert.Single(replies));

            Assert.True(File.Exists(image.File));
            Assert.Equal(PngBytes, File.ReadAllBytes(image.File));
            Assert.Contains("octocat/Hello-World", renderer.LastHtml);
            Assert.Contains("Hello-World", renderer.LastHtml);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_renders_readme_as_a_second_image()
    {
        var client = new FakeClient
        {
            Repo = SampleInfo() with
            {
                ReadmeHtml = "<div class=\"markdown-body\"><h1>README 标题</h1></div>"
            }
        };
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var image = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh readme octocat/Hello-World")));

            Assert.True(client.LastIncludeReadme);
            Assert.Contains("README 标题", renderer.LastHtml);
            Assert.Contains("readme-", Path.GetFileName(image.File));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_default_command_renders_card_only()
    {
        var client = new FakeClient
        {
            Repo = SampleInfo() with
            {
                ReadmeHtml = "<div class=\"markdown-body\"><h1>README 标题</h1></div>"
            }
        };
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var image = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat/Hello-World")));

            Assert.False(client.LastIncludeReadme);
            Assert.DoesNotContain("README 标题", renderer.LastHtml);
            Assert.Contains("card-", Path.GetFileName(image.File));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_uses_the_command_theme()
    {
        var client = new FakeClient();
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            await SendAsync(plugin, "/gh light octocat/Hello-World");

            Assert.Contains("--bg:#f6f8fa", renderer.LastHtml);

            await SendAsync(plugin, "/gh dark octocat/Hello-World");

            Assert.Contains("--bg:#0d1117", renderer.LastHtml);
            Assert.Equal(2, client.Calls);
            Assert.Equal(2, renderer.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_readme_uses_the_command_theme()
    {
        var client = new FakeClient
        {
            Repo = SampleInfo() with
            {
                ReadmeHtml = "<div class=\"markdown-body\"><h1>README 标题</h1></div>"
            }
        };
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            await SendAsync(plugin, "/gh readme light octocat/Hello-World");

            Assert.Contains("--bg:#f6f8fa", renderer.LastHtml);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_readme_command_uses_the_last_repo()
    {
        var client = new FakeClient
        {
            Repo = SampleInfo() with
            {
                ReadmeHtml = "<div class=\"markdown-body\"><h1>README 标题</h1></div>"
            }
        };
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);
        var uuid = Guid.NewGuid();

        try
        {
            Assert.NotEmpty(await SendAsync(plugin, "/gh octocat/Hello-World", uuid: uuid));

            var image = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh readme", uuid: uuid)));

            Assert.Equal(2, client.Calls);
            Assert.Contains("README 标题", renderer.LastHtml);
            Assert.Contains("readme-", Path.GetFileName(image.File));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_a_missing_readme()
    {
        var client = new FakeClient { Repo = SampleInfo() };
        var plugin = CreatePlugin(client, new FakeRenderer());

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(
                await SendAsync(plugin, "/gh readme octocat/Hello-World"))).Text;

            Assert.Contains("没有 README", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reuses_cached_images()
    {
        var client = new FakeClient();
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var first = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat/Hello-World", sender: "a", uuid: Guid.NewGuid())));

            var second = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat/Hello-World", sender: "b", uuid: Guid.NewGuid())));

            Assert.Equal(first.File, second.File);
            Assert.Equal(1, client.Calls);
            Assert.Equal(1, renderer.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_github_errors()
    {
        var client = new FakeClient { Error = new GitHubApiException("仓库不存在，或者没有访问权限") };
        var plugin = CreatePlugin(client, new FakeRenderer());

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh a/b"))).Text;

            Assert.Contains("获取仓库失败", text);
            Assert.Contains("不存在", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_render_errors()
    {
        var renderer = new FakeRenderer { Error = new HtmlRenderException("没有找到 WebView2 运行时") };
        var plugin = CreatePlugin(new FakeClient(), renderer);

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh octocat/Hello-World"))).Text;

            Assert.Contains("图片渲染失败", text);
            Assert.Contains("WebView2", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_replies_with_help_and_rejects_bad_input()
    {
        var client = new FakeClient();
        var plugin = CreatePlugin(client, new FakeRenderer());

        try
        {
            Assert.Contains("用法", Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh"))).Text);
            Assert.Contains("不合法", Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh nope"))).Text);
            Assert.Equal(0, client.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_cooldown_blocks_repeat_queries()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer(),
            map => ((ConfigIntMap)map["CooldownSeconds"]).Value = 60);
        var uuid = Guid.NewGuid();

        try
        {
            Assert.NotEmpty(await SendAsync(plugin, "/gh octocat/Hello-World", uuid: uuid));

            var text = Assert.IsType<TextMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat/Hello-World", uuid: uuid))).Text;

            Assert.Contains("频繁", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Disabled_plugin_is_silent()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer());

        try
        {
            Assert.True(plugin.Disable());
            Assert.Empty(await SendAsync(plugin, "/gh octocat/Hello-World"));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Config_is_persisted()
    {
        var directory = Path.Combine(Root, "githubcard-" + Guid.NewGuid().ToString("N"));
        var first = new GitHubCardPlugin.PluginMain();

        Assert.True(first.Init(directory));

        var map = first.ConfigMap();

        ((ConfigIntMap)map["Width"]).Value = 1100;
        ((ConfigEnumMap)map["Theme"]).Value = "light";
        first.UpdateMap(map);

        var second = new GitHubCardPlugin.PluginMain();

        Assert.True(second.Init(directory));

        Assert.Equal(1100, second.Config.Width);
        Assert.Equal("light", second.Config.Theme);
    }

    [Fact]
    public void Plugin_declares_states()
    {
        var plugin = new GitHubCardPlugin.PluginMain();

        plugin.Init(Path.Combine(Root, "githubcard-states-" + Guid.NewGuid().ToString("N")));
        plugin.RegisterEventHook(new ComponentRegister(plugin, "githubcard"));

        try
        {
            var states = StateRegistry.Get(plugin);

            Assert.True(states.ContainsKey("queries"));
            Assert.True(states.ContainsKey("renders"));
            Assert.True(states.ContainsKey("cache_hits"));
            Assert.True(states.ContainsKey("failures"));
            Assert.True(states.ContainsKey("last_repo"));
            Assert.True(states.ContainsKey("repos"));
        }
        finally
        {
            EventManager.Unregister(plugin);
        }
    }

    /// <summary>
    /// 建一个用临时目录的插件，默认关掉冷却
    /// </summary>
    private GitHubCardPlugin.PluginMain CreatePlugin(FakeClient client, FakeRenderer renderer,
        Action<Dictionary<string, ConfigMap>>? configure = null)
    {
        var plugin = new GitHubCardPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "githubcard-" + Guid.NewGuid().ToString("N"))));

        var map = plugin.ConfigMap();

        ((ConfigIntMap)map["CooldownSeconds"]).Value = 0;
        configure?.Invoke(map);
        plugin.UpdateMap(map);

        plugin.ClientOverride = client;
        plugin.RendererOverride = renderer;

        Assert.True(plugin.Enable());

        return plugin;
    }

    /// <summary>
    /// 发一条消息，收下所有回复
    /// </summary>
    private static async Task<List<BaseMessage>> SendAsync(GitHubCardPlugin.PluginMain plugin, string text,
        string sender = "tester", Guid? uuid = null)
    {
        var replies = new List<BaseMessage>();
        var message = new ProxyMessage
        {
            Id = "qq",
            Uuid = uuid ?? Guid.NewGuid(),
            SenderType = MessageSenderType.Group,
            Sender = sender,
            Target = "group",
            Message = new TextMessage(text)
        };

        await plugin.HandleAsync(message, reply =>
        {
            lock (replies)
            {
                replies.Add(reply);
            }

            return Task.CompletedTask;
        }).WaitAsync(TimeSpan.FromSeconds(10));

        return replies;
    }

    /// <summary>
    /// 造一个仓库信息
    /// </summary>
    private static GitHubRepoInfo SampleInfo()
    {
        return new GitHubRepoInfo(
            "octocat",
            "Hello-World",
            "octocat/Hello-World",
            "My first repository",
            "https://github.com/octocat/Hello-World",
            "https://avatars.githubusercontent.com/u/583231?v=4",
            "data:image/png;base64,AAAA",
            1234,
            56,
            7,
            8,
            "C#",
            "MIT",
            ["dotnet", "test"],
            false,
            false,
            "main",
            "",
            new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero),
            1024,
            "");
    }

    /// <summary>
    /// 假的 GitHub 客户端
    /// </summary>
    private sealed class FakeClient : IGitHubRepoClient
    {
        public int Calls { get; private set; }

        public GitHubRepoInfo Repo { get; init; } = SampleInfo();

        public Exception? Error { get; init; }

        public bool LastIncludeReadme { get; private set; }

        public Task<GitHubRepoInfo> GetAsync(string accessToken, GitHubRepoRef repo, bool fetchAvatar,
            bool includeReadme, int timeoutMs, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastIncludeReadme = includeReadme;

            return Error is null
                ? Task.FromResult(Repo)
                : Task.FromException<GitHubRepoInfo>(Error);
        }
    }

    /// <summary>
    /// 假的渲染器
    /// </summary>
    private sealed class FakeRenderer : IHtmlRenderer
    {
        public int Calls { get; private set; }

        public string? LastHtml { get; private set; }

        public Exception? Error { get; init; }

        public Task<byte[]> RenderPngAsync(string html, int width, int maxHeight, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastHtml = html;

            return Error is null ? Task.FromResult(PngBytes) : Task.FromException<byte[]>(Error);
        }

        public void Dispose()
        {
        }
    }

    /// <summary>
    /// 测试用的 HTTP 处理器
    /// </summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        public int Calls { get; private set; }

        public Uri? LastUri { get; private set; }

        public string? LastAuthorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            LastAuthorization = request.Headers.TryGetValues("Authorization", out var values)
                ? values.FirstOrDefault()
                : null;

            return Task.FromResult(_handler(request));
        }
    }

    /// <summary>
    /// JSON 响应
    /// </summary>
    private static HttpResponseMessage Json(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    /// <summary>
    /// 图片响应
    /// </summary>
    private static HttpResponseMessage Image(byte[] bytes, string type)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }
}
