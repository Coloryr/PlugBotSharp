namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 好友 / 单聊事件基类
/// </summary>
public abstract record FriendEventMessage : EventMessage
{
    protected FriendEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 用户 OpenID
    /// </summary>
    public string UserOpenId { get; init; } = "";
}
