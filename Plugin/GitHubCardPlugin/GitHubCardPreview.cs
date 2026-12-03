namespace GitHubCardPlugin;

/// <summary>
/// 面板预览用的示例仓库 / 用户，不查接口
/// </summary>
public static class GitHubCardPreview
{
    /// <summary>
    /// 示例仓库
    /// </summary>
    public static GitHubRepoInfo Repo()
    {
        var now = DateTimeOffset.UtcNow;

        return new GitHubRepoInfo(
            "octocat",
            "Hello-World",
            "octocat/Hello-World",
            "My first repository on GitHub! 这是一个用于预览的示例仓库描述。",
            "https://github.com/octocat/Hello-World",
            "https://avatars.githubusercontent.com/u/583231?v=4",
            "",
            12345,
            678,
            90,
            12,
            "C#",
            "MIT",
            ["dotnet", "github", "card", "preview"],
            false,
            false,
            "main",
            "",
            now.AddYears(-8),
            now.AddDays(-2),
            now.AddDays(-2),
            2048,
            "");
    }

    /// <summary>
    /// 示例用户
    /// </summary>
    public static GitHubUserInfo User()
    {
        var now = DateTimeOffset.UtcNow;

        return new GitHubUserInfo(
            "octocat",
            "The Octocat",
            "https://github.com/octocat",
            "https://avatars.githubusercontent.com/u/583231?v=4",
            "",
            "GitHub 吉祥物，喜欢代码、咖啡和开源。",
            "@github",
            "https://github.blog",
            "San Francisco",
            "octocat",
            "User",
            12345,
            678,
            90,
            12,
            now.AddYears(-12),
            now.AddDays(-1),
            true);
    }
}
