namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 和具体群成员有关的群事件：成员进出群、申请加群
/// </summary>
public abstract record GroupMemberEventMessage : GroupEventMessage
{
    protected GroupMemberEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 成员 OpenID：进群 / 退群的成员、申请人
    /// </summary>
    public string MemberOpenId { get; init; } = "";
}
