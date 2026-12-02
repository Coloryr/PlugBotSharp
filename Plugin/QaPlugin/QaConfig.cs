using PlugBotSharp.Api.Configs;

namespace QaPlugin;

/// <summary>
/// 指令匹配方式
/// </summary>
public enum QaMatchMode
{
    /// <summary>
    /// 完全一致
    /// </summary>
    Exact,
    /// <summary>
    /// 以指令开头，后面可以带参数
    /// </summary>
    Prefix,
    /// <summary>
    /// 消息里包含指令就算
    /// </summary>
    Contains
}

/// <summary>
/// 问答组件的配置，落盘到 Configs/qa/Config.json。
/// 问答内容和按钮矩阵不放这里，由两个面板视图各自管理各自的 json
/// </summary>
public sealed class QaConfig
{
    /// <summary>
    /// 全局指令头，填了之后命令都自动带上它
    /// </summary>
    public string Head { get; set; } = "";

    /// <summary>
    /// 匹配方式：exact / prefix / contains
    /// </summary>
    public string Match { get; set; } = "exact";

    /// <summary>
    /// 匹配时是否忽略大小写
    /// </summary>
    public bool IgnoreCase { get; set; } = true;

    /// <summary>
    /// 同一个人触发回复的冷却（秒），0 表示不限制
    /// </summary>
    public int CooldownSeconds { get; set; }

    /// <summary>
    /// 按钮矩阵是否带按键（关掉就只回内容，方便在别的平台或者调试时用）
    /// </summary>
    public bool MenuKeyboard { get; set; } = true;

    /// <summary>
    /// 匹配方式
    /// </summary>
    public QaMatchMode MatchMode =>
        Enum.TryParse<QaMatchMode>(Match, true, out var parsed) ? parsed : QaMatchMode.Exact;

    /// <summary>
    /// 比较方式
    /// </summary>
    public StringComparison Comparison => IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    /// 修掉不合理的值
    /// </summary>
    public void Normalize()
    {
        Head = Head?.Trim() ?? "";
        Match = MatchMode.ToString().ToLowerInvariant();
        CooldownSeconds = Math.Clamp(CooldownSeconds, 0, 3600);
    }

    /// <summary>
    /// 拼面板配置项，只有这 5 项
    /// </summary>
    /// <returns>配置项</returns>
    public Dictionary<string, ConfigMap> ToConfigMap()
    {
        return new Dictionary<string, ConfigMap>
        {
            ["Head"] = new ConfigStringMap
            {
                Key = "Head",
                Value = Head,
                Default = "",
                MaxLength = 8,
                Description = "全局指令头，填了之后命令都自动带上，比如填 / 则「帮助」实际匹配「/帮助」"
            },
            ["Match"] = new ConfigEnumMap
            {
                Key = "Match",
                Value = MatchMode.ToString().ToLowerInvariant(),
                Default = "exact",
                Options = ["exact", "prefix", "contains"],
                Description = "匹配方式：exact 完全一致，prefix 以命令开头（可带参数），contains 消息里包含命令"
            },
            ["IgnoreCase"] = new ConfigBoolMap
            {
                Key = "IgnoreCase",
                Value = IgnoreCase,
                Default = true,
                Description = "匹配时忽略大小写"
            },
            ["CooldownSeconds"] = new ConfigIntMap
            {
                Key = "CooldownSeconds",
                Value = CooldownSeconds,
                Min = 0,
                Max = 3600,
                Default = 0,
                Description = "同一个人触发回复的冷却（秒），0 表示不限制"
            },
            ["MenuKeyboard"] = new ConfigBoolMap
            {
                Key = "MenuKeyboard",
                Value = MenuKeyboard,
                Default = true,
                Description = "按钮矩阵是否带按键；关掉就只回矩阵里配置的文本 / 图片"
            }
        };
    }
}
