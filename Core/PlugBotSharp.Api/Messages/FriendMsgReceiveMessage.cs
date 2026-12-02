namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 用户开启单聊消息推送
/// </summary>
public record FriendMsgReceiveMessage : FriendEventMessage
{
    public FriendMsgReceiveMessage() : base(EventType.FriendMsgReceive)
    {
    }
}
