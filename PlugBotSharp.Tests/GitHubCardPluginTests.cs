using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GitHubCardPlugin;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;
using PlugBotSharp.QQLib;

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

    private const string UserJson = """
        {
          "login": "octocat",
          "id": 583231,
          "name": "The Octocat",
          "avatar_url": "https://avatars.githubusercontent.com/u/583231?v=4",
          "html_url": "https://github.com/octocat",
          "bio": "GitHub mascot",
          "company": "@github",
          "blog": "https://github.blog",
          "location": "San Francisco",
          "twitter_username": "octocat",
          "type": "User",
          "followers": 1234,
          "following": 56,
          "public_repos": 78,
          "public_gists": 9,
          "created_at": "2011-01-25T00:00:00Z",
          "updated_at": "2024-01-01T00:00:00Z",
          "hireable": true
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
    [InlineData("/gh octocat/Hello-World dark", "dark")]
    [InlineData("/gh octocat/Hello-World light", "light")]
    [InlineData("/gh readme octocat/Hello-World dark", "dark")]
    [InlineData("/gh octocat/Hello-World readme light", "light")]
    [InlineData("/gh readme dark", "dark")]
    public void Theme_token_is_parsed(string text, string theme)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(theme, command.Theme);
    }

    [Fact]
    public void Theme_before_the_target_says_to_put_it_last()
    {
        var command = GitHubCardCommandParser.Parse("/gh dark octocat/Hello-World",
            GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Invalid, command.Kind);
        Assert.Contains("最后面", command.Message);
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
    [InlineData("/gh dark octocat/Hello-World")]
    [InlineData("/gh dark light octocat/Hello-World")]
    [InlineData("/gh readme dark light")]
    public void Bad_theme_usage_is_rejected(string text)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.Invalid, command.Kind);
    }

    [Theory]
    [InlineData("/gh user octocat", "octocat", null)]
    [InlineData("/gh octocat", "octocat", null)]
    [InlineData("/gh @octocat", "octocat", null)]
    [InlineData("/gh user octocat light", "octocat", "light")]
    [InlineData("/gh user octocat dark", "octocat", "dark")]
    [InlineData("/gh octocat dark", "octocat", "dark")]
    public void User_command_is_parsed(string text, string login, string? theme)
    {
        var command = GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads());

        Assert.Equal(GitHubCardCommandKind.User, command.Kind);
        Assert.Equal(login, command.User!.Login);
        Assert.Equal(theme, command.Theme);
    }

    [Theory]
    [InlineData("/gh user")]
    [InlineData("/gh user octocat extra")]
    [InlineData("/gh user octo/cat")]
    [InlineData("/gh @")]
    [InlineData("/gh user octo_cat")]
    public void Bad_user_commands_are_rejected(string text)
    {
        Assert.NotEqual(GitHubCardCommandKind.User,
            GitHubCardCommandParser.Parse(text, GitHubCardConfig.DefaultHeads()).Kind);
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
    [InlineData("/gh   ")]
    public void Empty_command_shows_usage(string text)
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
    public async Task Client_inlines_relative_readme_images()
    {
        var handler = new StubHandler(request =>
        {
            var uri = request.RequestUri!;

            if (uri.AbsolutePath.EndsWith("/readme", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<p><img src=\"pics/a.png\" alt=\"a\"></p>", Encoding.UTF8,
                        "text/html")
                };
            }

            if (uri.Host is "github.com" or "raw.githubusercontent.com")
            {
                return Image([1, 2, 3, 4], "image/png");
            }

            return Json(RepoJson);
        });

        using var client = new GitHubRepoClient(handler);

        var info = await client.GetAsync("", new GitHubRepoRef("octocat", "Hello-World"), false, true, 5000);

        Assert.Contains("data:image/png;base64,", info.ReadmeHtml);
        Assert.DoesNotContain("src=\"pics/a.png\"", info.ReadmeHtml);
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
    public async Task Client_reads_a_user()
    {
        var handler = new StubHandler(_ => Json(UserJson));
        using var client = new GitHubRepoClient(handler);

        var info = await client.GetUserAsync("token123", new GitHubUserRef("octocat"), false, 5000);

        Assert.Equal("octocat", info.Login);
        Assert.Equal("The Octocat", info.Name);
        Assert.Equal("GitHub mascot", info.Bio);
        Assert.Equal("@github", info.Company);
        Assert.Equal("San Francisco", info.Location);
        Assert.Equal("octocat", info.Twitter);
        Assert.Equal("User", info.Type);
        Assert.Equal(1234, info.Followers);
        Assert.Equal(78, info.PublicRepos);
        Assert.Equal("https://github.com/octocat", info.HtmlUrl);
        Assert.Equal("https://api.github.com/users/octocat", handler.LastUri!.ToString());
        Assert.Equal("Bearer token123", handler.LastAuthorization);
    }

    [Fact]
    public async Task Client_maps_a_missing_user_to_a_readable_error()
    {
        using var client = new GitHubRepoClient(
            new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));

        var error = await Assert.ThrowsAsync<GitHubApiException>(() => client.GetUserAsync(
            "", new GitHubUserRef("nobody"), false, 5000));

        Assert.Contains("用户不存在", error.Message);
    }

    [Fact]
    public void Html_renders_a_user_card()
    {
        var html = GitHubCardHtml.BuildUser(SampleUser(), new GitHubCardConfig(), "light");

        Assert.Contains("The Octocat", html);
        Assert.Contains("@octocat", html);
        Assert.Contains("GitHub mascot", html);
        Assert.Contains("1.2k", html);
        Assert.Contains("@github", html);
        Assert.Contains("San Francisco", html);
        Assert.Contains("https://github.com/octocat", html);
        Assert.Contains("--bg:#f6f8fa", html);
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
        Assert.Contains("<base href=\"https://raw.githubusercontent.com/octocat/Hello-World/main/\">", html);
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
    public void Fields_default_to_all()
    {
        var config = new GitHubCardConfig();

        config.Normalize();

        Assert.Equal(GitHubCardFields.Repo.Count, config.RepoFields.Count);
        Assert.Equal(GitHubCardFields.User.Count, config.UserFields.Count);
        Assert.True(config.ShowRepoField("stars"));
        Assert.True(config.ShowUserField("followers"));
    }

    [Fact]
    public void Fields_are_cleaned()
    {
        var config = new GitHubCardConfig
        {
            RepoFields = ["stars", "unknown", "stars", " "],
            UserFields = []
        };

        config.Normalize();

        Assert.Equal(["stars"], config.RepoFields);
        Assert.Empty(config.UserFields);
    }

    [Fact]
    public void Html_repo_fields_can_be_hidden()
    {
        var config = new GitHubCardConfig { RepoFields = ["description"] };
        var html = GitHubCardHtml.Build(SampleInfo(), config, DateTimeOffset.UtcNow);

        Assert.Contains("My first repository", html);
        Assert.DoesNotContain("Stars", html);
        Assert.DoesNotContain("1.2k", html);
        Assert.DoesNotContain("默认分支", html);
        Assert.DoesNotContain("https://github.com/octocat/Hello-World", html);
    }

    [Fact]
    public void Html_user_fields_can_be_hidden()
    {
        var config = new GitHubCardConfig { UserFields = ["bio"] };
        var html = GitHubCardHtml.BuildUser(SampleUser(), config);

        Assert.Contains("GitHub mascot", html);
        Assert.DoesNotContain("Followers", html);
        Assert.DoesNotContain("@github", html);
        Assert.DoesNotContain("https://github.com/octocat", html);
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
            await SendAsync(plugin, "/gh octocat/Hello-World light");

            Assert.Contains("--bg:#f6f8fa", renderer.LastHtml);

            await SendAsync(plugin, "/gh octocat/Hello-World dark");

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
            await SendAsync(plugin, "/gh readme octocat/Hello-World light");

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
    public async Task Plugin_replies_with_a_user_image()
    {
        var client = new FakeClient();
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var image = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat")));

            Assert.True(File.Exists(image.File));
            Assert.Contains("user-", Path.GetFileName(image.File));
            Assert.Contains("The Octocat", renderer.LastHtml);
            Assert.Equal(1, client.UserCalls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_user_cache_and_theme()
    {
        var client = new FakeClient();
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(client, renderer);

        try
        {
            var first = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat light")));

            Assert.Contains("--bg:#f6f8fa", renderer.LastHtml);

            var second = Assert.IsType<ImageFileMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat light", sender: "other")));

            Assert.Equal(first.File, second.File);
            Assert.Equal(1, client.UserCalls);

            await SendAsync(plugin, "/gh octocat dark");

            Assert.Contains("--bg:#0d1117", renderer.LastHtml);
            Assert.Equal(2, client.UserCalls);
            Assert.Equal(2, renderer.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_user_errors()
    {
        var client = new FakeClient { UserError = new GitHubApiException("用户不存在，或者没有访问权限") };
        var plugin = CreatePlugin(client, new FakeRenderer());

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(
                await SendAsync(plugin, "/gh user nobody"))).Text;

            Assert.Contains("获取用户失败", text);
            Assert.Contains("用户不存在", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_qqproxy_sends_image_and_repo_button()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer());

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat/Hello-World", proxyId: "qqproxy");

            var list = Assert.IsType<ListMessage>(Assert.Single(replies));

            Assert.IsType<ImageFileMessage>(list.Messages[0]);

            var qq = ToQQ(list.Messages[1]);
            var button = qq.Keyboard!.Content!.Rows[0].Buttons[0];

            Assert.Equal(2, qq.MsgType);
            Assert.Equal(ActionType.JumpHttp, button.Action!.Type);
            Assert.Equal("https://github.com/octocat/Hello-World", button.Action.Data);
            Assert.Equal("打开仓库", button.RenderData!.Label);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_qqproxy_sends_readme_and_user_buttons()
    {
        var client = new FakeClient
        {
            Repo = SampleInfo() with
            {
                ReadmeHtml = "<div class=\"markdown-body\"><h1>README 标题</h1></div>"
            }
        };
        var plugin = CreatePlugin(client, new FakeRenderer());

        try
        {
            var readme = Assert.IsType<ListMessage>(Assert.Single(
                await SendAsync(plugin, "/gh readme octocat/Hello-World", proxyId: "qqproxy")));
            var readmeButton = ToQQ(readme.Messages[1]).Keyboard!.Content!.Rows[0].Buttons[0];

            Assert.Equal("查看 README", readmeButton.RenderData!.Label);
            Assert.Equal("https://github.com/octocat/Hello-World#readme", readmeButton.Action!.Data);

            var user = Assert.IsType<ListMessage>(Assert.Single(
                await SendAsync(plugin, "/gh octocat", proxyId: "qqproxy")));
            var userButton = ToQQ(user.Messages[1]).Keyboard!.Content!.Rows[0].Buttons[0];

            Assert.Equal("打开主页", userButton.RenderData!.Label);
            Assert.Equal("https://github.com/octocat", userButton.Action!.Data);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_qq_button_can_be_disabled()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer(),
            map => ((ConfigBoolMap)map["QQUrlButton"]).Value = false);

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat/Hello-World", proxyId: "qqproxy");

            Assert.IsType<ImageFileMessage>(Assert.Single(replies));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_other_proxies_get_image_only()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer());

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat/Hello-World", proxyId: "onebot");

            Assert.IsType<ImageFileMessage>(Assert.Single(replies));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_sends_progress_before_the_image()
    {
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(new FakeClient(), renderer,
            map => ((ConfigBoolMap)map["ShowProgress"]).Value = true);

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat/Hello-World");

            Assert.Equal(2, replies.Count);
            Assert.Contains("正在查询中", Assert.IsType<TextMessage>(replies[0]).Text);
            Assert.IsType<ImageFileMessage>(replies[1]);

            var cached = await SendAsync(plugin, "/gh octocat/Hello-World", sender: "other");

            Assert.IsType<ImageFileMessage>(Assert.Single(cached));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_sends_progress_for_user_queries()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer(),
            map => ((ConfigBoolMap)map["ShowProgress"]).Value = true);

        try
        {
            var replies = await SendAsync(plugin, "/gh octocat");

            Assert.Equal(2, replies.Count);
            Assert.Contains("正在查询中", Assert.IsType<TextMessage>(replies[0]).Text);
            Assert.IsType<ImageFileMessage>(replies[1]);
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
            Assert.Contains("不合法", Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh user bad/name"))).Text);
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
    public async Task Fields_panel_loads_saves_and_previews()
    {
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(new FakeClient(), renderer);

        try
        {
            var views = plugin.GetPanelView();

            Assert.Single(views);
            Assert.Equal("渲染内容", views[0].Title);

            var load = await plugin.InvokePanelAction("fields", new JsonObject { ["action"] = "load" });

            Assert.True(load.Ok);

            var data = Assert.IsType<JsonObject>(load.Data);

            Assert.True(Assert.IsType<JsonArray>(data["repo"]).Count > 0);
            Assert.True(Assert.IsType<JsonArray>(data["user"]).Count > 0);

            var save = await plugin.InvokePanelAction("fields", new JsonObject
            {
                ["action"] = "save",
                ["repo"] = new JsonArray(JsonValue.Create("stars")),
                ["user"] = new JsonArray(JsonValue.Create("followers"))
            });

            Assert.True(save.Ok);
            Assert.True(plugin.Config.ShowRepoField("stars"));
            Assert.False(plugin.Config.ShowRepoField("description"));
            Assert.True(plugin.Config.ShowUserField("followers"));
            Assert.False(plugin.Config.ShowUserField("bio"));

            var preview = await plugin.InvokePanelAction("fields", new JsonObject
            {
                ["action"] = "preview",
                ["repo"] = new JsonArray(JsonValue.Create("stars")),
                ["user"] = new JsonArray(JsonValue.Create("followers"))
            });

            Assert.True(preview.Ok);

            var previewData = Assert.IsType<JsonObject>(preview.Data);

            Assert.StartsWith("data:image/png;base64,",
                previewData["repo"]!.GetValue<string>());
            Assert.StartsWith("data:image/png;base64,",
                previewData["user"]!.GetValue<string>());
            Assert.Equal(2, renderer.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_renders_only_selected_fields()
    {
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(new FakeClient(), renderer);

        try
        {
            Assert.True(plugin.SaveFields(["stars"], ["followers"]).Ok);

            await SendAsync(plugin, "/gh octocat/Hello-World");

            Assert.Contains("Stars", renderer.LastHtml);
            Assert.DoesNotContain("My first repository", renderer.LastHtml);

            await SendAsync(plugin, "/gh octocat");

            Assert.Contains("Followers", renderer.LastHtml);
            Assert.DoesNotContain("GitHub mascot", renderer.LastHtml);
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
        ((ConfigStringMap)map["Help"]).Value = "自定义帮助";
        first.UpdateMap(map);

        var second = new GitHubCardPlugin.PluginMain();

        Assert.True(second.Init(directory));

        Assert.Equal(1100, second.Config.Width);
        Assert.Equal("light", second.Config.Theme);
        Assert.Equal("自定义帮助", second.Config.Help);
    }

    [Fact]
    public async Task Panel_clears_the_image_cache()
    {
        var renderer = new FakeRenderer();
        var plugin = CreatePlugin(new FakeClient(), renderer);

        try
        {
            await SendAsync(plugin, "/gh octocat/Hello-World");

            Assert.NotEmpty(Directory.GetFiles(plugin.ImageFolder, "*.png"));
            Assert.Contains(plugin.GetPanelView()[0].Buttons, item => item.Key == "clear-cache");

            var result = await plugin.InvokePanelAction("clear-cache");

            Assert.True(result.Ok);
            Assert.Contains("已清理", result.Message);
            Assert.Empty(Directory.GetFiles(plugin.ImageFolder, "*.png"));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Help_text_is_editable()
    {
        var config = new GitHubCardConfig { Help = "自己的帮助，用 {head} 触发" };

        Assert.Equal("自己的帮助，用 /gh 触发", config.ResolveHelp());
    }

    [Fact]
    public void Default_help_fills_head_theme_and_width()
    {
        var config = new GitHubCardConfig { Theme = "light", Width = 1000 };

        var text = config.ResolveHelp();

        Assert.Contains("/gh <owner/repo> [dark|light]", text);
        Assert.Contains("浅色", text);
        Assert.Contains("宽度 1000px", text);
    }

    [Fact]
    public void Help_config_is_multiline_and_blank_means_default()
    {
        var item = Assert.IsType<ConfigStringMap>(new GitHubCardConfig().ToConfigMap()["Help"]);

        Assert.True(item.Multiline);
        Assert.Contains("用法", item.Default);

        var config = new GitHubCardConfig { Help = "  " };

        config.Normalize();

        Assert.Contains("用法", config.Help);
        Assert.Contains("用法", config.ResolveHelp());
    }

    [Fact]
    public void Custom_help_is_used_in_error_replies()
    {
        var command = GitHubCardCommandParser.Parse("/gh dark octocat/Hello-World",
            GitHubCardConfig.DefaultHeads(), "自定义用法");

        Assert.Equal(GitHubCardCommandKind.Invalid, command.Kind);
        Assert.Contains("自定义用法", command.Message);
    }

    [Fact]
    public async Task Plugin_replies_the_configured_help()
    {
        var plugin = CreatePlugin(new FakeClient(), new FakeRenderer());

        try
        {
            plugin.Config.Help = "自定义帮助：{head}";

            var reply = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/gh")));

            Assert.Equal("自定义帮助：/gh", reply.Text);
        }
        finally
        {
            plugin.Unload();
        }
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
            Assert.True(states.ContainsKey("last_user"));
            Assert.True(states.ContainsKey("repos"));
            Assert.True(states.ContainsKey("users"));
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
        ((ConfigBoolMap)map["ShowProgress"]).Value = false;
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
        string sender = "tester", Guid? uuid = null, string proxyId = "qq")
    {
        var replies = new List<BaseMessage>();
        var message = new ProxyMessage
        {
            Id = proxyId,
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
    /// 按 QQ 代理的方式解开直通消息
    /// </summary>
    private static SendGroupMessageObj ToQQ(BaseMessage message)
    {
        var raw = Assert.IsType<RawMessage>(message);

        Assert.Equal(QQMessage.SendName, raw.Name);

        return raw.Payload.Deserialize(QQJsonContext.Default.SendGroupMessageObj)!;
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

        public int UserCalls { get; private set; }

        public GitHubRepoInfo Repo { get; init; } = SampleInfo();

        public GitHubUserInfo User { get; init; } = SampleUser();

        public Exception? Error { get; init; }

        public Exception? UserError { get; init; }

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

        public Task<GitHubUserInfo> GetUserAsync(string accessToken, GitHubUserRef user, bool fetchAvatar,
            int timeoutMs, CancellationToken cancellationToken = default)
        {
            UserCalls++;

            return UserError is null
                ? Task.FromResult(User)
                : Task.FromException<GitHubUserInfo>(UserError);
        }
    }

    /// <summary>
    /// 造一个用户信息
    /// </summary>
    private static GitHubUserInfo SampleUser()
    {
        return new GitHubUserInfo(
            "octocat",
            "The Octocat",
            "https://github.com/octocat",
            "https://avatars.githubusercontent.com/u/583231?v=4",
            "data:image/png;base64,AAAA",
            "GitHub mascot",
            "@github",
            "https://github.blog",
            "San Francisco",
            "octocat",
            "User",
            1234,
            56,
            78,
            9,
            new DateTimeOffset(2011, 1, 25, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            true);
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
