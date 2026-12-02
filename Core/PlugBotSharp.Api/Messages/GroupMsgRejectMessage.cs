namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群里关闭机器人消息推送
/// </summary>
public record GroupMsgRejectMessage : GroupEventMessage
{
    public GroupMsgRejectMessage() : base(EventType.GroupMsgReject)
    {
    }
}
