namespace McmodPlugin;

/// <summary>
/// 把搜索结果拼成回复文本
/// </summary>
public static class McmodFormatter
{
    /// <summary>
    /// 拼一页搜索结果
    /// </summary>
    /// <param name="page">搜索结果</param>
    /// <param name="keyword">关键词</param>
    /// <param name="maxResults">最多显示几条</param>
    /// <param name="head">命令头，用在下一页提示里</param>
    /// <param name="markdown">是否输出 markdown</param>
    /// <param name="showAuthor">是否显示作者</param>
    /// <returns>回复文本</returns>
    public static string Build(McmodSearchPage page, string keyword, int maxResults, string head,
        bool markdown, bool showAuthor)
    {
        maxResults = Math.Clamp(maxResults, 1, 20);

        var entries = page.Entries.Take(maxResults).ToList();
        var pageNumber = page.Page + 1;
        var lines = new List<string>();

        if (entries.Count == 0)
        {
            lines.Add(markdown
                ? $"**MC百科「{Escape(keyword)}」** · 没有找到相关模组"
                : $"MC百科「{keyword}」：没有找到相关模组");

            if (pageNumber > 1)
            {
                lines.Add($"这是第 {pageNumber} 页，可能已经翻到底了");
            }

            lines.Add("换个关键词，或者检查设置里的游戏版本 / 加载器筛选。");

            return string.Join("\n", lines);
        }

        var title = $"MC百科「{keyword}」";

        lines.Add(markdown
            ? $"**{Escape(title)}** · 共 {page.Total} 条 · 第 {pageNumber} 页"
            : $"{title}：共 {page.Total} 条 · 第 {pageNumber} 页");
        lines.Add("");

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var tag = entry.IsModPack ? "[整合包] " : "";
            var author = showAuthor && entry.Author.Length > 0
                ? $"（{Shorten(entry.Author, 32)}）"
                : "";

            if (markdown)
            {
                lines.Add($"{i + 1}. [{Escape(tag + entry.Name)}]({entry.Url}){Escape(author)}");
            }
            else
            {
                lines.Add($"{i + 1}. {tag}{entry.Name}{author}");
                lines.Add("   " + entry.Url);
            }
        }

        if (page.Entries.Count > entries.Count)
        {
            lines.Add($"… 本页还有 {page.Entries.Count - entries.Count} 条，可以翻页或者把 MaxResults 调大");
        }

        var hasMore = page.RawCount >= McmodClient.PageSize
            || page.Page * McmodClient.PageSize + page.RawCount < page.Total;

        if (hasMore)
        {
            lines.Add($"下一页：{head} {keyword} {pageNumber + 1}");
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// 用法帮助
    /// </summary>
    /// <param name="config">插件配置</param>
    /// <returns>帮助文本</returns>
    public static string Help(McmodConfig config)
    {
        var head = config.Heads.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim() ?? "/mcmod";
        var version = string.IsNullOrWhiteSpace(config.GameVersion) ? "任意" : config.GameVersion;
        var packs = config.IncludeModPacks ? "含整合包" : "不含整合包";

        return $"""
            用法：{head} <关键词> [页码]
            例：{head} jei
            例：{head} 机械动力 2
            当前筛选：版本 {version} · 加载器 {config.LoaderText} · {packs}
            结果来自 MC百科（mcmod.cn），每条会给出条目链接
            """;
    }

    /// <summary>
    /// markdown 里的特殊字符转义
    /// </summary>
    private static string Escape(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("[", "\\[")
            .Replace("]", "\\]")
            .Replace("*", "\\*")
            .Replace("_", "\\_");
    }

    /// <summary>
    /// 太长的作者截断
    /// </summary>
    private static string Shorten(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength] + "…";
    }
}
