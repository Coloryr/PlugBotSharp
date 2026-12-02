namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道详情事件基类：频道创建 / 更新 / 解散都带这一份频道信息
/// </summary>
public abstract record GuildDetailEventMessage : GuildEventMessage
{
    protected GuildDetailEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 频道名
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// 频道头像地址
    /// </summary>
    public string Icon { get; init; } = "";

    /// <summary>
    /// 频道创建者 ID
    /// </summary>
    public string OwnerOpenId { get; init; } = "";

    /// <summary>
    /// 成员数
    /// </summary>
    public int MemberCount { get; init; }

    /// <summary>
    /// 成员上限
    /// </summary>
    public int MaxMembers { get; init; }

    /// <summary>
    /// 频道简介
    /// </summary>
    public string Description { get; init; } = "";

    /// <summary>
    /// 加入时间，ISO8601
    /// </summary>
    public string JoinedAt { get; init; } = "";
}
