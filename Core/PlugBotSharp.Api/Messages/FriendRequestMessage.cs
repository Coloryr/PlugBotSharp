namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 别人申请加机器人好友
/// </summary>
public record FriendRequestMessage : FriendEventMessage
{
    public FriendRequestMessage() : base(EventType.FriendRequest)
    {
    }

    /// <summary>
    /// 申请 id，同意 / 拒绝时原样回传
    /// </summary>
    public string RequestId { get; init; } = "";

    /// <summary>
    /// 申请附言
    /// </summary>
    public string VerifyMessage { get; init; } = "";
}
