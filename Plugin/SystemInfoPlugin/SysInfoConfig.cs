using PlugBotSharp.Api.Configs;

namespace SystemInfoPlugin;

/// <summary>
/// 插件配置，落盘到 Configs/sysinfo/Config.json。
/// 回复内容全部是模板，模板里用 {变量} 取值；「Variables」里加的自定义变量会覆盖同名内置变量
/// </summary>
public sealed class SysInfoConfig
{
    /// <summary>
    /// 默认命令头
    /// </summary>
    public static List<string> DefaultHeads() => ["/sysinfo", "/sys", "/系统信息", "/系统状态"];

    /// <summary>
    /// 默认完整报告模板
    /// </summary>
    public const string DefaultTemplate = """
        {machine} · {os_arch}
        系统：{os}
        开机：{boot_time} · 已运行 {uptime}
        时区：{timezone}
        状态：{health}（CPU {cpu_usage_text} · 内存 {mem_percent_text} · 磁盘 {disk_percent_text}）

        CPU：{cpu_name}
        {cpu_count} 个逻辑核心 · 使用率 {cpu_usage_text}

        内存：{mem_used_text} / {mem_total_text}（{mem_percent_text}）
        交换：{swap_used_text} / {swap_total_text}（{swap_percent_text}）

        磁盘：{disk_used_text} / {disk_total_text}（{disk_percent_text}）
        {disk_list}

        网络：↑ {net_tx_speed_text} · ↓ {net_rx_speed_text}
        地址：{net_ip}

        进程 {process_name}（#{process_id}）· 内存 {process_mem_text} · 线程 {process_threads}
        .NET {dotnet_version} · 进程已运行 {process_uptime_text}
        组件 {bot_components}（启用 {bot_enabled_components}）· 实例 {bot_instances}（启用 {bot_enabled_instances}）
        """;

    /// <summary>
    /// 默认 CPU 模板
    /// </summary>
    public const string DefaultCpuTemplate = """
        CPU：{cpu_name}
        逻辑核心：{cpu_count}
        使用率：{cpu_usage_text}
        负载：{load_text}
        """;

    /// <summary>
    /// 默认内存模板
    /// </summary>
    public const string DefaultMemTemplate = """
        内存：{mem_used_text} / {mem_total_text}（{mem_percent_text}）
        可用：{mem_free_text}
        交换：{swap_used_text} / {swap_total_text}（{swap_percent_text}）
        """;

    /// <summary>
    /// 默认磁盘模板
    /// </summary>
    public const string DefaultDiskTemplate = """
        磁盘：{disk_used_text} / {disk_total_text}（{disk_percent_text}）
        {disk_list}
        """;

    /// <summary>
    /// 默认网络模板
    /// </summary>
    public const string DefaultNetTemplate = """
        上传：{net_tx_speed_text}（累计 {net_tx_total_text}）
        下载：{net_rx_speed_text}（累计 {net_rx_total_text}）
        地址：{net_ip}
        网卡：
        {net_if_list}
        """;

    /// <summary>
    /// 默认系统模板
    /// </summary>
    public const string DefaultOsTemplate = """
        {machine}
        系统：{os}
        版本：{os_version}
        架构：{os_arch}
        用户：{user}
        启动：{boot_time}
        运行：{uptime}
        时区：{timezone}
        .NET：{dotnet}
        当前：{now}
        """;

    /// <summary>
    /// 默认进程 / 宿主模板
    /// </summary>
    public const string DefaultBotTemplate = """
        进程：{process_name}（#{process_id}）
        启动：{process_start}
        运行：{process_uptime_text}
        内存：{process_mem_text}
        线程：{process_threads}
        GC 堆：{gc_heap_text}
        组件：{bot_components}（启用 {bot_enabled_components}）
        实例：{bot_instances}（启用 {bot_enabled_instances}）
        宿主版本：{bot_version}
        插件运行：{plugin_uptime_text}
        """;

    /// <summary>
    /// 命令头，可以配多个，第一条会出现在帮助里
    /// </summary>
    public List<string> Heads { get; set; } = DefaultHeads();

    /// <summary>
    /// 用 markdown 发回复，关掉就是纯文本
    /// </summary>
    public bool UseMarkdown { get; set; }

    /// <summary>
    /// 同一个人两次查询之间的冷却（秒），0 表示不限制
    /// </summary>
    public int CooldownSeconds { get; set; } = 3;

    /// <summary>
    /// 采集结果的缓存时间（秒），0 表示每次都重新采集
    /// </summary>
    public int CacheSeconds { get; set; } = 3;

    /// <summary>
    /// 磁盘列表、网卡列表最多显示几行
    /// </summary>
    public int TopCount { get; set; } = 5;

