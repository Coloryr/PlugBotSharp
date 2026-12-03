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
public readonly record struct GitHubCardCommand(GitHubCardCommandKind Kind, GitHubRepoRef? Repo = null,
    string Message = "", string? Theme = null)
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
    public static GitHubCardCommand Parse(string? text, IReadOnlyList<string>? heads)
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

        if (tokens.Length == 1 && IsHelp(tokens[0]))
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Help);
        }

        string? theme = null;
        var parts = new List<string>();

        foreach (var token in tokens)
        {
            var value = token.ToLowerInvariant();

            if (value is "dark" or "light")
            {
                if (theme is not null)
                {
                    return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                        Message: "主题只能写一个 dark 或 light\n" + Usage(head));
                }

                theme = value;

                continue;
            }

            parts.Add(token);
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

        if (parts.Count == 0)
        {
            if (readme)
            {
                return new GitHubCardCommand(GitHubCardCommandKind.Readme, Theme: theme);
            }

            return new GitHubCardCommand(GitHubCardCommandKind.Invalid, Message: "缺少仓库\n" + Usage(head));
        }

        if (parts.Count > 1)
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid, Message: "参数太多\n" + Usage(head));
        }

        if (!GitHubRepoRef.TryParse(parts[0], out var repo))
        {
            return new GitHubCardCommand(GitHubCardCommandKind.Invalid,
                Message: "仓库地址不合法，要 owner/repo 或 GitHub 链接\n" + Usage(head));
        }

        return new GitHubCardCommand(readme ? GitHubCardCommandKind.Readme : GitHubCardCommandKind.Render, repo,
            Theme: theme);
    }

    /// <summary>
    /// 用法说明
    /// </summary>
    /// <param name="head">命令头</param>
    /// <returns>说明文本</returns>
    public static string Usage(string head)
    {
        return $"""
            用法：
              {head} [dark|light] <owner/repo>            渲染仓库卡片
              {head} [dark|light] readme [owner/repo]     渲染 README（不带仓库时用最近查询的仓库）
              {head} help                                 查看用法
            例：{head} torvalds/linux
            例：{head} light torvalds/linux
            例：{head} readme dark https://github.com/ppy/osu
            不写 dark / light 时用设置里的默认主题
            """;
    }

    /// <summary>
    /// 是不是帮助关键词
    /// </summary>
    private static bool IsHelp(string token)
    {
        return token.ToLowerInvariant() is "help" or "?" or "？" or "帮助" or "用法";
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
