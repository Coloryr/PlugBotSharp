using System.Text.Json.Serialization;

namespace PlugBotSharp.DiscordLib;

/// <summary>
/// 网关信息
/// </summary>
public record DiscordGatewayResObj
{
    /// <summary>
    /// websocket 地址
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    /// <summary>
    /// 分片数
    /// </summary>
    [JsonPropertyName("shards")]
    public int Shards { get; set; }
}

/// <summary>
/// 消息事件体
/// </summary>
public record DiscordMessageObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    /// <summary>
    /// 频道 id，私信没有
    /// </summary>
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }
    [JsonPropertyName("author")]
    public DiscordUserObj? Author { get; set; }
    [JsonPropertyName("member")]
    public DiscordMemberObj? Member { get; set; }
    [JsonPropertyName("attachments")]
    public List<DiscordAttachmentObj>? Attachments { get; set; }
    [JsonPropertyName("mentions")]
    public List<DiscordUserObj>? Mentions { get; set; }
}

/// <summary>
/// 用户
/// </summary>
public record DiscordUserObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("global_name")]
    public string? GlobalName { get; set; }
    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
}

/// <summary>
/// 频道成员信息
/// </summary>
public record DiscordMemberObj
{
    [JsonPropertyName("nick")]
    public string? Nick { get; set; }
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
}

/// <summary>
/// 附件
/// </summary>
public record DiscordAttachmentObj
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    [JsonPropertyName("content_type")]
    public string? ContentType { get; set; }
    [JsonPropertyName("filename")]
    public string? Filename { get; set; }
    [JsonPropertyName("size")]
    public long Size { get; set; }
}

/// <summary>
/// 服务器
/// </summary>
public record DiscordGuildObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("icon")]
    public string? Icon { get; set; }
    [JsonPropertyName("owner_id")]
    public string? OwnerId { get; set; }
    [JsonPropertyName("member_count")]
    public int MemberCount { get; set; }
}

/// <summary>
/// 子频道
/// </summary>
public record DiscordChannelObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("type")]
    public int Type { get; set; }
    [JsonPropertyName("parent_id")]
    public string? ParentId { get; set; }
}

/// <summary>
/// 成员事件
/// </summary>
public record DiscordMemberEventObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("user")]
    public DiscordUserObj? User { get; set; }
    [JsonPropertyName("nick")]
    public string? Nick { get; set; }
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
}

/// <summary>
/// 消息删除事件
/// </summary>
public record DiscordMessageDeleteObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
}

/// <summary>
/// 表情表态事件
/// </summary>
public record DiscordReactionObj
{
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("message_id")]
    public string? MessageId { get; set; }
    [JsonPropertyName("emoji")]
    public DiscordEmojiObj? Emoji { get; set; }
}

/// <summary>
/// 表情
/// </summary>
public record DiscordEmojiObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

/// <summary>
/// 发消息的请求体
/// </summary>
public record DiscordSendObj
{
    /// <summary>
    /// 消息内容，最长 2000 字符
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    /// <summary>
    /// 引用的消息
    /// </summary>
    [JsonPropertyName("message_reference")]
    public DiscordReferenceObj? MessageReference { get; set; }
    /// <summary>
    /// 允许的 @，默认谁都不 @，避免误 @ 全体
    /// </summary>
    [JsonPropertyName("allowed_mentions")]
    public DiscordAllowedMentionsObj? AllowedMentions { get; set; } = new();
}

/// <summary>
/// 引用消息
/// </summary>
public record DiscordReferenceObj
{
    [JsonPropertyName("message_id")]
    public string? MessageId { get; set; }
    /// <summary>
    /// 被引用的消息被删时是否报错，默认不报错
    /// </summary>
    [JsonPropertyName("fail_if_not_exists")]
    public bool FailIfNotExists { get; set; }
}

/// <summary>
/// 允许的 @
/// </summary>
public record DiscordAllowedMentionsObj
{
    /// <summary>
    /// 空的解析列表表示不 @ 任何人
    /// </summary>
    [JsonPropertyName("parse")]
    public List<string> Parse { get; set; } = [];
}

/// <summary>
/// 发消息的结果
/// </summary>
public record DiscordSendResObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(DiscordGatewayResObj))]
[JsonSerializable(typeof(DiscordMessageObj))]
[JsonSerializable(typeof(DiscordSendObj))]
[JsonSerializable(typeof(DiscordSendResObj))]
[JsonSerializable(typeof(DiscordMemberEventObj))]
[JsonSerializable(typeof(DiscordMessageDeleteObj))]
[JsonSerializable(typeof(DiscordReactionObj))]
[JsonSerializable(typeof(DiscordGuildObj))]
[JsonSerializable(typeof(DiscordChannelObj))]
[JsonSerializable(typeof(object))]
public partial class DiscordJsonContext : JsonSerializerContext
{
}
