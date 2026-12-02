using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;
using SystemInfoPlugin;

namespace PlugBotSharp.Tests;

/// <summary>
/// SystemInfoPlugin：命令解析、模板渲染、采集变量、插件端到端
/// </summary>
public class SystemInfoPluginTests : ComponentTestBase
{
    [Theory]
    [InlineData("/sysinfo", SysInfoTopic.Full)]
    [InlineData("/sysinfo all", SysInfoTopic.Full)]
    [InlineData("/sysinfo status", SysInfoTopic.Full)]
    [InlineData("/sysinfo cpu", SysInfoTopic.Cpu)]
    [InlineData("/sysinfo 内存", SysInfoTopic.Memory)]
    [InlineData("/sys 磁盘", SysInfoTopic.Disk)]
    [InlineData("/sysinfo net", SysInfoTopic.Network)]
    [InlineData("/系统信息 os", SysInfoTopic.Os)]
    [InlineData("/系统状态 bot", SysInfoTopic.Bot)]
    [InlineData("/sysinfo help", SysInfoTopic.Help)]
    [InlineData("/sysinfo ?", SysInfoTopic.Help)]
    public void Command_topics_are_parsed(string text, SysInfoTopic topic)
    {
        var command = SysInfoCommandParser.Parse(text, SysInfoConfig.DefaultHeads());

        Assert.Equal(topic, command.Topic);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("/sysinfo2")]
    [InlineData("/sysinfox cpu")]
    [InlineData("/mc cpu")]
    public void Other_messages_are_not_handled(string text)
    {
        Assert.False(SysInfoCommandParser.Parse(text, SysInfoConfig.DefaultHeads()).IsCommand);
    }

    [Fact]
    public void Unknown_topic_reports_usage()
    {
        var command = SysInfoCommandParser.Parse("/sysinfo nope", SysInfoConfig.DefaultHeads());

        Assert.Equal(SysInfoTopic.Invalid, command.Topic);
        Assert.Contains("用法", command.Message);
    }

    [Fact]
    public void Extra_arguments_are_rejected()
    {
        var command = SysInfoCommandParser.Parse("/sysinfo cpu extra", SysInfoConfig.DefaultHeads());

        Assert.Equal(SysInfoTopic.Invalid, command.Topic);
        Assert.Contains("参数太多", command.Message);
    }

    [Fact]
    public void Longest_head_wins()
    {
        var command = SysInfoCommandParser.Parse("/sysinfo cpu", ["/sys", "/sysinfo"]);

        Assert.Equal(SysInfoTopic.Cpu, command.Topic);
    }

    [Fact]
    public void Text_is_extracted_from_a_list_message()
    {
        var text = SysInfoText.Extract(new ListMessage(
            new MentionMessage("bot"),
            new TextMessage("/sysinfo cpu")));

        Assert.Equal("/sysinfo cpu", text.Trim());
    }

    [Fact]
    public void Template_replaces_and_formats_variables()
    {
        var values = new Dictionary<string, object>
        {
            ["name"] = "机器",
            ["usage"] = 12.345,
            ["count"] = 7,
            ["on"] = true
        };

        Assert.Equal("机器 12.3 / 7 / True",
            SysInfoTemplate.Render("{name} {usage:0.0} / {count} / {on}", values));
    }

    [Fact]
    public void Template_keeps_unknown_variables_visible()
    {
        var values = new Dictionary<string, object> { ["name"] = "机器" };

        Assert.Equal("{missing} 机器", SysInfoTemplate.Render("{missing} {name}", values));
    }

    [Fact]
    public void Template_escapes_braces()
    {
        var values = new Dictionary<string, object> { ["name"] = "机器" };

        Assert.Equal("{x} 机器", SysInfoTemplate.Render("{{x}} {name}", values));
    }

    [Fact]
    public void Template_without_values_keeps_tokens_but_unescapes()
    {
        Assert.Equal("{x} {name}", SysInfoTemplate.Render("{{x}} {name}", new Dictionary<string, object>()));
    }

    [Fact]
    public void Formatting_handles_units_and_durations()
    {
        Assert.Equal("1.5 GB", SysInfoFormat.Bytes(1610612736));
        Assert.Equal("512 B", SysInfoFormat.Bytes(512));
        Assert.Equal("42.0%", SysInfoFormat.Percent(42));
        Assert.Equal("2 天 3 小时 4 分", SysInfoFormat.Duration(new TimeSpan(2, 3, 4, 0)));
        Assert.Equal("3 分 5 秒", SysInfoFormat.Duration(new TimeSpan(0, 0, 3, 5)));
        Assert.Equal("1.0 Gbps", SysInfoFormat.BitsPerSecond(1_000_000_000));
    }

