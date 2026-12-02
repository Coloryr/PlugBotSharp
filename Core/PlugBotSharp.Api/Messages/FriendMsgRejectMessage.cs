namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 用户关闭单聊消息推送
/// </summary>
public record FriendMsgRejectMessage : FriendEventMessage
{
    public FriendMsgRejectMessage() : base(EventType.FriendMsgReject)
    {
    }
}
