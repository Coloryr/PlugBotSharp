using System.Text.Json.Nodes;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using QuotaPlugin;

namespace PlugBotSharp.Tests;

/// <summary>
/// 额度插件：命令匹配、读 quota.json、模板、群聊限制
/// </summary>
public class QuotaPluginTests
{
    private static string Today => DateTime.Now.ToString("yyyy-MM-dd");

    [Fact]
    public void Replies_with_used_and_left()
    {
        var (plugin, _) = Create("""
            { "Date": "__DATE__", "Groups": { "group-1": 12 } }
            """.Replace("__DATE__", Today));

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text;

        Assert.Contains("已用：12/1000", text);
        Assert.Contains("剩余：988", text);
    }

    [Fact]
    public void Default_template_is_three_lines()
    {
        var (plugin, _) = Create(null);

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text;

        Assert.Equal(3, text.Split('\n').Length);
    }

    [Fact]
    public void Groups_have_their_own_counts()
    {
        var (plugin, _) = Create("""
            { "Date": "__DATE__", "Groups": { "group-1": 5, "group-2": 7 } }
            """.Replace("__DATE__", Today));

        Assert.Contains("已用：5/1000", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度", target: "group-1"))).Text);
        Assert.Contains("已用：7/1000", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度", target: "group-2"))).Text);
        Assert.Contains("已用：0/1000", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度", target: "group-3"))).Text);
    }

    [Fact]
    public void Stale_date_counts_as_zero()
    {
        var (plugin, _) = Create("""
            { "Date": "2000-01-01", "Groups": { "group-1": 999 } }
            """);

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text;

        Assert.Contains("已用：0/1000", text);
        Assert.Contains("剩余：1000", text);
    }

    [Fact]
    public void Missing_file_counts_as_zero()
    {
        var (plugin, _) = Create(null);

        Assert.Contains("已用：0/1000", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text);
    }

    [Fact]
    public void Broken_file_counts_as_zero()
    {
        var (plugin, _) = Create("{ 这不是 json");

        Assert.Contains("已用：0/1000", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text);
    }

    [Fact]
    public void Private_chat_is_rejected()
    {
        var (plugin, _) = Create(null);

        Assert.Contains("只能在群里用",
            Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度", type: MessageSenderType.User))).Text);
    }

    [Fact]
    public void Unknown_instance_reports_a_hint()
    {
        var (plugin, _) = Create(null);

        plugin.FolderLookup = _ => null;

        Assert.Contains("查不到", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text);
    }

    [Fact]
    public void Custom_command_and_template_are_used()
    {
        var (plugin, _) = Create(null, map =>
        {
            SetString(map, "Command", "/q");
            SetString(map, "Template", "剩 {left} 条（{date}）");
        });

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/q"))).Text;

        Assert.Equal($"剩 1000 条（{Today}）", text);
        Assert.Empty(Send(plugin, "/额度"));
    }

    [Fact]
    public void Limit_is_configurable()
    {
        var (plugin, _) = Create("""
            { "Date": "__DATE__", "Groups": { "group-1": 12 } }
            """.Replace("__DATE__", Today), map => SetInt(map, "Limit", 50));

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text;

        Assert.Contains("已用：12/50", text);
        Assert.Contains("剩余：38", text);
    }

    [Fact]
    public void Other_messages_are_ignored()
    {
        var (plugin, _) = Create(null);

        Assert.Empty(Send(plugin, "随便聊聊"));
        Assert.Empty(Send(plugin, "/额度 一下"));
    }

    [Fact]
    public void Message_list_with_a_mention_matches()
    {
        var (plugin, _) = Create(null);

        var text = Assert.IsType<TextMessage>(
            Assert.Single(Send(plugin, "", message: new ListMessage(
                new MentionMessage("bot"),
                new TextMessage("/额度"))))).Text;

        Assert.Contains("已用：0/1000", text);
    }

    [Fact]
    public void Disabled_plugin_stays_silent()
    {
        var (plugin, _) = Create(null);

        plugin.Disable();

        Assert.Empty(Send(plugin, "/额度"));
    }

    [Fact]
    public void Percent_variable_is_replaced()
    {
        var (plugin, _) = Create("""
            { "Date": "__DATE__", "Groups": { "group-1": 500 } }
            """.Replace("__DATE__", Today), map => SetString(map, "Template", "已用 {percent}%"));

        Assert.Equal("已用 50%", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/额度"))).Text);
    }

    [Fact]
    public void Template_panel_exposes_editor_and_variables()
    {
        var (plugin, _) = Create(null);

        var view = Assert.Single(plugin.GetPanelView());

        Assert.Equal("回复模板", view.Title);
        Assert.Contains("qp-textarea", view.Html);
        Assert.Contains("panelAction", view.Html);

        var result = plugin.InvokePanelAction("template", new JsonObject { ["action"] = "load" })
            .GetAwaiter().GetResult();

        Assert.True(result.Ok);

        var data = Assert.IsType<JsonObject>(result.Data);

        Assert.Equal(plugin.Template.Replace("\\n", "\n"), data["template"]!.GetValue<string>());
        Assert.Equal(1000, data["limit"]!.GetValue<int>());

        var variables = data["variables"]!.AsArray().Select(item => item!["name"]!.GetValue<string>()).ToArray();

        Assert.Contains("{used}", variables);
        Assert.Contains("{left}", variables);
        Assert.Contains("{limit}", variables);
        Assert.Contains("{percent}", variables);
        Assert.Contains("{date}", variables);
        Assert.Contains("{group}", variables);
    }

    [Fact]
    public void Template_panel_saves_and_previews()
    {
        var (plugin, folder) = Create(null);

        var saved = plugin.InvokePanelAction("template", new JsonObject
        {
            ["action"] = "save",
            ["template"] = "剩余 {left}/{limit}\n已用 {percent}%"
        }).GetAwaiter().GetResult();

        Assert.True(saved.Ok);

        var data = Assert.IsType<JsonObject>(saved.Data);

        Assert.Equal("剩余 {left}/{limit}\n已用 {percent}%", data["template"]!.GetValue<string>());
        Assert.Equal("剩余 988/1000\n已用 1%", data["preview"]!.GetValue<string>());

        // 配置项同步，重新载入也还在
        Assert.Equal("剩余 {left}/{limit}\\n已用 {percent}%",
            ((ConfigStringMap)plugin.ConfigMap()["Template"]).Value);

        var reloaded = new QuotaPlugin.PluginMain();

        Assert.True(reloaded.Init(Path.Combine(folder, "config")));
        Assert.Equal("剩余 {left}/{limit}\\n已用 {percent}%", reloaded.Template);
    }

    [Fact]
    public void Template_panel_converts_multiline_to_escaped_storage()
    {
        var (plugin, _) = Create(null);

        plugin.InvokePanelAction("template", new JsonObject
        {
            ["action"] = "save",
            ["template"] = "第一行\n第二行"
        }).GetAwaiter().GetResult();

        // 存盘用字面 \\n，面板读回来是真换行
        Assert.Equal("第一行\\n第二行", plugin.Template);

        var data = Assert.IsType<JsonObject>(
            plugin.InvokePanelAction("template", new JsonObject { ["action"] = "load" }).GetAwaiter().GetResult().Data);

        Assert.Equal("第一行\n第二行", data["template"]!.GetValue<string>());
    }

    [Fact]
    public void Template_panel_preview_uses_sample_values()
    {
        var (plugin, _) = Create(null);

        var result = plugin.InvokePanelAction("template", new JsonObject
        {
            ["action"] = "preview",
            ["template"] = "剩余{left}条（{percent}%）"
        }).GetAwaiter().GetResult();

        Assert.Equal("剩余988条（1%）", Assert.IsType<JsonObject>(result.Data)["preview"]!.GetValue<string>());
    }

    [Fact]
    public void Template_panel_can_reset_to_default()
    {
        var (plugin, _) = Create(null);

        var reset = plugin.InvokePanelAction("template", new JsonObject
        {
            ["action"] = "save",
            ["template"] = "临时模板"
        }).GetAwaiter().GetResult();

        Assert.True(reset.Ok);

        var back = plugin.InvokePanelAction("template", new JsonObject { ["action"] = "reset" })
            .GetAwaiter().GetResult();

        Assert.True(back.Ok);
        Assert.Equal(new QuotaConfig().Template.Replace("\\n", "\n"),
            Assert.IsType<JsonObject>(back.Data)["template"]!.GetValue<string>());
    }

    [Fact]
    public void Config_has_only_command_limit_and_template()
    {
        var plugin = new QuotaPlugin.PluginMain();

        Assert.Equal(
            new[] { "Command", "Limit", "Template" },
            plugin.ConfigMap().Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// 造一个插件，实例目录里放好 quota.json
    /// </summary>
    private static (QuotaPlugin.PluginMain Plugin, string Folder) Create(string? quotaJson,
        Action<Dictionary<string, ConfigMap>>? configure = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "quota-test-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        if (quotaJson is not null)
        {
            File.WriteAllText(Path.Combine(folder, "quota.json"), quotaJson);
        }

        var plugin = new QuotaPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(folder, "config")));
        Assert.True(plugin.Enable());

        plugin.FolderLookup = _ => folder;

        if (configure is not null)
        {
            var map = plugin.ConfigMap();

            configure(map);
            plugin.UpdateMap(map);
        }

        return (plugin, folder);
    }

    /// <summary>
    /// 发一条消息
    /// </summary>
    private static List<BaseMessage> Send(QuotaPlugin.PluginMain plugin, string text,
        MessageSenderType type = MessageSenderType.Group, string target = "group-1", BaseMessage? message = null)
    {
        return plugin.Handle(new ProxyMessage
        {
            Id = "qqproxy",
            Uuid = Guid.NewGuid(),
            SenderType = type,
            Sender = "user",
            Target = target,
            Message = message ?? new TextMessage(text)
        });
    }

    private static void SetString(Dictionary<string, ConfigMap> map, string key, string value)
    {
        ((ConfigStringMap)map[key]).Value = value;
    }

    private static void SetInt(Dictionary<string, ConfigMap> map, string key, int value)
    {
        ((ConfigIntMap)map[key]).Value = value;
    }
}