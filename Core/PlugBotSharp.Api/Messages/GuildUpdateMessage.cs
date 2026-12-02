namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道信息变更
/// </summary>
public record GuildUpdateMessage : GuildDetailEventMessage
{
    public GuildUpdateMessage() : base(EventType.GuildUpdate)
    {
    }
}
