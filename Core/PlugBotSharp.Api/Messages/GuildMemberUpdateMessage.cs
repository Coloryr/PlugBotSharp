namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道成员信息变更
/// </summary>
public record GuildMemberUpdateMessage : GuildMemberEventMessage
{
    public GuildMemberUpdateMessage() : base(EventType.GuildMemberUpdate)
    {
    }
}
