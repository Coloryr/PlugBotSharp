namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道创建 / 机器人被加入频道
/// </summary>
public record GuildCreateMessage : GuildDetailEventMessage
{
    public GuildCreateMessage() : base(EventType.GuildCreate)
    {
    }
}
