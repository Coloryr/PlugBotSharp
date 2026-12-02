namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道成员加入
/// </summary>
public record GuildMemberAddMessage : GuildMemberEventMessage
{
    public GuildMemberAddMessage() : base(EventType.GuildMemberAdd)
    {
    }
}
