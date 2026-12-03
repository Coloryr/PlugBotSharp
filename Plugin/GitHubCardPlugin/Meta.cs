using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "GitHubCard",
        Id = "githubcard",
        Version = "1.0.0",
        Description = "把 GitHub 仓库渲染成图片：用 WebView2 跑 HTML，发仓库卡片图",
        Type = ComponentType.Plugin,
        Dlls =
        [
            "GitHubCardPlugin.dll",
            "Microsoft.Web.WebView2.Core.dll"
        ],
        Deps =
        [
            new DepInfoObj
            {
                Type = DepType.Nuget,
                Id = "Microsoft.Web.WebView2",
                Version = "1.0.4370.26"
            }
        ]
    };
}
