namespace PlugBotSharp.QQLib;

/// <summary>
/// 群禁言操作类型
/// </summary>
public enum RestrictType
{
    /// <summary>
    /// 增加禁言
    /// </summary>
    Add,
    /// <summary>
    /// 更新禁言到期时间
    /// </summary>
    Update,
    /// <summary>
    /// 解除禁言
    /// </summary>
    Del,
}
