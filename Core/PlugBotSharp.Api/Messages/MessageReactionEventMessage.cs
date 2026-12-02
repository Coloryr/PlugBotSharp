namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道消息表情表态事件基类
/// </summary>
public abstract record MessageReactionEventMessage : GuildEventMessage
{
    protected MessageReactionEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 消息所在的子频道 ID
    /// </summary>
    public string ChannelOpenId { get; init; } = "";

    /// <summary>
    /// 消息 ID
    /// </summary>
    public string MessageId { get; init; } = "";

    /// <summary>
    /// 操作的用户 ID
    /// </summary>
    public string UserOpenId { get; init; } = "";

    /// <summary>
    /// 表情 ID
    /// </summary>
    public string EmojiId { get; init; } = "";

    /// <summary>
    /// 表情名
    /// </summary>
    public string EmojiName { get; init; } = "";
}
