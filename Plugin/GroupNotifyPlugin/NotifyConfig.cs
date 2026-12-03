using PlugBotSharp.Api.Configs;

namespace GroupNotifyPlugin;

/// <summary>
/// 进群 / 退群插件的配置，落盘到 Configs/groupnotify/Config.json
/// </summary>
public sealed class NotifyConfig
{
    /// <summary>
    /// 进群欢迎语，支持 \n 和 {group} {operator}，留空就不发
    /// </summary>
    public string Welcome { get; set; } = "感谢邀请！发送 /帮助 看看我能做什么。";

    /// <summary>
    /// 退群通知发到哪（群或用户的 openid），留空就只记录不通知
    /// </summary>
    public string LeaveNotify { get; set; } = "";

    /// <summary>
    /// 退群通知的目标是不是群，false 就是私聊
    /// </summary>
    public bool LeaveNotifyGroup { get; set; } = true;

    /// <summary>
    /// 退群通知的内容，支持 \n 和 {group} {operator}
    /// </summary>
    public string LeaveText { get; set; } = "机器人已退出群：{group}\\n操作者：{operator}";

    /// <summary>
    /// 私聊机器人发这个命令，就把自己绑定成退群通知的目标
    /// </summary>
    public string BindCommand { get; set; } = "/绑定通知";

    /// <summary>
    /// 私聊机器人发这个命令，取消绑定
    /// </summary>
    public string UnbindCommand { get; set; } = "/解绑通知";

    /// <summary>
    /// 修掉不合理的值
    /// </summary>
    public void Normalize()
    {
        Welcome ??= "";
        LeaveNotify = LeaveNotify?.Trim() ?? "";
        LeaveText = string.IsNullOrWhiteSpace(LeaveText)
            ? "机器人已退出群：{group}\\n操作者：{operator}"
            : LeaveText;
        BindCommand = string.IsNullOrWhiteSpace(BindCommand) ? "/绑定通知" : BindCommand.Trim();
        UnbindCommand = string.IsNullOrWhiteSpace(UnbindCommand) ? "/解绑通知" : UnbindCommand.Trim();
    }

    /// <summary>
    /// 拼面板配置项
    /// </summary>
    /// <returns>配置项</returns>
    public Dictionary<string, ConfigMap> ToConfigMap()
    {
        return new Dictionary<string, ConfigMap>
        {
            ["Welcome"] = new ConfigStringMap
            {
                Key = "Welcome",
                Value = Welcome,
                Default = "感谢邀请！发送 /帮助 看看我能做什么。",
                MaxLength = 1000,
                Description = "机器人进群时发的欢迎语，留空就不发；支持 \\n 换行和 {group} {operator}"
            },
            ["LeaveNotify"] = new ConfigStringMap
            {
                Key = "LeaveNotify",
                Value = LeaveNotify,
                Default = "",
                MaxLength = 128,
                Description = "退群时把通知发到这个 openid（群或用户），留空就只记录；私聊机器人发绑定命令可以自动填成你自己"
            },
            ["LeaveNotifyGroup"] = new ConfigBoolMap
            {
                Key = "LeaveNotifyGroup",
                Value = LeaveNotifyGroup,
                Default = true,
                Description = "退群通知的目标是群（开）还是单个用户（关）"
            },
            ["LeaveText"] = new ConfigStringMap
            {
                Key = "LeaveText",
                Value = LeaveText,
                Default = "机器人已退出群：{group}\\n操作者：{operator}",
                MaxLength = 1000,
                Description = "退群通知的内容，支持 \\n 换行和 {group} {operator}"
            },
            ["BindCommand"] = new ConfigStringMap
            {
                Key = "BindCommand",
                Value = BindCommand,
                Default = "/绑定通知",
                MaxLength = 32,
                Description = "私聊机器人发这个命令，就把自己绑定成退群通知的目标（会记下你的 openid）"
            },
            ["UnbindCommand"] = new ConfigStringMap
            {
                Key = "UnbindCommand",
                Value = UnbindCommand,
                Default = "/解绑通知",
                MaxLength = 32,
                Description = "私聊机器人发这个命令，取消退群通知的绑定"
            }
        };
    }
}