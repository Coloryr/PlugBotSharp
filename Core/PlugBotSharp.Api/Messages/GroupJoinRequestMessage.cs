namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 用户申请加群，一般只有管理员机器人能收到
/// </summary>
public record GroupJoinRequestMessage : GroupMemberEventMessage
{
    public GroupJoinRequestMessage() : base(EventType.GroupJoinRequest)
    {
    }

    /// <summary>
    /// 申请详情，审批要用的申请 id 在里面
    /// </summary>
    public JoinRequestInfo? JoinRequest { get; init; }
}