    [Fact]
    public void Collector_exposes_every_documented_variable()
    {
        var sampler = new SysInfoSampler();

        sampler.Sample();

        var values = new SysInfoCollector(sampler).Collect(5, DateTime.Now.AddMinutes(-2));

        Assert.All(SysInfoHelp.AllNames, name => Assert.True(values.ContainsKey(name), "缺少变量 " + name));
        Assert.Contains(Environment.MachineName, Assert.IsType<string>(values["machine"]));
        Assert.InRange(Convert.ToDouble(values["mem_percent"]), 0, 100);
        Assert.InRange(Convert.ToDouble(values["disk_percent"]), 0, 100);
        Assert.InRange(Convert.ToDouble(values["health_percent"]), 0, 100);
        Assert.True(Convert.ToInt32(values["cpu_count"]) >= 1);
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<string>(values["boot_time"])));
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<string>(values["disk_list"])));
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<string>(values["net_if_list"])));
    }

    [Fact]
    public void Plugin_replies_with_the_full_report()
    {
        var plugin = CreatePlugin();

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/sysinfo"))).Text;

            Assert.Contains(Environment.MachineName, text);
            Assert.Contains("开机：", text);
            Assert.DoesNotContain("{", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_uses_custom_template_and_variables()
    {
        var plugin = CreatePlugin(map =>
        {
            ((ConfigStringMap)map["Template"]).Value = "你好 {owner}（{machine}）CPU {cpu_usage_text}";
            ((ConfigKvMap)map["Variables"]).Value["owner"] = "管理员";
            ((ConfigKvMap)map["Variables"]).Value["machine"] = "自定义主机";
        });

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/sysinfo"))).Text;

            Assert.StartsWith("你好 管理员（自定义主机）CPU ", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_uses_the_topic_template()
    {
        var plugin = CreatePlugin(map =>
            ((ConfigStringMap)map["CpuTemplate"]).Value = "CPU 有 {cpu_count} 个线程");

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/sysinfo cpu"))).Text;

            Assert.Equal($"CPU 有 {Environment.ProcessorCount} 个线程", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_accepts_configured_heads_and_chinese_topics()
    {
        var plugin = CreatePlugin(map => ((ConfigListMap)map["Heads"]).Value = ["/状态"]);

        try
        {
            Assert.NotEmpty(Send(plugin, "/状态 cpu"));
            Assert.Empty(Send(plugin, "/sysinfo"));
            Assert.Contains("内存：", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/状态 内存"))).Text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_replies_with_help()
    {
        var plugin = CreatePlugin();

        try
        {
            var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/sysinfo help"))).Text;

            Assert.Contains("主题", text);
            Assert.Contains("cpu_usage_text", text);
            Assert.Contains("mem_percent_text", text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_replies_with_markdown_when_configured()
    {
        var plugin = CreatePlugin(map => ((ConfigBoolMap)map["UseMarkdown"]).Value = true);

        try
        {
            var reply = Assert.IsType<MarkdownMessage>(Assert.Single(Send(plugin, "/sysinfo os")));

            Assert.Contains("系统：", reply.Content);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Plugin_cooldown_blocks_repeat_queries()
    {
        var plugin = CreatePlugin(map => ((ConfigIntMap)map["CooldownSeconds"]).Value = 60);
        var uuid = Guid.NewGuid();

        try
        {
            Assert.NotEmpty(Send(plugin, "/sysinfo", uuid: uuid));

            var second = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/sysinfo", uuid: uuid)));

            Assert.Contains("频繁", second.Text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Disabled_plugin_is_silent()
    {
        var plugin = CreatePlugin();

        try
        {
            Assert.True(plugin.Disable());
            Assert.Empty(Send(plugin, "/sysinfo"));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Config_is_persisted_and_reloaded()
    {
        var directory = Path.Combine(Root, "sysinfo-persist-" + Guid.NewGuid().ToString("N"));
        var first = new SystemInfoPlugin.PluginMain();

        Assert.True(first.Init(directory));

        var map = first.ConfigMap();

        ((ConfigStringMap)map["Template"]).Value = "自定义 {machine}";
        ((ConfigKvMap)map["Variables"]).Value["owner"] = "管理员";
        first.UpdateMap(map);

        Assert.True(File.Exists(first.ConfigFile));

        var second = new SystemInfoPlugin.PluginMain();

        Assert.True(second.Init(directory));

        Assert.Equal("自定义 {machine}", Assert.IsType<ConfigStringMap>(second.ConfigMap()["Template"]).Value);
        Assert.Equal("管理员", Assert.IsType<ConfigKvMap>(second.ConfigMap()["Variables"]).Value["owner"]);
    }

    [Fact]
    public void Plugin_declares_states()
    {
        var plugin = new SystemInfoPlugin.PluginMain();

        plugin.Init(Path.Combine(Root, "sysinfo-states-" + Guid.NewGuid().ToString("N")));
        plugin.RegisterEventHook(new ComponentRegister(plugin, "sysinfo"));

        try
        {
            var states = StateRegistry.Get(plugin);

            Assert.True(states.ContainsKey("queries"));
            Assert.True(states.ContainsKey("cpu"));
            Assert.True(states.ContainsKey("memory"));
            Assert.True(states.ContainsKey("disk"));
            Assert.True(states.ContainsKey("topics"));
        }
        finally
        {
            EventManager.Unregister(plugin);
        }
    }

    /// <summary>
    /// 建一个用临时目录的插件，默认关掉冷却方便连续测试
    /// </summary>
    private SystemInfoPlugin.PluginMain CreatePlugin(Action<Dictionary<string, ConfigMap>>? configure = null)
    {
        var plugin = new SystemInfoPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "sysinfo-" + Guid.NewGuid().ToString("N"))));

        var map = plugin.ConfigMap();

        ((ConfigIntMap)map["CooldownSeconds"]).Value = 0;
        configure?.Invoke(map);
        plugin.UpdateMap(map);

        Assert.True(plugin.Enable());

        return plugin;
    }

    /// <summary>
    /// 发一条消息，拿回回复
    /// </summary>
    private static List<BaseMessage> Send(SystemInfoPlugin.PluginMain plugin, string text,
        string sender = "tester", Guid? uuid = null)
    {
        var message = new ProxyMessage
        {
            Id = "qq",
            Uuid = uuid ?? Guid.NewGuid(),
            SenderType = MessageSenderType.Group,
            Sender = sender,
            Target = "group",
            Message = new TextMessage(text)
        };

        return plugin.Handle(message);
    }
}
