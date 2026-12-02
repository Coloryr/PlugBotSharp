namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群事件基类：带群和操作者。操作者是触发事件的人，成员自己触发的事件（进群、申请加群）为空
/// </summary>
public abstract record GroupEventMessage : EventMessage
{
    protected GroupEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 群 OpenID
    /// </summary>
    public string GroupOpenId { get; init; } = "";

    /// <summary>
    /// 操作者 OpenID：拉机器人进群的人、开关消息推送的管理员
    /// </summary>
    public string OperatorOpenId { get; init; } = "";

    /// <summary>
    /// 跨应用关联群 OpenID，代理给了才有
    /// </summary>
    public string UnionGroupOpenId { get; init; } = "";
}
