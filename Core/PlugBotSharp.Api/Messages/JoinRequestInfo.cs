namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 加群申请详情
/// </summary>
public record JoinRequestInfo
{
    /// <summary>
    /// 申请 id，审批接口要原样回传
    /// </summary>
    public string RequestId { get; init; } = "";

    /// <summary>
    /// 申请人昵称
    /// </summary>
    public string UserName { get; init; } = "";

    /// <summary>
    /// 申请时间，代理没给就是 null
    /// </summary>
    public DateTimeOffset? ApplyTime { get; init; }

    /// <summary>
    /// 申请来源，取值由代理定义：主动申请、被邀请等
    /// </summary>
    public string ApplySource { get; init; } = "";

    /// <summary>
    /// 邀请人 OpenID，被邀请时才有
    /// </summary>
    public string InvitedBy { get; init; } = "";

    /// <summary>
    /// 入群验证方式，取值由代理定义
    /// </summary>
    public string VerifyMethod { get; init; } = "";

    /// <summary>
    /// 验证消息 / 申请人填的答案
    /// </summary>
    public string VerifyMessage { get; init; } = "";

    /// <summary>
    /// 申请人是不是机器人账号
    /// </summary>
    public bool IsBot { get; init; }

    /// <summary>
    /// 安全提示语，代理给了才有
    /// </summary>
    public string RiskTips { get; init; } = "";
}
