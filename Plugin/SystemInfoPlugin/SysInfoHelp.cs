namespace SystemInfoPlugin;

/// <summary>
/// 帮助文本：命令用法 + 全部模板变量 + 自定义变量
/// </summary>
public static class SysInfoHelp
{
    /// <summary>
    /// 变量按类别分组，帮助里按这个顺序显示
    /// </summary>
    public static readonly IReadOnlyList<(string Title, string[] Names)> Groups =
    [
        ("系统", [
            "os", "os_version", "os_arch", "machine", "user", "now", "date", "time", "timezone",
            "boot_time", "uptime", "uptime_days", "uptime_hours", "uptime_minutes",
            "dotnet", "dotnet_version", "culture"
        ]),
        ("CPU", [
            "cpu_name", "cpu_count", "cpu_usage", "cpu_usage_text", "load1", "load5", "load15", "load_text"
        ]),
        ("内存", [
            "mem_total", "mem_used", "mem_free", "mem_percent",
            "mem_total_text", "mem_used_text", "mem_free_text", "mem_percent_text",
            "swap_total", "swap_used", "swap_percent",
            "swap_total_text", "swap_used_text", "swap_percent_text"
        ]),
        ("磁盘", [
            "disk_count", "disk_total", "disk_used", "disk_free", "disk_percent",
            "disk_total_text", "disk_used_text", "disk_free_text", "disk_percent_text", "disk_list"
        ]),
        ("网络", [
            "net_tx_total", "net_rx_total", "net_tx_total_text", "net_rx_total_text",
            "net_tx_speed", "net_rx_speed", "net_tx_speed_text", "net_rx_speed_text",
            "net_ip", "net_if_list"
        ]),
        ("进程与宿主", [
            "process_name", "process_id", "process_mem", "process_mem_text", "process_threads",
            "process_start", "process_uptime", "process_uptime_text", "plugin_uptime_text",
            "gc_heap", "gc_heap_text", "gc_gen0", "gc_gen1", "gc_gen2",
            "bot_version", "bot_components", "bot_enabled_components", "bot_instances", "bot_enabled_instances"
        ]),
        ("状态", [
            "health", "health_level", "health_percent", "health_text"
        ])
    ];

    /// <summary>
    /// 全部内置变量名
    /// </summary>
    public static IEnumerable<string> AllNames => Groups.SelectMany(group => group.Names);

    /// <summary>
    /// 拼帮助文本
    /// </summary>
    /// <param name="heads">命令头</param>
    /// <param name="variables">自定义变量</param>
    /// <param name="sender">发送者 id，用来在帮助里显示自己的 id</param>
    /// <returns>帮助文本</returns>
    public static string Build(IReadOnlyList<string>? heads, IReadOnlyDictionary<string, string>? variables,
        string? sender = null)
    {
        var head = heads?.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim()
            ?? "/sysinfo";

        var lines = new List<string>
        {
            $"命令：{string.Join("、", (heads ?? []).Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()))}",
            "主题：all 全部 / cpu 处理器 / mem 内存 / disk 磁盘 / net 网络 / os 系统 / bot 进程 / help 帮助",
            "",
            "模板在「回复模板」标签里改，权限在「子命令权限」标签里改；用 {变量} 取值，{变量:0.0} 可以格式化数字。",
            "系统："
        };

        // 第一组直接跟在引导行后面，其余每组一行，避免帮助太长
        for (var i = 0; i < Groups.Count; i++)
        {
            var (title, names) = Groups[i];
            var text = string.Join(", ", names);

            if (i == 0)
            {
                lines[^1] += text;
            }
            else
            {
                lines.Add(title + "：" + text);
            }
        }

        lines.Add("");

        var custom = (variables ?? new Dictionary<string, string>())
            .Where(item => !string.IsNullOrWhiteSpace(item.Key))
            .Select(item => item.Key.Trim())
            .ToList();

        lines.Add(custom.Count == 0
            ? "自定义变量：暂无；在设置的「Variables」里加，左边是变量名，右边是值"
            : "自定义变量：" + string.Join(", ", custom));

        if (!string.IsNullOrWhiteSpace(sender))
        {
            lines.Add($"你的 id：{sender.Trim()}（配置「子命令权限」的管理员 / 指定用户时用）");
        }

        lines.Add($"例：{head} cpu；{head} help");

        return string.Join("\n", lines);
    }
}
