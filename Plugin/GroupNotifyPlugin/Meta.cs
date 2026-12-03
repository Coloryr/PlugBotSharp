using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "GroupNotifyPlugin",
        Id = "groupnotify",
        Version = "1.0.0",
        Description = "机器人进群 / 退群时的反应：进群欢迎、退群通知、记录已加入的群",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "GroupNotifyPlugin.dll"
        ],
        Deps = []
    };
}
