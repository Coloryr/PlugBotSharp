namespace SystemInfoPlugin;

/// <summary>
/// 子命令主题：权限面板按这个顺序显示，权限存在 Config.json 的 access 里
/// </summary>
public static class SysInfoTopics
{
    /// <summary>
    /// 全部子命令主题
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Label)> List =
    [
        ("full", "完整报告"),
        ("cpu", "CPU"),
        ("memory", "内存"),
        ("disk", "磁盘"),
        ("network", "网络"),
        ("os", "系统"),
        ("bot", "进程 / 宿主")
    ];

    /// <summary>
    /// 主题对应的配置键
    /// </summary>
    /// <param name="topic">主题</param>
    /// <returns>full / cpu / memory / disk / network / os / bot</returns>
    public static string KeyOf(SysInfoTopic topic)
    {
        return topic switch
        {
            SysInfoTopic.Cpu => "cpu",
            SysInfoTopic.Memory => "memory",
            SysInfoTopic.Disk => "disk",
            SysInfoTopic.Network => "network",
            SysInfoTopic.Os => "os",
            SysInfoTopic.Bot => "bot",
            _ => "full"
        };
    }

    /// <summary>
    /// 配置键对应的展示名
    /// </summary>
    public static string LabelOf(string key)
    {
        foreach (var (itemKey, label) in List)
        {
            if (itemKey == key)
            {
                return label;
            }
        }

        return key;
    }

    /// <summary>
    /// 是不是合法的主题键
    /// </summary>
    public static bool IsTopic(string key)
    {
        foreach (var (itemKey, _) in List)
        {
            if (itemKey == key)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// 一个子命令的访问权限：all 所有人 / admin 管理员 / users 指定用户 / off 关闭
/// </summary>
public static class SysInfoPermissions
{
    /// <summary>
    /// 所有人
    /// </summary>
    public const string All = "all";

    /// <summary>
    /// 管理员，名单在配置的 Admins 里
    /// </summary>
    public const string Admin = "admin";

    /// <summary>
    /// 指定用户，名单在 Access.Users 里
    /// </summary>
    public const string Users = "users";

    /// <summary>
    /// 关闭这个子命令
    /// </summary>
    public const string Off = "off";

    /// <summary>
    /// 是不是合法的权限值
    /// </summary>
    public static bool IsValid(string? value)
    {
        return value is All or Admin or Users or Off;
    }
}

/// <summary>
/// 一个子命令的权限配置
/// </summary>
public sealed class SysInfoAccess
{
    /// <summary>
    /// 权限：all / admin / users / off
    /// </summary>
    public string Permission { get; set; } = SysInfoPermissions.All;

    /// <summary>
    /// 指定用户模式下的发送者 id
    /// </summary>
    public List<string> Users { get; set; } = [];
}
