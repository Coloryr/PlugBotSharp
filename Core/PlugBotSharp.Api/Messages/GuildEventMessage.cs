namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道事件基类：带频道和操作者
/// </summary>
public abstract record GuildEventMessage : EventMessage
{
    protected GuildEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 频道 ID
    /// </summary>
    public string GuildOpenId { get; init; } = "";

    /// <summary>
    /// 操作者 ID，平台给了才有
    /// </summary>
    public string OperatorOpenId { get; init; } = "";
}
