using PlugBotSharp.Api.Configs;

namespace QuotaPlugin;

/// <summary>
/// 额度插件的配置，落盘到 Configs/quota/Config.json
/// </summary>
public sealed class QuotaConfig
{
    /// <summary>
    /// 查额度用的命令
    /// </summary>
    public string Command { get; set; } = "/额度";

    /// <summary>
    /// 每个群每天最多多少条主动消息，QQ 现在是 1000
    /// </summary>
    public int Limit { get; set; } = 1000;

    /// <summary>
    /// 回复模板，\n 换行，可用变量：{used} {left} {limit} {date} {group}
    /// </summary>
    public string Template { get; set; } = "本群今日主动消息\\n已用：{used}/{limit}\\n剩余：{left}";

    /// <summary>
    /// 修掉不合理的值
    /// </summary>
    public void Normalize()
    {
        Command = string.IsNullOrWhiteSpace(Command) ? "/额度" : Command.Trim();
        Limit = Math.Clamp(Limit, 1, 1_000_000);
        Template = string.IsNullOrWhiteSpace(Template)
            ? "本群今日主动消息\\n已用：{used}/{limit}\\n剩余：{left}"
            : Template;
    }

    /// <summary>
    /// 拼面板配置项
    /// </summary>
    /// <returns>配置项</returns>
    public Dictionary<string, ConfigMap> ToConfigMap()
    {
        return new Dictionary<string, ConfigMap>
        {
            ["Command"] = new ConfigStringMap
            {
                Key = "Command",
                Value = Command,
                Default = "/额度",
                MaxLength = 32,
                Description = "查额度用的命令，群里发这个才会回复"
            },
            ["Limit"] = new ConfigIntMap
            {
                Key = "Limit",
                Value = Limit,
                Min = 1,
                Max = 1000000,
                Default = 1000,
                Description = "每个群每天主动消息上限，QQ 目前是 1000"
            },
            ["Template"] = new ConfigStringMap
            {
                Key = "Template",
                Value = Template,
                Default = "本群今日主动消息\\n已用：{used}/{limit}\\n剩余：{left}",
                Description = "回复模板，\\n 换行，可用变量 {used} {left} {limit} {date} {group}"
            }
        };
    }
}
