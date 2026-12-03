using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "GitHubCard",
        Id = "githubcard",
        Version = "1.0.0",
        Description = "GitHub 仓库 / 用户卡片：WebView2 渲染仓库、用户和 README，qqproxy 可带网址按钮",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "GitHubCardPlugin.dll"
        ],
        Deps =
        [
            new DepInfoObj
            {
                Type = DepType.Component,
                Id = "qqlib",
                Version = ">=1.0.0"
            },
            new DepInfoObj
            {
                Type = DepType.Nuget,
                Id = "Microsoft.Web.WebView2",
                Version = "1.0.4370.26"
            }
        ]
    };
}
