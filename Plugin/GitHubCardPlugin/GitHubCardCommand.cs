using PlugBotSharp.Api.Messages;

namespace GitHubCardPlugin;

/// <summary>
/// owner/repo
/// </summary>
/// <param name="Owner">拥有者</param>
/// <param name="Name">仓库名</param>
public sealed record GitHubRepoRef(string Owner, string Name)
{
    /// <summary>
    /// owner/repo
    /// </summary>
    public string FullName => Owner + "/" + Name;

    /// <summary>
    /// 从 owner/repo、GitHub 链接、git@github.com:owner/repo.git 里解析仓库
    /// </summary>
    /// <param name="input">输入</param>
    /// <param name="repo">解析结果</param>
    /// <returns>是否解析成功</returns>
    public static bool TryParse(string? input, out GitHubRepoRef repo)
    {
        repo = new GitHubRepoRef("", "");

        var text = (input ?? "").Trim().Trim('<', '>').Trim();

        if (text.Length == 0)
        {
            return false;
        }

        const string gitPrefix = "git@github.com:";
        const string githubPrefix = "github.com/";
        const string wwwPrefix = "www.github.com/";

        if (text.StartsWith(gitPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = "https://github.com/" + text[gitPrefix.Length..];
        }
        else if (text.StartsWith(githubPrefix, StringComparison.OrdinalIgnoreCase)
                 || text.StartsWith(wwwPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text;
        }

        string[] segments;

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                && !uri.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            segments = uri.AbsolutePath.Trim('/').Split('/');
        }
        else
        {
            segments = text.Trim('/').Split('/');
        }

        var parts = segments.Where(part => part.Length > 0).ToArray();

        if (parts.Length < 2)
        {
            return false;
        }

        var owner = Uri.UnescapeDataString(parts[0]);
        var name = Uri.UnescapeDataString(parts[1]);

        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase) && name.Length > 4)
        {
            name = name[..^4];
        }

        if (!IsValidPart(owner) || !IsValidPart(name))
        {
            return false;
        }

        repo = new GitHubRepoRef(owner, name);

        return true;
    }

    /// <summary>
    /// GitHub 会接受的名字：字母、数字、-、_、.，不能是纯点
    /// </summary>
    private static bool IsValidPart(string part)
    {
        if (part.Length is 0 or > 100 || part is "." or "..")
        {
            return false;
        }

        foreach (var ch in part)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_' or '.'))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// GitHub 用户名
/// </summary>
/// <param name="Login">登录名</param>
public sealed record GitHubUserRef(string Login)
{
    /// <summary>
    /// 从用户名或 @用户名 里解析
    /// </summary>
    /// <param name="input">输入</param>
    /// <param name="user">解析结果</param>
    /// <returns>是否解析成功</returns>
    public static bool TryParse(string? input, out GitHubUserRef user)
    {
        var text = (input ?? "").Trim().TrimStart('@');

        if (text.Length is 0 or > 39 || text[0] == '-' || text[^1] == '-')
        {
            user = null!;

            return false;
        }

        foreach (var ch in text)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-')
            {
                user = null!;

                return false;
            }
        }

        user = new GitHubUserRef(text);

        return true;
    }
}

/// <summary>
/// 解析出来的命令类型
/// </summary>
public enum GitHubCardCommandKind
{
    /// <summary>
    /// 不是本插件的命令
    /// </summary>
    None,
    /// <summary>
    /// 用法帮助
    /// </summary>
    Help,
    /// <summary>
    /// 渲染仓库卡片
    /// </summary>
    Render,
    /// <summary>
    /// 渲染 README
    /// </summary>
    Readme,
    /// <summary>
    /// 渲染用户卡片
    /// </summary>
    User,
    /// <summary>
    /// 参数不对
    /// </summary>
    Invalid
}

/// <summary>
/// 解析出来的命令
/// </summary>
/// <param name="Kind">命令类型</param>
/// <param name="Repo">仓库</param>
/// <param name="Message">参数不对时要回的内容</param>
/// <param name="Theme">命令里指定的主题 dark / light，没写就是 null</param>
/// <param name="User">用户</param>
public readonly record struct GitHubCardCommand(GitHubCardCommandKind Kind, GitHubRepoRef? Repo = null,
    string Message = "", string? Theme = null, GitHubUserRef? User = null)
{
    /// <summary>
    /// 是不是本插件的命令
    /// </summary>
    public bool IsCommand => Kind != GitHubCardCommandKind.None;
}

