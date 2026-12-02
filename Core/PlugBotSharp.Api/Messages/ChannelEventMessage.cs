namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 子频道事件基类：带子频道本身的信息
/// </summary>
public abstract record ChannelEventMessage : GuildEventMessage
{
    protected ChannelEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 子频道 ID
    /// </summary>
    public string ChannelOpenId { get; init; } = "";

    /// <summary>
    /// 子频道名
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// 子频道类型，取值由代理定义
    /// </summary>
    public int ChannelType { get; init; }

    /// <summary>
    /// 子频道子类型，取值由代理定义
    /// </summary>
    public int SubType { get; init; }

    /// <summary>
    /// 创建者 ID
    /// </summary>
    public string OwnerOpenId { get; init; } = "";
}
