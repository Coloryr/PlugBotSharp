namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群成员被禁言或解除禁言
/// </summary>
public record GroupBanMessage : GroupMemberEventMessage
{
    public GroupBanMessage() : base(EventType.GroupBan)
    {
    }

    /// <summary>
    /// true 解除禁言，false 禁言
    /// </summary>
    public bool Lifted { get; init; }

    /// <summary>
    /// 禁言时长（秒），解除禁言时是 0
    /// </summary>
    public long Duration { get; init; }
}
