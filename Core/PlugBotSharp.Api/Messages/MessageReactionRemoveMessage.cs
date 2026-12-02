namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道消息被删除表情表态
/// </summary>
public record MessageReactionRemoveMessage : MessageReactionEventMessage
{
    public MessageReactionRemoveMessage() : base(EventType.ReactionRemove)
    {
    }
}
