using System.Net;
using System.Text;
using System.Text.Json;
using McmodPlugin;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Tests;

/// <summary>
/// McmodPlugin：命令解析、接口请求 / 解析、结果格式化、插件端到端
/// </summary>
public class McmodPluginTests : ComponentTestBase
{
    private const string SearchJson = """
        {
          "res": 100,
          "text": "ok",
          "count": 104,
          "data": {
            "459": {
              "mcmod_id": 459,
              "mcmod_name": "JEI物品管理器",
              "mcmod_type": 0,
              "mcmod_author": "mezz,CFGrafanaStats"
            },
            "460": {
              "mcmod_id": 460,
              "mcmod_name": "JEI Addons",
              "mcmod_type": 0,
              "mcmod_author": "mezz"
            },
            "999": {
              "mcmod_id": 999,
              "mcmod_name": "某整合包",
              "mcmod_type": 1,
              "mcmod_author": "pack"
            }
          }
        }
        """;

    [Theory]
    [InlineData("/mcmod jei", "jei", 1)]
    [InlineData("/模组 机械动力", "机械动力", 1)]
    [InlineData("/mc百科 机械动力 2", "机械动力", 2)]
    [InlineData("/mcmod 1.20.1 创造", "1.20.1 创造", 1)]
    public void Command_is_parsed(string text, string keyword, int page)
    {
        var command = McmodCommandParser.Parse(text, McmodConfig.DefaultHeads());

        Assert.Equal(McmodCommandKind.Search, command.Kind);
        Assert.Equal(keyword, command.Keyword);
        Assert.Equal(page, command.Page);
    }

    [Theory]
    [InlineData("/mcmod")]
    [InlineData("/mcmod   ")]
    public void Empty_command_shows_usage(string text)
    {
        Assert.Equal(McmodCommandKind.Help, McmodCommandParser.Parse(text, McmodConfig.DefaultHeads()).Kind);
    }

    [Theory]
    [InlineData("/mcmod jei 0")]
    [InlineData("/mcmod jei 101")]
    public void Bad_page_is_rejected(string text)
    {
        var command = McmodCommandParser.Parse(text, McmodConfig.DefaultHeads());

        Assert.Equal(McmodCommandKind.Invalid, command.Kind);
        Assert.Contains("页码", command.Message);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("/mcmodx jei")]
    [InlineData("/mc jei")]
    public void Other_messages_are_ignored(string text)
    {
        Assert.False(McmodCommandParser.Parse(text, McmodConfig.DefaultHeads()).IsCommand);
    }

    [Fact]
    public void Longest_head_wins()
    {
        var command = McmodCommandParser.Parse("/mcmod jei", ["/mc", "/mcmod"]);

        Assert.Equal(McmodCommandKind.Search, command.Kind);
        Assert.Equal("jei", command.Keyword);
    }

    [Fact]
    public void Text_is_extracted_from_a_list_message()
    {
        var text = McmodText.Extract(new ListMessage(
            new MentionMessage("bot"),
            new TextMessage("/mcmod jei")));

        Assert.Equal("/mcmod jei", text.Trim());
    }

    [Fact]
    public async Task Client_posts_the_search_body_and_parses_results()
    {
        var handler = new StubHandler(SearchJson);
        using var client = new McmodClient(handler);

        var page = await client.SearchAsync("https://api.example/findmod",
            new McmodQuery("jei", 1, "1.20.1", 2, false), 5000);

        Assert.Equal(104, page.Total);
        Assert.Equal(1, page.Page);
        Assert.Equal(3, page.RawCount);
        Assert.Equal(2, page.Entries.Count);
        Assert.Equal(459, page.Entries[0].Id);
        Assert.Equal("JEI物品管理器", page.Entries[0].Name);
        Assert.Equal("mezz,CFGrafanaStats", page.Entries[0].Author);
        Assert.Equal("https://www.mcmod.cn/class/459.html", page.Entries[0].Url);

        Assert.NotNull(handler.RequestBody);

        using var body = JsonDocument.Parse(handler.RequestBody!);
        var ids = body.RootElement.GetProperty("ids");

        Assert.Equal(2, body.RootElement.GetProperty("type").GetInt32());
        Assert.Equal("jei", ids[0].GetString());
        Assert.Equal("1", ids[1].GetString());
        Assert.Equal("", ids[2].GetString());
        Assert.Equal("1.20.1", ids[3].GetString());
        Assert.Equal("2", ids[4].GetString());
        Assert.Equal("https://api.example/findmod", handler.RequestUri!.ToString());
    }

