namespace PlugBotSharp.QQLib;

/// <summary>
/// 一条禁言操作
/// </summary>
public record RestrictGoing
{
    /// <summary>
    /// 操作类型
    /// </summary>
    public RestrictType Type { get; set; }
    /// <summary>
    /// 成员 openid
    /// </summary>
    public string Openid { get; set; }
    /// <summary>
    /// 操作时间，会自动加当前时间
    /// </summary>
    public TimeSpan Time { get; set; }
}