    /// <summary>
    /// 自定义变量：键就是模板里的变量名，值会覆盖同名内置变量
    /// </summary>
    public Dictionary<string, string> Variables { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// 完整报告模板
    /// </summary>
    public string Template { get; set; } = DefaultTemplate;

    /// <summary>
    /// CPU 模板
    /// </summary>
    public string CpuTemplate { get; set; } = DefaultCpuTemplate;

    /// <summary>
    /// 内存模板
    /// </summary>
    public string MemTemplate { get; set; } = DefaultMemTemplate;

    /// <summary>
    /// 磁盘模板
    /// </summary>
    public string DiskTemplate { get; set; } = DefaultDiskTemplate;

    /// <summary>
    /// 网络模板
    /// </summary>
    public string NetTemplate { get; set; } = DefaultNetTemplate;

    /// <summary>
    /// 系统模板
    /// </summary>
    public string OsTemplate { get; set; } = DefaultOsTemplate;

    /// <summary>
    /// 进程 / 宿主模板
    /// </summary>
    public string BotTemplate { get; set; } = DefaultBotTemplate;

    /// <summary>
    /// 修掉不合理的值，配置文件被手改坏了也能跑
    /// </summary>
    public void Normalize()
    {
        var heads = new List<string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var head in Heads ?? [])
        {
            var value = (head ?? "").Trim();

            if (value.Length > 0 && used.Add(value))
            {
                heads.Add(value);
            }
        }

        Heads = heads.Count > 0 ? heads : DefaultHeads();

        CooldownSeconds = Math.Clamp(CooldownSeconds, 0, 3600);
        CacheSeconds = Math.Clamp(CacheSeconds, 0, 3600);
        TopCount = Math.Clamp(TopCount, 1, 20);

        var variables = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in Variables ?? new Dictionary<string, string>(StringComparer.Ordinal))
        {
            var name = (key ?? "").Trim();

            if (name.Length > 0)
            {
                variables[name] = value ?? "";
            }
        }

        Variables = variables;

        Template = KeepOrFallback(Template, DefaultTemplate);
        CpuTemplate = KeepOrFallback(CpuTemplate, DefaultCpuTemplate);
        MemTemplate = KeepOrFallback(MemTemplate, DefaultMemTemplate);
        DiskTemplate = KeepOrFallback(DiskTemplate, DefaultDiskTemplate);
        NetTemplate = KeepOrFallback(NetTemplate, DefaultNetTemplate);
        OsTemplate = KeepOrFallback(OsTemplate, DefaultOsTemplate);
        BotTemplate = KeepOrFallback(BotTemplate, DefaultBotTemplate);
    }

    /// <summary>
    /// 拼面板配置项，返回的是当场拼的快照
    /// </summary>
    /// <returns>配置项</returns>
    public Dictionary<string, ConfigMap> ToConfigMap()
    {
        return new Dictionary<string, ConfigMap>
        {
            ["Heads"] = new ConfigListMap
            {
                Key = "Heads",
                Value = [.. Heads],
                Default = DefaultHeads(),
                MaxCount = 12,
                Description = "命令头，一行一个；比如 /sysinfo 时可以用 /sysinfo、/sysinfo cpu 查询"
            },
            ["UseMarkdown"] = new ConfigBoolMap
            {
                Key = "UseMarkdown",
                Value = UseMarkdown,
                Default = false,
                Description = "用 markdown 发回复；平台不支持时保持关闭，发纯文本"
            },
            ["CooldownSeconds"] = new ConfigIntMap
            {
                Key = "CooldownSeconds",
                Value = CooldownSeconds,
                Min = 0,
                Max = 3600,
                Default = 3,
                Description = "同一个人两次查询之间的冷却（秒），0 表示不限制"
            },
            ["CacheSeconds"] = new ConfigIntMap
            {
                Key = "CacheSeconds",
                Value = CacheSeconds,
                Min = 0,
                Max = 3600,
                Default = 3,
                Description = "采集结果的缓存时间（秒），0 表示每次都重新采集；CPU / 网速有后台采样，不受这里影响"
            },
            ["TopCount"] = new ConfigIntMap
            {
                Key = "TopCount",
                Value = TopCount,
                Min = 1,
                Max = 20,
                Default = 5,
                Description = "磁盘列表、网卡列表最多显示几行"
            },
            ["Variables"] = new ConfigKvMap
            {
                Key = "Variables",
                Value = new Dictionary<string, string>(Variables),
                Default = new Dictionary<string, string>(),
                Description = "自定义变量：左边是模板里的变量名，右边是值；会覆盖同名内置变量，比如 owner = 管理员"
            },
            ["Template"] = new ConfigStringMap
            {
                Key = "Template",
                Value = Template,
                Default = DefaultTemplate,
                MaxLength = 0,
                Description = "完整报告模板（命令不带主题时用），用 {变量} 取值，用 {{ 和 }} 输出花括号"
            },
            ["CpuTemplate"] = new ConfigStringMap
            {
                Key = "CpuTemplate",
                Value = CpuTemplate,
                Default = DefaultCpuTemplate,
                MaxLength = 0,
                Description = "CPU 模板（cpu 主题）"
            },
            ["MemTemplate"] = new ConfigStringMap
            {
                Key = "MemTemplate",
                Value = MemTemplate,
                Default = DefaultMemTemplate,
                MaxLength = 0,
                Description = "内存模板（mem 主题）"
            },
            ["DiskTemplate"] = new ConfigStringMap
            {
                Key = "DiskTemplate",
                Value = DiskTemplate,
                Default = DefaultDiskTemplate,
                MaxLength = 0,
                Description = "磁盘模板（disk 主题）"
            },
            ["NetTemplate"] = new ConfigStringMap
            {
                Key = "NetTemplate",
                Value = NetTemplate,
                Default = DefaultNetTemplate,
                MaxLength = 0,
                Description = "网络模板（net 主题）"
            },
            ["OsTemplate"] = new ConfigStringMap
            {
                Key = "OsTemplate",
                Value = OsTemplate,
                Default = DefaultOsTemplate,
                MaxLength = 0,
                Description = "系统模板（os 主题）"
            },
            ["BotTemplate"] = new ConfigStringMap
            {
                Key = "BotTemplate",
                Value = BotTemplate,
                Default = DefaultBotTemplate,
                MaxLength = 0,
                Description = "进程 / 宿主模板（bot 主题）"
            }
        };
    }

    /// <summary>
    /// 空模板退回默认值，避免回复一片空白
    /// </summary>
    private static string KeepOrFallback(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}
