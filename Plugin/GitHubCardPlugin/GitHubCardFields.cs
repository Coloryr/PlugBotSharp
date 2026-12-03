namespace GitHubCardPlugin;

/// <summary>
/// 卡片上可以单独开关的字段
/// </summary>
public static class GitHubCardFields
{
    /// <summary>
    /// 仓库卡片字段
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Repo =
    [
        ("description", "描述"),
        ("stars", "Star 数"),
        ("forks", "Fork 数"),
        ("issues", "Issue 数"),
        ("watchers", "Watcher 数"),
        ("language", "语言"),
        ("license", "协议"),
        ("branch", "默认分支"),
        ("size", "大小"),
        ("updated", "更新时间"),
        ("link", "底部链接")
    ];

    /// <summary>
    /// 用户卡片字段
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Label)> User =
    [
        ("bio", "简介"),
        ("followers", "Followers"),
        ("following", "Following"),
        ("repos", "公开仓库数"),
        ("gists", "Gist 数"),
        ("company", "公司"),
        ("location", "位置"),
        ("blog", "主页"),
        ("twitter", "Twitter"),
        ("joined", "加入时间"),
        ("hireable", "Hireable 标记"),
        ("link", "底部链接")
    ];

    /// <summary>
    /// 仓库卡片默认显示全部字段
    /// </summary>
    public static List<string> DefaultRepo()
    {
        return Repo.Select(item => item.Key).ToList();
    }

    /// <summary>
    /// 用户卡片默认显示全部字段
    /// </summary>
    public static List<string> DefaultUser()
    {
        return User.Select(item => item.Key).ToList();
    }

    /// <summary>
    /// 去掉空值、未知字段和重复项；null 用默认值，空列表保持为空
    /// </summary>
    public static List<string> Clean(IEnumerable<string>? source, IReadOnlyList<(string Key, string Label)> known,
        bool nullMeansAll)
    {
        if (source is null)
        {
            return nullMeansAll ? known.Select(item => item.Key).ToList() : [];
        }

        var valid = new HashSet<string>(known.Select(item => item.Key), StringComparer.Ordinal);
        var result = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in source)
        {
            var key = (item ?? "").Trim();

            if (key.Length > 0 && valid.Contains(key) && used.Add(key))
            {
                result.Add(key);
            }
        }

        return result;
    }
}