    [Fact]
    public async Task Client_can_include_mod_packs()
    {
        var handler = new StubHandler(SearchJson);
        using var client = new McmodClient(handler);

        var page = await client.SearchAsync("https://api.example/findmod",
            new McmodQuery("jei", 0, "", 0, true), 5000);

        Assert.Equal(3, page.Entries.Count);
        Assert.True(page.Entries[^1].IsModPack);
        Assert.Equal("某整合包", page.Entries[^1].Name);
    }

    [Fact]
    public async Task Client_falls_back_when_count_is_missing()
    {
        const string json = """
            {
              "res": 100,
              "data": {
                "1": { "mcmod_id": 1, "mcmod_name": "A", "mcmod_type": 0 },
                "2": { "mcmod_id": 2, "mcmod_name": "B", "mcmod_type": 0 }
              }
            }
            """;

        using var client = new McmodClient(new StubHandler(json));

        var page = await client.SearchAsync("https://api.example/findmod",
            new McmodQuery("x", 0, "", 0, false), 5000);

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.Entries.Count);
    }

    [Fact]
    public async Task Client_rejects_a_failed_business_code()
    {
        using var client = new McmodClient(new StubHandler("""{ "res": 0 }"""));

        var error = await Assert.ThrowsAsync<McmodException>(() => client.SearchAsync(
            "https://api.example/findmod", new McmodQuery("x", 0, "", 0, false), 5000));

        Assert.Contains("res=0", error.Message);
    }

    [Fact]
    public async Task Client_rejects_http_failures()
    {
        using var client = new McmodClient(new StubHandler("{}", HttpStatusCode.InternalServerError));

        var error = await Assert.ThrowsAsync<McmodException>(() => client.SearchAsync(
            "https://api.example/findmod", new McmodQuery("x", 0, "", 0, false), 5000));

        Assert.Contains("HTTP 500", error.Message);
    }

    [Fact]
    public async Task Client_rejects_bad_json()
    {
        using var client = new McmodClient(new StubHandler("not json"));

        var error = await Assert.ThrowsAsync<McmodException>(() => client.SearchAsync(
            "https://api.example/findmod", new McmodQuery("x", 0, "", 0, false), 5000));

        Assert.Contains("不是 JSON", error.Message);
    }

    [Fact]
    public async Task Client_rejects_a_bad_api_url()
    {
        using var client = new McmodClient(new StubHandler("{}"));

        var error = await Assert.ThrowsAsync<McmodException>(() => client.SearchAsync(
            "not a url", new McmodQuery("x", 0, "", 0, false), 5000));

        Assert.Contains("接口地址", error.Message);
    }

    [Fact]
    public void Formatter_returns_names_and_mcmod_urls()
    {
        var page = new McmodSearchPage(104, 0, 20,
        [
            new McmodEntry(459, "JEI物品管理器", 0, "mezz,CFGrafanaStats", "https://www.mcmod.cn/class/459.html"),
            new McmodEntry(460, "JEI Addons", 0, "mezz", "https://www.mcmod.cn/class/460.html")
        ]);

        var text = McmodFormatter.Build(page, "jei", 8, "/mcmod", false, true);

        Assert.Contains("共 104 条", text);
        Assert.Contains("JEI物品管理器", text);
        Assert.Contains("https://www.mcmod.cn/class/459.html", text);
        Assert.Contains("下一页：/mcmod jei 2", text);
    }

    [Fact]
    public void Formatter_can_emit_markdown_links()
    {
        var page = new McmodSearchPage(1, 0, 1,
        [
            new McmodEntry(459, "JEI物品管理器", 0, "mezz", "https://www.mcmod.cn/class/459.html")
        ]);

        var text = McmodFormatter.Build(page, "jei", 8, "/mcmod", true, false);

        Assert.Contains("[JEI物品管理器](https://www.mcmod.cn/class/459.html)", text);
        Assert.DoesNotContain("mezz", text);
    }

    [Fact]
    public void Formatter_handles_no_results_and_limits()
    {
        var empty = McmodFormatter.Build(new McmodSearchPage(0, 1, 0, []), "nope", 8, "/mcmod", false, true);

        Assert.Contains("没有找到", empty);
        Assert.Contains("第 2 页", empty);

        var page = new McmodSearchPage(2, 0, 2,
        [
            new McmodEntry(2, "B", 1, "", "https://www.mcmod.cn/class/2.html"),
            new McmodEntry(1, "A", 0, "", "https://www.mcmod.cn/class/1.html")
        ]);

        var limited = McmodFormatter.Build(page, "x", 1, "/mcmod", false, false);

        Assert.Contains("本页还有 1 条", limited);
        Assert.Contains("[整合包] B", limited);
        Assert.DoesNotContain("A\n", limited);
    }

    [Fact]
    public async Task Plugin_replies_with_search_results()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            var replies = await SendAsync(plugin, "/mcmod jei");

            var text = Assert.IsType<TextMessage>(Assert.Single(replies)).Text;

            Assert.Contains("JEI物品管理器", text);
            Assert.Contains("https://www.mcmod.cn/class/459.html", text);
            Assert.Equal("jei", searcher.LastQuery!.Keyword);
            Assert.Equal(0, searcher.LastQuery.Page);
            Assert.Equal(1, searcher.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_passes_filters_and_page_to_the_api()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(map =>
        {
            ((ConfigStringMap)map["GameVersion"]).Value = "1.20.1";
            ((ConfigEnumMap)map["Loader"]).Value = "fabric";
            ((ConfigBoolMap)map["IncludeModPacks"]).Value = true;
        }, searcher);

        try
        {
            await SendAsync(plugin, "/mcmod jei 3");

            Assert.NotNull(searcher.LastQuery);
            Assert.Equal("jei", searcher.LastQuery!.Keyword);
            Assert.Equal(2, searcher.LastQuery.Page);
            Assert.Equal("1.20.1", searcher.LastQuery.Version);
            Assert.Equal(2, searcher.LastQuery.LoaderId);
            Assert.True(searcher.LastQuery.IncludeModPacks);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_replies_with_help_without_searching()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/mcmod"))).Text;

            Assert.Contains("用法", text);
            Assert.Contains("mcmod.cn", text);
            Assert.Equal(0, searcher.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Help_text_is_editable()
    {
        var config = new McmodConfig { Help = "自定义：{head} / {version} / {loader} / {packs}" };

        Assert.Equal("自定义：/mcmod / 任意 / 任意 / 不含整合包", config.ResolveHelp());
    }

    [Fact]
    public void Custom_help_is_used_in_error_replies()
    {
        var command = McmodCommandParser.Parse("/mcmod jei 0", McmodConfig.DefaultHeads(), "自定义用法");

        Assert.Equal(McmodCommandKind.Invalid, command.Kind);
        Assert.Contains("自定义用法", command.Message);
    }

    [Fact]
    public async Task Plugin_replies_the_configured_help()
    {
        var plugin = CreatePlugin(map => ((ConfigStringMap)map["Help"]).Value = "自己的帮助：{head}");

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/mcmod"))).Text;

            Assert.Equal("自己的帮助：/mcmod", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_an_empty_result()
    {
        var searcher = new FakeSearcher { Page = new McmodSearchPage(0, 0, 0, []) };
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/mcmod nope"))).Text;

            Assert.Contains("没有找到", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_reports_api_errors()
    {
        var searcher = new FakeSearcher { Error = new McmodException("接口返回 HTTP 500") };
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/mcmod jei"))).Text;

            Assert.Contains("搜索失败", text);
            Assert.Contains("HTTP 500", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_caches_identical_searches()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            await SendAsync(plugin, "/mcmod jei", sender: "a", uuid: Guid.NewGuid());
            await SendAsync(plugin, "/mcmod jei", sender: "b", uuid: Guid.NewGuid());

            Assert.Equal(1, searcher.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_cooldown_blocks_repeat_searches()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(map => ((ConfigIntMap)map["CooldownSeconds"]).Value = 60, searcher);
        var uuid = Guid.NewGuid();

        try
        {
            Assert.NotEmpty(await SendAsync(plugin, "/mcmod jei", uuid: uuid));

            var second = Assert.IsType<TextMessage>(Assert.Single(await SendAsync(plugin, "/mcmod jei", uuid: uuid)));

            Assert.Contains("频繁", second.Text);
            Assert.Equal(1, searcher.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Plugin_replies_with_markdown_when_configured()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(map => ((ConfigBoolMap)map["UseMarkdown"]).Value = true, searcher);

        try
        {
            var reply = Assert.IsType<MarkdownMessage>(Assert.Single(await SendAsync(plugin, "/mcmod jei")));

            Assert.Contains("](https://www.mcmod.cn/class/459.html)", reply.Content);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public async Task Disabled_plugin_is_silent()
    {
        var searcher = new FakeSearcher();
        var plugin = CreatePlugin(searcher: searcher);

        try
        {
            Assert.True(plugin.Disable());
            Assert.Empty(await SendAsync(plugin, "/mcmod jei"));
            Assert.Equal(0, searcher.Calls);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_declares_states()
    {
        var plugin = new McmodPlugin.PluginMain();

        plugin.Init(Path.Combine(Root, "mcmod-states-" + Guid.NewGuid().ToString("N")));
        plugin.RegisterEventHook(new ComponentRegister(plugin, "mcmod"));

        try
        {
            var states = StateRegistry.Get(plugin);

            Assert.True(states.ContainsKey("queries"));
            Assert.True(states.ContainsKey("failures"));
            Assert.True(states.ContainsKey("last_keyword"));
            Assert.True(states.ContainsKey("last_count"));
            Assert.True(states.ContainsKey("keywords"));
        }
        finally
        {
            EventManager.Unregister(plugin);
        }
    }

    /// <summary>
    /// 建一个用临时目录的插件，默认关掉冷却方便连续测试
    /// </summary>
    private McmodPlugin.PluginMain CreatePlugin(Action<Dictionary<string, ConfigMap>>? configure = null,
        FakeSearcher? searcher = null)
    {
        var plugin = new McmodPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "mcmod-" + Guid.NewGuid().ToString("N"))));

        var map = plugin.ConfigMap();

        ((ConfigIntMap)map["CooldownSeconds"]).Value = 0;
        configure?.Invoke(map);
        plugin.UpdateMap(map);

        if (searcher is not null)
        {
            plugin.SearcherOverride = searcher;
        }

        Assert.True(plugin.Enable());

        return plugin;
    }

    /// <summary>
    /// 发一条消息，收下所有回复
    /// </summary>
    private static async Task<List<BaseMessage>> SendAsync(McmodPlugin.PluginMain plugin, string text,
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
    /// 测试用的假搜索器
    /// </summary>
    private sealed class FakeSearcher : IMcmodSearcher
    {
        public int Calls { get; private set; }

        public McmodQuery? LastQuery { get; private set; }

        public string? LastApiUrl { get; private set; }

        public McmodSearchPage Page { get; init; } = new(2, 0, 2,
        [
            new McmodEntry(459, "JEI物品管理器", 0, "mezz", "https://www.mcmod.cn/class/459.html"),
            new McmodEntry(460, "JEI Addons", 0, "mezz", "https://www.mcmod.cn/class/460.html")
        ]);

        public Exception? Error { get; init; }

        public Task<McmodSearchPage> SearchAsync(string apiUrl, McmodQuery query, int timeoutMs,
            CancellationToken token = default)
        {
            Calls++;
            LastApiUrl = apiUrl;
            LastQuery = query;

            return Error is null ? Task.FromResult(Page) : Task.FromException<McmodSearchPage>(Error);
        }
    }

    /// <summary>
    /// 测试用的 HTTP 处理器，记下请求体
    /// </summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _body;
        private readonly HttpStatusCode _status;

        public StubHandler(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            _body = body;
            _status = status;
        }

        public string? RequestBody { get; private set; }

        public Uri? RequestUri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            RequestBody = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json")
            };
        }
    }
}
