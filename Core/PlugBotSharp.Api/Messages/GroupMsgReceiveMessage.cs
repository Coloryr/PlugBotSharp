namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群里开启机器人消息推送
/// </summary>
public record GroupMsgReceiveMessage : GroupEventMessage
{
    public GroupMsgReceiveMessage() : base(EventType.GroupMsgReceive)
    {
    }
}
