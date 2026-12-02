using PlugBotSharp.Api.Configs;

public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "GitHubLib",
        Id = "githublib",
        Version = "1.0.0",
        Description = "GitHub Webhook 模型和接口",
        Type = ComponentType.Lib,
        Dlls =
        [
            "PlugBotSharp.GitHubLib.dll"
        ],
        Deps = []
    };
}
