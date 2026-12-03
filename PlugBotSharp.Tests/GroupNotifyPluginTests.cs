using System.Text.Json.Nodes;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Tests;

/// <summary>
/// 进群 / 退群插件：欢迎语、退群通知、群列表状态
/// </summary>
public class GroupNotifyPluginTests : ComponentTestBase
{
    [Fact]
    public async Task Joining_sends_the_welcome_and_records_the_group()
    {
        var plugin = Create();

        var replies = await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op" });

        Assert.Equal("感谢邀请！发送 /帮助 看看我能做什么。",
            Assert.IsType<TextMessage>(Assert.Single(replies)).Text);

        Assert.True(plugin.Groups.ContainsKey("g1"));

        var states = StateRegistry.Get(plugin);

        Assert.Equal(1, Convert.ToInt32(states["joined"].Value));

        var groups = Assert.IsType<Dictionary<string, object?>>(states["groups"].Value);

        Assert.True(groups.ContainsKey("g1"));
    }

    [Fact]
    public async Task Joining_also_notifies_the_bound_user()
    {
        var plugin = Create();

        await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        ProxyMessage? context = null;
        BaseMessage? sent = null;

        plugin.SendOverride = (msg, reply) =>
        {
            context = msg;
            sent = reply;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op" });

        Assert.Equal(MessageSenderType.User, context!.SenderType);
        Assert.Equal("user-1", context.Target);
        Assert.Contains("g1", Assert.IsType<TextMessage>(sent).Text);
    }

    [Fact]
    public async Task Join_notice_is_skipped_without_a_target()
    {
        var plugin = Create();

        var called = false;

        plugin.SendOverride = (_, _) =>
        {
            called = true;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1" });

        Assert.False(called);
    }

    [Fact]
    public async Task Join_notice_can_be_turned_off_with_empty_text()
    {
        var plugin = Create();

        await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");
        plugin.SetReplies(plugin.Welcome, plugin.LeaveText, "");

        var called = false;

        plugin.SendOverride = (_, _) =>
        {
            called = true;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1" });

        Assert.False(called);
    }

    [Fact]
    public async Task Empty_welcome_is_silent()
    {
        var plugin = Create();

        plugin.SetReplies("", plugin.LeaveText, plugin.JoinText);

        var replies = await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1" });

        Assert.Empty(replies);
        Assert.True(plugin.Groups.ContainsKey("g1"));
    }

    [Fact]
    public async Task Welcome_can_use_variables()
    {
        var plugin = Create();

        plugin.SetReplies("欢迎 {operator} 加入 {group}", plugin.LeaveText, plugin.JoinText);

        var replies = await SendAsync(plugin,
            new GroupAddRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op1" });

        Assert.Equal("欢迎 op1 加入 g1", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
    }

    [Fact]
    public async Task Leaving_removes_the_group_and_counts()
    {
        var plugin = Create();

        await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1" });
        var replies = await SendAsync(plugin, new GroupDelRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op" });

        Assert.Empty(replies);
        Assert.False(plugin.Groups.ContainsKey("g1"));

        var states = StateRegistry.Get(plugin);

        Assert.Equal(1, Convert.ToInt32(states["joined"].Value));
        Assert.Equal(1, Convert.ToInt32(states["left"].Value));

        var groups = Assert.IsType<Dictionary<string, object?>>(states["groups"].Value);

        Assert.False(groups.ContainsKey("g1"));
    }

    [Fact]
    public async Task Leaving_sends_the_configured_notification()
    {
        var plugin = Create(map => SetString(map, "LeaveNotify", "admin-group"));

        plugin.SetReplies(plugin.Welcome, "退出 {group}，操作者 {operator}", plugin.JoinText);

        ProxyMessage? context = null;
        BaseMessage? sent = null;

        plugin.SendOverride = (msg, reply) =>
        {
            context = msg;
            sent = reply;

            return Task.CompletedTask;
        };

        var replies = await SendAsync(plugin, new GroupDelRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op" });

        Assert.Empty(replies);
        Assert.NotNull(context);
        Assert.Equal("admin-group", context!.Target);
        Assert.Equal(MessageSenderType.Group, context.SenderType);
        Assert.Equal("退出 g1，操作者 op", Assert.IsType<TextMessage>(sent).Text);
    }

    [Fact]
    public async Task Leave_notification_can_target_a_user()
    {
        var plugin = Create(map =>
        {
            SetString(map, "LeaveNotify", "user-1");
            SetBool(map, "LeaveNotifyGroup", false);
        });

        ProxyMessage? context = null;

        plugin.SendOverride = (msg, _) =>
        {
            context = msg;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupDelRobotMessage { GroupOpenId = "g1" });

        Assert.Equal(MessageSenderType.User, context!.SenderType);
        Assert.Equal("user-1", context.Target);
    }

    [Fact]
    public async Task No_notification_without_a_target()
    {
        var plugin = Create();

        var called = false;

        plugin.SendOverride = (_, _) =>
        {
            called = true;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupDelRobotMessage { GroupOpenId = "g1" });

        Assert.False(called);
    }

    [Fact]
    public async Task Other_events_are_ignored()
    {
        var plugin = Create();

        var replies = await SendAsync(plugin,
            new GroupMemberAddMessage { GroupOpenId = "g1", MemberOpenId = "u1" });

        Assert.Empty(replies);
        Assert.Empty(plugin.Groups);
    }

    [Fact]
    public async Task Disabled_plugin_ignores_events()
    {
        var plugin = Create();

        plugin.Disable();

        Assert.Empty(await SendAsync(plugin, new GroupAddRobotMessage { GroupOpenId = "g1" }));
        Assert.Empty(plugin.Groups);
    }

    [Fact]
    public void Config_only_has_target_and_commands()
    {
        var plugin = new GroupNotifyPlugin.PluginMain();

        Assert.Equal(
            new[] { "AllowBind", "BindCommand", "LeaveNotify", "LeaveNotifyGroup", "UnbindCommand" },
            plugin.ConfigMap().Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task Private_chat_bind_command_sets_the_target()
    {
        var plugin = Create();

        var replies = await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        Assert.Contains("已绑定", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
        Assert.Equal("user-1", plugin.NotifyTarget);
        Assert.Equal("user", plugin.NotifyKind);

        plugin.Reload();

        Assert.Equal("user-1", plugin.NotifyTarget);
    }

    [Fact]
    public async Task Bind_command_in_a_group_is_rejected()
    {
        var plugin = Create();

        var replies = await SendAsync(plugin, new TextMessage("/绑定通知"));

        Assert.Contains("私聊", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
        Assert.Equal("", plugin.NotifyTarget);
        Assert.Equal("none", plugin.NotifyKind);
    }

    [Fact]
    public async Task Bind_is_ignored_when_the_switch_is_off()
    {
        var plugin = Create();

        var map = plugin.ConfigMap();

        SetBool(map, "AllowBind", false);
        plugin.UpdateMap(map);

        Assert.False(plugin.AllowBind);

        var replies = await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        Assert.Empty(replies);
        Assert.Equal("", plugin.NotifyTarget);
        Assert.Equal("none", plugin.NotifyKind);
    }

    [Fact]
    public async Task Unbind_is_ignored_when_the_switch_is_off()
    {
        var plugin = Create();

        await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        var map = plugin.ConfigMap();

        SetBool(map, "AllowBind", false);
        plugin.UpdateMap(map);

        var replies = await SendAsync(plugin, new TextMessage("/解绑通知"), MessageSenderType.User, "user-1");

        Assert.Empty(replies);
        Assert.Equal("user-1", plugin.NotifyTarget);
    }

    [Fact]
    public async Task Unbind_command_clears_the_target()
    {
        var plugin = Create();

        await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        var replies = await SendAsync(plugin, new TextMessage("/解绑通知"), MessageSenderType.User, "user-1");

        Assert.Contains("取消", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
        Assert.Equal("", plugin.NotifyTarget);
        Assert.Equal("none", plugin.NotifyKind);
    }

    [Fact]
    public async Task Leave_notification_goes_to_the_bound_user()
    {
        var plugin = Create();

        await SendAsync(plugin, new TextMessage("/绑定通知"), MessageSenderType.User, "user-1");

        ProxyMessage? context = null;
        BaseMessage? sent = null;

        plugin.SendOverride = (msg, reply) =>
        {
            context = msg;
            sent = reply;

            return Task.CompletedTask;
        };

        await SendAsync(plugin, new GroupDelRobotMessage { GroupOpenId = "g1", OperatorOpenId = "op" });

        Assert.Equal(MessageSenderType.User, context!.SenderType);
        Assert.Equal("user-1", context.Target);
        Assert.Contains("g1", Assert.IsType<TextMessage>(sent).Text);
    }

    [Fact]
    public void Time_variable_is_replaced()
    {
        var time = new DateTime(2026, 12, 3, 10, 20, 30);

        Assert.Equal("退出 g 2026-12-03 10:20:30",
            GroupNotifyPlugin.PluginMain.Format("退出 {group} {time}", "g", "o", time));
    }

    [Fact]
    public void Reply_panel_exposes_both_templates()
    {
        var plugin = Create();

        var view = Assert.Single(plugin.GetPanelView());

        Assert.Equal("回复内容", view.Title);
        Assert.Contains("id=\"welcome\"", view.Html);
        Assert.DoesNotContain("id=\"allowBind\"", view.Html);
        Assert.Contains("id=\"join\"", view.Html);
        Assert.Contains("id=\"leave\"", view.Html);
        Assert.Contains("panelAction", view.Html);

        var data = Assert.IsType<JsonObject>(
            plugin.InvokePanelAction("reply", new JsonObject { ["action"] = "load" }).GetAwaiter().GetResult().Data);

        Assert.Equal(plugin.Welcome, data["welcome"]!.GetValue<string>());
        Assert.Equal(plugin.JoinText.Replace("\\n", "\n"), data["joinText"]!.GetValue<string>());
        Assert.Equal(plugin.LeaveText.Replace("\\n", "\n"), data["leaveText"]!.GetValue<string>());
        Assert.Contains("感谢邀请", data["welcomePreview"]!.GetValue<string>());
        Assert.Equal("", data["notify"]!.GetValue<string>());
        Assert.Equal("none", data["notifyKind"]!.GetValue<string>());
        Assert.Equal("/绑定通知", data["bindCommand"]!.GetValue<string>());
        Assert.True(data["allowBind"]!.GetValue<bool>());

        var variables = data["variables"]!.AsArray().Select(item => item!["name"]!.GetValue<string>()).ToArray();

        Assert.Contains("{group}", variables);
        Assert.Contains("{operator}", variables);
        Assert.Contains("{time}", variables);
    }

    [Fact]
    public void Reply_panel_saves_both_templates()
    {
        var plugin = Create();

        var saved = plugin.InvokePanelAction("reply", new JsonObject
        {
            ["action"] = "save",
            ["welcome"] = "欢迎 {operator} 来到 {group}",
            ["joinText"] = "加入 {group}",
            ["leaveText"] = "已退出 {group}（{time}）"
        }).GetAwaiter().GetResult();

        Assert.True(saved.Ok);

        var data = Assert.IsType<JsonObject>(saved.Data);

        Assert.Equal("欢迎 示例操作者 来到 示例群", data["welcomePreview"]!.GetValue<string>());
        Assert.Equal("加入 示例群", data["joinPreview"]!.GetValue<string>());
        Assert.StartsWith("已退出 示例群（", data["leavePreview"]!.GetValue<string>());

        // 配置页同步，重读后也还在
        Assert.Equal("欢迎 {operator} 来到 {group}", plugin.Welcome);
        Assert.Equal("加入 {group}", plugin.JoinText);
        Assert.Equal("已退出 {group}（{time}）", plugin.LeaveText);

        plugin.Reload();

        Assert.Equal("欢迎 {operator} 来到 {group}", plugin.Welcome);
    }

    [Fact]
    public void Reply_panel_converts_multiline_to_escaped_storage()
    {
        var plugin = Create();

        plugin.InvokePanelAction("reply", new JsonObject
        {
            ["action"] = "save",
            ["welcome"] = "第一行\n第二行",
            ["joinText"] = "进群",
            ["leaveText"] = "通知"
        }).GetAwaiter().GetResult();

        Assert.Equal("第一行\\n第二行", plugin.Welcome);

        var data = Assert.IsType<JsonObject>(
            plugin.InvokePanelAction("reply", new JsonObject { ["action"] = "load" }).GetAwaiter().GetResult().Data);

        Assert.Equal("第一行\n第二行", data["welcome"]!.GetValue<string>());
    }

    [Fact]
    public void Reply_panel_preview_uses_sample_values()
    {
        var plugin = Create();

        var result = plugin.InvokePanelAction("reply", new JsonObject
        {
            ["action"] = "preview",
            ["field"] = "welcome",
            ["template"] = "欢迎 {group}"
        }).GetAwaiter().GetResult();

        Assert.Equal("欢迎 示例群", Assert.IsType<JsonObject>(result.Data)["preview"]!.GetValue<string>());
    }

    [Fact]
    public void Reply_panel_resets_to_defaults()
    {
        var plugin = Create();

        plugin.SetReplies("临时欢迎", "临时通知", "临时进群");

        var reset = plugin.InvokePanelAction("reply", new JsonObject { ["action"] = "reset" })
            .GetAwaiter().GetResult();

        Assert.True(reset.Ok);
        Assert.Equal("感谢邀请！发送 /帮助 看看我能做什么。", plugin.Welcome);
        Assert.Contains("机器人已退出群", plugin.LeaveText);
    }

    [Fact]
    public void Template_replaces_newlines_and_variables()
    {
        Assert.Equal("a\nb g o", GroupNotifyPlugin.PluginMain.Format("a\\nb {group} {operator}", "g", "o"));
    }

    /// <summary>
    /// 造一个装好、注册过事件的插件
    /// </summary>
    private GroupNotifyPlugin.PluginMain Create(Action<Dictionary<string, ConfigMap>>? configure = null)
    {
        var plugin = new GroupNotifyPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "gn-" + Guid.NewGuid().ToString("N"))));
        Assert.True(plugin.Enable());

        plugin.RegisterEventHook(new ComponentRegister(plugin, "groupnotify"));

        if (configure is not null)
        {
            var map = plugin.ConfigMap();

            configure(map);
            plugin.UpdateMap(map);
        }

        return plugin;
    }

    /// <summary>
    /// 发一个事件，收插件的回复
    /// </summary>
    private static async Task<List<BaseMessage>> SendAsync(GroupNotifyPlugin.PluginMain plugin, BaseMessage message,
        MessageSenderType type = MessageSenderType.Group, string sender = "operator")
    {
        var replies = new List<BaseMessage>();

        await plugin.HandleAsync(new ProxyMessage
        {
            Id = "qqproxy",
            Uuid = Guid.NewGuid(),
            SenderType = type,
            Sender = sender,
            Target = "group",
            Message = message
        }, reply =>
        {
            replies.Add(reply);

            return Task.CompletedTask;
        });

        return replies;
    }

    private static void SetString(Dictionary<string, ConfigMap> map, string key, string value)
    {
        ((ConfigStringMap)map[key]).Value = value;
    }

    private static void SetBool(Dictionary<string, ConfigMap> map, string key, bool value)
    {
        ((ConfigBoolMap)map[key]).Value = value;
    }
}