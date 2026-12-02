using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlugBotSharp.QQLib;

/// <summary>
/// 事件里的发送者
/// </summary>
public record QQAuthorObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
    [JsonPropertyName("member_openid")]
    public string? MemberOpenId { get; set; }
    [JsonPropertyName("user_openid")]
    public string? UserOpenId { get; set; }
    [JsonPropertyName("member_role")]
    public string? MemberRole { get; set; }
}

/// <summary>
/// 事件里的附件
/// </summary>
public record QQAttachmentObj
{
    [JsonPropertyName("content_type")]
    public string? ContentType { get; set; }
    [JsonPropertyName("filename")]
    public string? Filename { get; set; }
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    [JsonPropertyName("size")]
    public long Size { get; set; }
    [JsonPropertyName("width")]
    public int Width { get; set; }
    [JsonPropertyName("height")]
    public int Height { get; set; }
}

/// <summary>
/// 事件里的 @ 信息
/// </summary>
public record QQMentionObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("member_openid")]
    public string? MemberOpenId { get; set; }
    [JsonPropertyName("scope")]
    public string? Scope { get; set; }
    [JsonPropertyName("is_you")]
    public bool IsYou { get; set; }
}

/// <summary>
/// 群消息事件
/// </summary>
public record QQGroupMessageObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }
    [JsonPropertyName("group_openid")]
    public string? GroupOpenId { get; set; }
    [JsonPropertyName("group_id")]
    public string? GroupId { get; set; }
    [JsonPropertyName("author")]
    public QQAuthorObj? Author { get; set; }
    [JsonPropertyName("attachments")]
    public List<QQAttachmentObj>? Attachments { get; set; }
    [JsonPropertyName("mentions")]
    public List<QQMentionObj>? Mentions { get; set; }
}

/// <summary>
/// 单聊消息事件
/// </summary>
public record QQC2CMessageObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }
    [JsonPropertyName("author")]
    public QQAuthorObj? Author { get; set; }
    [JsonPropertyName("attachments")]
    public List<QQAttachmentObj>? Attachments { get; set; }
}

/// <summary>
/// 群事件（机器人进群 / 退群、消息推送开关、成员变动、加群申请），字段按事件类型取
/// </summary>
public record QQGroupEventObj
{
    [JsonPropertyName("timestamp")]
    public JsonElement Timestamp { get; set; }
    [JsonPropertyName("group_openid")]
    public string? GroupOpenId { get; set; }
    [JsonPropertyName("op_member_openid")]
    public string? OpMemberOpenId { get; set; }
    [JsonPropertyName("member_openid")]
    public string? MemberOpenId { get; set; }
    [JsonPropertyName("user_openid")]
    public string? UserOpenId { get; set; }
    [JsonPropertyName("union_group_openid")]
    public string? UnionGroupOpenId { get; set; }
    [JsonPropertyName("union_openid")]
    public string? UnionOpenId { get; set; }
    [JsonPropertyName("join_request_id")]
    public string? JoinRequestId { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("apply_at")]
    public string? ApplyAt { get; set; }
    [JsonPropertyName("apply_source")]
    public string? ApplySource { get; set; }
    [JsonPropertyName("invited_by")]
    public string? InvitedBy { get; set; }
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
    [JsonPropertyName("risk_tips")]
    public string? RiskTips { get; set; }
    [JsonPropertyName("verify_info")]
    public QQVerifyInfoObj? VerifyInfo { get; set; }
}

/// <summary>
/// 加群申请里的入群验证方式
/// </summary>
public record QQVerifyInfoObj
{
    [JsonPropertyName("method")]
    public string? Method { get; set; }
    [JsonPropertyName("verify_message")]
    public string? VerifyMessage { get; set; }
}

/// <summary>
/// 好友 / 单聊事件（FRIEND_ADD、FRIEND_DEL、C2C_MSG_RECEIVE、C2C_MSG_REJECT）
/// </summary>
public record QQFriendEventObj
{
    [JsonPropertyName("timestamp")]
    public JsonElement Timestamp { get; set; }
    [JsonPropertyName("openid")]
    public string? OpenId { get; set; }
    /// <summary>
    /// 加好友场景：1000 缺省、1001 网络搜索（全部）、1002 网络搜索（机器人）、1003 群场景、
    /// 1004 空间场景、2001 站内分享资料页、2002 站外分享资料页、2003 站内分享链接、2004 站外分享链接
    /// </summary>
    [JsonPropertyName("scene")]
    public int Scene { get; set; }
    /// <summary>
    /// 开发者自定义的回调数据，用来区分不同来源
    /// </summary>
    [JsonPropertyName("scene_param")]
    public string? SceneParam { get; set; }
    /// <summary>
    /// 机器人分享链接的短链 code
    /// </summary>
    [JsonPropertyName("short_code")]
    public string? ShortCode { get; set; }
    [JsonPropertyName("author")]
    public QQFriendAuthorObj? Author { get; set; }
}

