namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 子频道信息变更
/// </summary>
public record ChannelUpdateMessage : ChannelEventMessage
{
    public ChannelUpdateMessage() : base(EventType.ChannelUpdate)
    {
    }
}
