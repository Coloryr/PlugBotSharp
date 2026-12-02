namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群成员退出或被移出
/// </summary>
public record GroupMemberRemoveMessage : GroupMemberEventMessage
{
    public GroupMemberRemoveMessage() : base(EventType.GroupMemberRemove)
    {
    }

    /// <summary>
    /// 退出成员的用户 OpenID，代理给了才有
    /// </summary>
    public string UserOpenId { get; init; } = "";
}
