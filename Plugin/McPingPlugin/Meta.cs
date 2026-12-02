using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "McPing",
        Id = "mcping",
        Version = "3.0.0",
        Description = "Minecraft 服务器状态查询：Java / 基岩版 ping，MOTD 渲染成图片",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "McPingPlugin.dll"
        ],
        Deps =
        [
            new DepInfoObj
            {
                Type = DepType.Nuget,
                Id = "SkiaSharp",
                Version = "4.157.0"
            }
        ]
    };
}
