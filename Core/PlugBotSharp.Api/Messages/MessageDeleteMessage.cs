namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道消息被撤回
/// </summary>
public record MessageDeleteMessage : GuildEventMessage
{
    public MessageDeleteMessage() : base(EventType.MessageDelete)
    {
    }

    /// <summary>
    /// 消息所在的子频道 ID
    /// </summary>
    public string ChannelOpenId { get; init; } = "";

    /// <summary>
    /// 被撤回的消息 ID
    /// </summary>
    public string MessageId { get; init; } = "";
}
