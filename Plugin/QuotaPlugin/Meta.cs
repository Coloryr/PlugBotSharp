using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "QuotaPlugin",
        Id = "quota",
        Version = "1.0.0",
        Description = "查询本群今天的主动消息额度（QQ 群，读 QQ 代理的 quota.json）",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "QuotaPlugin.dll"
        ],
        Deps = []
    };
}
