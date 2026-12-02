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
