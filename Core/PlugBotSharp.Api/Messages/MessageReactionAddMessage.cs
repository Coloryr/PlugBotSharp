namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道消息被添加表情表态
/// </summary>
public record MessageReactionAddMessage : MessageReactionEventMessage
{
    public MessageReactionAddMessage() : base(EventType.ReactionAdd)
    {
    }
}