/// <summary>
/// 好友事件里的用户信息
/// </summary>
public record QQFriendAuthorObj
{
    [JsonPropertyName("union_openid")]
    public string? UnionOpenId { get; set; }
}

/// <summary>
/// 频道事件（频道 / 子频道 / 成员 / 消息撤回 / 表情表态），字段按事件类型取
/// </summary>
public record QQGuildEventObj
{
    /// <summary>
    /// 频道 id 或子频道 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 所属频道 id
    /// </summary>
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    /// <summary>
    /// 频道名或子频道名
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    /// <summary>
    /// 频道头像
    /// </summary>
    [JsonPropertyName("icon")]
    public string? Icon { get; set; }
    /// <summary>
    /// 创建者 id
    /// </summary>
    [JsonPropertyName("owner_id")]
    public string? OwnerId { get; set; }
    /// <summary>
    /// 成员数
    /// </summary>
    [JsonPropertyName("member_count")]
    public int MemberCount { get; set; }
    /// <summary>
    /// 成员上限
    /// </summary>
    [JsonPropertyName("max_members")]
    public int MaxMembers { get; set; }
    /// <summary>
    /// 频道简介
    /// </summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }
    /// <summary>
    /// 加入时间，ISO8601
    /// </summary>
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
    /// <summary>
    /// 操作人 id
    /// </summary>
    [JsonPropertyName("op_user_id")]
    public string? OpUserId { get; set; }
    /// <summary>
    /// 子频道类型
    /// </summary>
    [JsonPropertyName("type")]
    public int Type { get; set; }
    /// <summary>
    /// 子频道子类型
    /// </summary>
    [JsonPropertyName("sub_type")]
    public int SubType { get; set; }
    /// <summary>
    /// 子频道 id
    /// </summary>
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    /// <summary>
    /// 消息 id
    /// </summary>
    [JsonPropertyName("message_id")]
    public string? MessageId { get; set; }
    /// <summary>
    /// 成员的用户信息
    /// </summary>
    [JsonPropertyName("user")]
    public QQGuildUserObj? User { get; set; }
    /// <summary>
    /// 成员昵称
    /// </summary>
    [JsonPropertyName("nick")]
    public string? Nick { get; set; }
    /// <summary>
    /// 成员身份组
    /// </summary>
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }
    /// <summary>
    /// 表情表态的用户 id
    /// </summary>
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
    /// <summary>
    /// 表情表态的表情
    /// </summary>
    [JsonPropertyName("emoji")]
    public QQEmojiObj? Emoji { get; set; }
    /// <summary>
    /// 表情表态的目标
    /// </summary>
    [JsonPropertyName("target")]
    public QQReactionTargetObj? Target { get; set; }
}

/// <summary>
/// 频道里的用户
/// </summary>
public record QQGuildUserObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
    /// <summary>
    /// 跨应用统一 OpenID
    /// </summary>
    [JsonPropertyName("union_openid")]
    public string? UnionOpenId { get; set; }
}

/// <summary>
/// 消息里的成员信息
/// </summary>
public record QQGuildMemberObj
{
    [JsonPropertyName("nick")]
    public string? Nick { get; set; }
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
}

/// <summary>
/// 表情表态里的表情
/// </summary>
public record QQEmojiObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("type")]
    public int Type { get; set; }
}

/// <summary>
/// 表情表态的目标
/// </summary>
public record QQReactionTargetObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("type")]
    public int Type { get; set; }
}

/// <summary>
/// 频道消息事件
/// </summary>
public record QQGuildMessageObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }
    [JsonPropertyName("author")]
    public QQGuildUserObj? Author { get; set; }
    [JsonPropertyName("member")]
    public QQGuildMemberObj? Member { get; set; }
    /// <summary>
    /// 附件，图片直接给 url
    /// </summary>
    [JsonPropertyName("attachments")]
    public List<QQAttachmentObj>? Attachments { get; set; }
}
