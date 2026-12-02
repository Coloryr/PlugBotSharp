using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "Mcmod",
        Id = "mcmod",
        Version = "1.0.0",
        Description = "MC百科模组搜索：按关键词查模组，返回 mcmod.cn 条目链接",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "McmodPlugin.dll"
        ],
        Deps = []
    };
}
