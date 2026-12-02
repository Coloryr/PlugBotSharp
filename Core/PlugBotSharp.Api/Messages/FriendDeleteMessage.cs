namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 用户删除机器人好友
/// </summary>
public record FriendDeleteMessage : FriendEventMessage
{
    public FriendDeleteMessage() : base(EventType.FriendDelete)
    {
    }
}
