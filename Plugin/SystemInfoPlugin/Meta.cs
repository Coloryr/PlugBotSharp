using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "SystemInfo",
        Id = "sysinfo",
        Version = "1.0.0",
        Description = "系统信息与状态查询：CPU / 内存 / 磁盘 / 网络 / 进程，回复模板和变量可在面板配置",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "SystemInfoPlugin.dll"
        ],
        Deps = []
    };
}
