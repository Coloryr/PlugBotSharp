namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 子频道删除
/// </summary>
public record ChannelDeleteMessage : ChannelEventMessage
{
    public ChannelDeleteMessage() : base(EventType.ChannelDelete)
    {
    }
}
