using PlugBotSharp.Api.Messages;

namespace McmodPlugin;

/// <summary>
/// 解析出来的命令类型
/// </summary>
public enum McmodCommandKind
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
    /// 搜索
    /// </summary>
    Search,
    /// <summary>
    /// 参数不对
    /// </summary>
    Invalid
}

/// <summary>
/// 解析出来的命令
/// </summary>
/// <param name="Kind">命令类型</param>
/// <param name="Keyword">搜索关键词</param>
/// <param name="Page">页码，从 1 开始</param>
/// <param name="Message">参数不对时要回的内容</param>
public readonly record struct McmodCommand(McmodCommandKind Kind, string Keyword = "", int Page = 1, string Message = "")
{
    /// <summary>
    /// 是不是本插件的命令
    /// </summary>
    public bool IsCommand => Kind != McmodCommandKind.None;
}

/// <summary>
/// 把一条消息解析成「搜索关键词 + 页码」
/// </summary>
public static class McmodCommandParser
{
    /// <summary>
    /// 页码上限，接口一页 20 条，太深的页一般也翻不到
    /// </summary>
    public const int MaxPage = 100;

    /// <summary>
    /// 关键词最大长度
    /// </summary>
    public const int MaxKeywordLength = 60;

    /// <summary>
    /// 解析命令
    /// </summary>
    /// <param name="text">消息文本</param>
    /// <param name="heads">命令头</param>
    /// <returns>解析结果</returns>
    public static McmodCommand Parse(string? text, IReadOnlyList<string>? heads)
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
            return new McmodCommand(McmodCommandKind.Help);
        }

        var tokens = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (tokens.Length == 1 && IsHelp(tokens[0]))
        {
            return new McmodCommand(McmodCommandKind.Help);
        }

        var page = 1;
        var keywordCount = tokens.Length;

        // 最后一个单独的数字当页码，比如 /mcmod jei 2
        if (tokens.Length >= 2 && int.TryParse(tokens[^1], out var parsed))
        {
            if (parsed < 1 || parsed > MaxPage)
            {
                return new McmodCommand(McmodCommandKind.Invalid,
                    Message: $"页码要在 1 - {MaxPage} 之间\n{Usage(head)}");
            }

            page = parsed;
            keywordCount--;
        }

        var keyword = string.Join(" ", tokens.Take(keywordCount)).Trim();

        if (keyword.Length == 0)
        {
            return new McmodCommand(McmodCommandKind.Invalid, Message: Usage(head));
        }

        if (keyword.Length > MaxKeywordLength)
        {
            return new McmodCommand(McmodCommandKind.Invalid,
                Message: $"关键词太长了，最多 {MaxKeywordLength} 个字");
        }

        return new McmodCommand(McmodCommandKind.Search, keyword, page);
    }

    /// <summary>
    /// 用法说明
    /// </summary>
    /// <param name="head">命令头</param>
    /// <returns>说明文本</returns>
    public static string Usage(string head)
    {
        return $"""
            用法：{head} <关键词> [页码]
            例：{head} jei
            例：{head} 机械动力 2
            最后一个单独的数字会当成页码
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
public static class McmodText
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
