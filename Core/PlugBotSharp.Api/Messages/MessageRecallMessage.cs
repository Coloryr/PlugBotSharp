namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 消息被撤回
/// </summary>
public record MessageRecallMessage : EventMessage
{
    public MessageRecallMessage() : base(EventType.MessageRecall)
    {
    }

    /// <summary>
    /// 群 OpenID，私聊撤回为空
    /// </summary>
    public string GroupOpenId { get; init; } = "";

    /// <summary>
    /// 操作者 OpenID：撤回别人的消息时才填，自己撤回自己的一般为空
    /// </summary>
    public string OperatorOpenId { get; init; } = "";

    /// <summary>
    /// 被撤回消息的发送者 OpenID
    /// </summary>
    public string MemberOpenId { get; init; } = "";

    /// <summary>
    /// 被撤回消息的 id
    /// </summary>
    public string MessageId { get; init; } = "";
}
