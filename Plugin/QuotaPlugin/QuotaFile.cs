using System.Text.Json;

namespace QuotaPlugin;

/// <summary>
/// 一次额度的快照
/// </summary>
/// <param name="Date">统计日期 yyyy-MM-dd</param>
/// <param name="Used">今天这个群已经发出去的主动消息条数</param>
/// <param name="Limit">每天上限</param>
/// <param name="Left">还剩多少条</param>
public sealed record QuotaSnapshot(string Date, int Used, int Limit, int Left);

/// <summary>
/// 读 QQ 代理的额度文件：Instances/{uuid}/quota.json。
/// 文件里存的是「某一天各群已发条数」，日期不是今天就当 0
/// </summary>
public static class QuotaFile
{
    /// <summary>
    /// 额度文件结构，和 QQ 代理的 QuotaFileObj 对应
    /// </summary>
    internal sealed class QuotaFileObj
    {
        public string Date { get; set; } = "";

        public Dictionary<string, int> Groups { get; set; } = [];
    }

    /// <summary>
    /// 读文件用的选项，属性名不区分大小写，容忍注释和尾逗号
    /// </summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    /// <summary>
    /// 读某个群今天的额度
    /// </summary>
    /// <param name="instanceFolder">实例目录 Instances/{uuid}</param>
    /// <param name="group">群 openid</param>
    /// <param name="limit">每天上限</param>
    /// <returns>快照，读不到或数据过期都按 0 条已用</returns>
    public static QuotaSnapshot Read(string instanceFolder, string group, int limit)
    {
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        var used = 0;

        try
        {
            var file = Path.Combine(instanceFolder, "quota.json");

            if (File.Exists(file))
            {
                // 代理可能正在写，用 ReadWrite 共享打开，免得撞上写锁
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var data = JsonSerializer.Deserialize<QuotaFileObj>(stream, Options);

                if (data is not null && data.Date == today)
                {
                    used = FindCount(data.Groups, group);
                }
            }
        }
        catch
        {
            // 文件坏了或者读不了，当今天还没发过
            used = 0;
        }

        if (used < 0)
        {
            used = 0;
        }

        return new QuotaSnapshot(today, used, limit, Math.Max(0, limit - used));
    }

    /// <summary>
    /// 找群对应的条数，先精确匹配，再忽略大小写
    /// </summary>
    private static int FindCount(Dictionary<string, int> groups, string group)
    {
        if (string.IsNullOrEmpty(group))
        {
            return 0;
        }

        if (groups.TryGetValue(group, out var count))
        {
            return count;
        }

        foreach (var (key, value) in groups)
        {
            if (string.Equals(key, group, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return 0;
    }
}
