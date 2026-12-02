using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "DiscordLib",
        Id = "discordlib",
        Version = "1.0.0",
        Description = "Discord 平台模型和接口",
        Type = ComponentType.Lib,
        Dlls =
        [
            "PlugBotSharp.DiscordLib.dll"
        ],
        Deps = []
    };
}
