namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道解散 / 机器人被移出频道
/// </summary>
public record GuildDeleteMessage : GuildDetailEventMessage
{
    public GuildDeleteMessage() : base(EventType.GuildDelete)
    {
    }
}