/// <summary>
/// 把一条消息解析成「仓库卡片」命令
/// </summary>
public static class GitHubCardCommandParser
{
    /// <summary>
    /// 解析命令
    /// </summary>
    /// <param name="text">消息文本</param>
    /// <param name="heads">命令头</param>
    /// <returns>解析结果</returns>
    public static GitHubCardCommand Parse(string? text, IReadOnlyList<string>? heads, string? help = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        var content = text.Trim();
        var head = MatchHead(content, heads);

        if (head is null)
        {
            return default;
        }

        var rest = content[head.Length..].Trim();

        if (rest.Length == 0)
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Help);
        }

        var tokens = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        string? theme = null;
        var parts = new List<string>(tokens);

        // 主题只认最后一个词：/gh owner/repo dark
        if (parts[^1].ToLowerInvariant() is "dark" or "light")
        {
            theme = parts[^1].ToLowerInvariant();
            parts.RemoveAt(parts.Count - 1);
        }
        else if (parts[0].ToLowerInvariant() is "dark" or "light")
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "主题写在指令最后面\n" + Usage(head, help));
        }

        if (parts.Any(part => part.ToLowerInvariant() is "dark" or "light"))
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "主题只能写一个 dark 或 light\n" + Usage(head, help));
        }

        var readme = false;

        if (parts.Count > 0 && parts[0].Equals("readme", StringComparison.OrdinalIgnoreCase))
        {
            readme = true;
            parts.RemoveAt(0);
        }
        else if (parts.Count > 0 && parts[^1].Equals("readme", StringComparison.OrdinalIgnoreCase))
        {
            readme = true;
            parts.RemoveAt(parts.Count - 1);
        }

        if (readme)
        {
            if (parts.Count == 0)
            {
                return new GitHubCardCommand(GitHubCardCommandKind.Readme, Theme: theme);
            }

            if (parts.Count == 1 && GitHubRepoRef.TryParse(parts[0], out var readmeRepo))
            {
                return new GitHubCardCommand(GitHubCardCommandKind.Readme, readmeRepo, Theme: theme);
            }

            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "仓库地址不合法，要 owner/repo 或 GitHub 链接\n" + Usage(head, help));
        }

        if (parts.Count == 0)
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "缺少仓库或用户名\n" + Usage(head, help));
        }

        if (parts[0].Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            parts.RemoveAt(0);

            if (parts.Count == 1 && GitHubUserRef.TryParse(parts[0], out var explicitUser))
            {
                return new GitHubCardCommand(GitHubCardCommandKind.User, Theme: theme, User: explicitUser);
            }

            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "用户名不合法\n" + Usage(head, help));
        }

        if (parts.Count != 1)
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid, Message: "参数太多\n" + Usage(head, help));
        }

        var target = parts[0];

        if (target.StartsWith('@'))
        {
            if (GitHubUserRef.TryParse(target, out var atUser))
            {
                return new GitHubCardCommand(GitHubCardCommandKind.User, Theme: theme, User: atUser);
            }

            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "用户名不合法\n" + Usage(head, help));
        }

        if (GitHubRepoRef.TryParse(target, out var repo))
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Render, repo, Theme: theme);
        }

        if (GitHubUserRef.TryParse(target, out var user))
        {
            return new GitHubCardCommand(GitHubCardCommandKind.User, Theme: theme, User: user);
        }

        return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
            Message: "仓库地址或用户名不合法\n" + Usage(head, help));
    }

    /// <summary>
    /// 内置帮助信息，{head} / {theme} / {width} 会被替换
    /// </summary>
    public const string DefaultHelp = """
        用法（主题写在最后）：
          {head} <owner/repo> [dark|light]            渲染仓库卡片
          {head} <用户名> [dark|light]                渲染用户卡片
          {head} user <用户名> [dark|light]           渲染用户卡片
          {head} readme [owner/repo] [dark|light]     渲染 README（不带仓库时用最近查询的仓库）
        例：{head} torvalds/linux
        例：{head} torvalds light
        例：{head} user octocat dark
        例：{head} readme dark
        例：{head} readme https://github.com/ppy/osu dark
        不写 dark / light 时用设置里的默认主题
        默认主题：{theme}（命令最后写 dark / light 可覆盖） · 宽度 {width}px
        """;

    /// <summary>
    /// 用法说明
    /// </summary>
    /// <param name="head">命令头</param>
    /// <param name="help">自定义帮助信息，空就用内置</param>
    /// <returns>说明文本</returns>
    public static string Usage(string head, string? help = null)
    {
        var text = string.IsNullOrWhiteSpace(help) ? DefaultHelp : help;

        return text
            .Replace("{head}", head)
            .Replace("{theme}", "深色")
            .Replace("{width}", "900");
    }

    /// <summary>
    /// 找匹配的命令头；有包含关系时取最长的那个
    /// </summary>
    private static string? MatchHead(string text, IReadOnlyList<string>? heads)
    {
        string? best = null;

        foreach (var raw in heads ?? [])
        {
            var head = raw?.Trim();

            if (string.IsNullOrEmpty(head) || !text.StartsWith(head, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (text.Length > head.Length && !char.IsWhiteSpace(text[head.Length]))
            {
                continue;
            }

            if (best is null || head.Length > best.Length)
            {
                best = head;
            }
        }

        return best;
    }
}

/// <summary>
/// 消息文本处理
/// </summary>
public static class GitHubCardText
{
    /// <summary>
    /// 把一条消息摊成文本：@ 和图片不算内容，列表递归拼起来
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>纯文本</returns>
    public static string Extract(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(Extract)),
            _ => ""
        };
    }
}
