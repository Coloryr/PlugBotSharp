using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "KookLib",
        Id = "kooklib",
        Version = "1.0.0",
        Description = "KOOK 平台模型和接口",
        Type = ComponentType.Lib,
        Dlls =
        [
            "PlugBotSharp.KookLib.dll"
        ],
        Deps = []
    };
}
