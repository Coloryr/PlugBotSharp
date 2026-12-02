namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 子频道创建
/// </summary>
public record ChannelCreateMessage : ChannelEventMessage
{
    public ChannelCreateMessage() : base(EventType.ChannelCreate)
    {
    }
}
