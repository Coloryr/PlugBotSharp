using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "DiscordProxy",
        Id = "discordproxy",
        Version = "1.0.0",
        Description = "Discord 代理",
        Type = ComponentType.Proxy,
        Dlls =
        [
            "PlugBotSharp.DiscordProxy.dll"
        ],
        Deps =
        [
            new DepInfoObj { Type = DepType.Component, Id = "discordlib", Version = ">=1.0.0" }
        ]
    };
}
