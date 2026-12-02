using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "QaPlugin",
        Id = "qa",
        Version = "2.0.0",
        Description = "问答组件：文本 / 图片问答 + 按钮矩阵，配置和内容分开管理",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "QaPlugin.dll"
        ],
        Deps =
        [
            new DepInfoObj
            {
                Type = DepType.Component,
                Id = "qqlib",
                Version = ">=1.0.0"
            }
        ]
    };
}