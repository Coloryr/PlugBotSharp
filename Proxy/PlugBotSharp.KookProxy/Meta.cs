using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "KookProxy",
        Id = "kookproxy",
        Version = "1.0.0",
        Description = "KOOK 代理",
        Type = ComponentType.Proxy,
        Dlls =
        [
            "PlugBotSharp.KookProxy.dll"
        ],
        Deps =
        [
            new DepInfoObj { Type = DepType.Component, Id = "kooklib", Version = ">=1.0.0" }
        ]
    };
}
