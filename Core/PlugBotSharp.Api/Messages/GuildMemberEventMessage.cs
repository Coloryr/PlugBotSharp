namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 频道成员事件基类
/// </summary>
public abstract record GuildMemberEventMessage : GuildEventMessage
{
    protected GuildMemberEventMessage(EventType type) : base(type)
    {
    }

    /// <summary>
    /// 成员 ID
    /// </summary>
    public string MemberOpenId { get; init; } = "";

    /// <summary>
    /// 成员在频道里的昵称
    /// </summary>
    public string Nick { get; init; } = "";

    /// <summary>
    /// 成员的身份组 ID
    /// </summary>
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>
    /// 加入频道的时间，ISO8601
    /// </summary>
    public string JoinedAt { get; init; } = "";
}
