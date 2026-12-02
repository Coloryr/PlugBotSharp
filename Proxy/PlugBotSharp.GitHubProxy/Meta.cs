using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "GitHubProxy",
        Id = "githubproxy",
        Version = "1.0.0",
        Description = "GitHub Webhook 代理",
        Type = ComponentType.Proxy,
        Dlls =
        [
            "PlugBotSharp.GitHubProxy.dll"
        ],
        Deps =
        [
            new DepInfoObj { Type = DepType.Component, Id = "githublib", Version = ">=1.0.0" }
        ]
    };
}
