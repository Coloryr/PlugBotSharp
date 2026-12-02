namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群成员加入
/// </summary>
public record GroupMemberAddMessage : GroupMemberEventMessage
{
    public GroupMemberAddMessage() : base(EventType.GroupMemberAdd)
    {
    }
}
