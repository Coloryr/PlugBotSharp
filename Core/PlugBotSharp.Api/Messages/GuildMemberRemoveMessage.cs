namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道成员退出或被移出
/// </summary>
public record GuildMemberRemoveMessage : GuildMemberEventMessage
{
    public GuildMemberRemoveMessage() : base(EventType.GuildMemberRemove)
    {
    }
}
