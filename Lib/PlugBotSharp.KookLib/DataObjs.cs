using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlugBotSharp.KookLib;

/// <summary>
/// 网关地址
/// </summary>
public record KookGatewayResObj
{
    [JsonPropertyName("code")]
    public int Code { get; set; }
    [JsonPropertyName("message")]
    public string? Message { get; set; }
    [JsonPropertyName("data")]
    public KookGatewayObj? Data { get; set; }
}

/// <summary>
/// 网关数据
/// </summary>
public record KookGatewayObj
{
    /// <summary>
    /// websocket 地址
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// 发消息的请求体
/// </summary>
public record KookSendObj
{
    /// <summary>
    /// 消息类型：1 文本、2 图片、3 视频、4 文件、8 音频、9 kmarkdown、10 卡片
    /// </summary>
    [JsonPropertyName("type")]
    public int Type { get; set; } = 9;
    /// <summary>
    /// 目标频道 id，私信时是用户 id
    /// </summary>
    [JsonPropertyName("target_id")]
    public string? TargetId { get; set; }
    /// <summary>
    /// 消息内容
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    /// <summary>
    /// 引用消息的 msg_id
    /// </summary>
    [JsonPropertyName("quote")]
    public string? Quote { get; set; }
    /// <summary>
    /// 原样返回的随机串
    /// </summary>
    [JsonPropertyName("nonce")]
    public string? Nonce { get; set; }
    /// <summary>
    /// 要回复的消息 id，用于被动回复计费
    /// </summary>
    [JsonPropertyName("reply_msg_id")]
    public string? ReplyMsgId { get; set; }
    /// <summary>
    /// 临时消息的目标用户 id
    /// </summary>
    [JsonPropertyName("temp_target_id")]
    public string? TempTargetId { get; set; }
}

/// <summary>
/// 发消息的结果
/// </summary>
public record KookSendResObj
{
    [JsonPropertyName("code")]
    public int Code { get; set; }
    [JsonPropertyName("message")]
    public string? Message { get; set; }
    [JsonPropertyName("data")]
    public KookSendDataObj? Data { get; set; }
}

/// <summary>
/// 发消息返回的数据
/// </summary>
public record KookSendDataObj
{
    [JsonPropertyName("msg_id")]
    public string? MsgId { get; set; }
    [JsonPropertyName("msg_timestamp")]
    public long MsgTimestamp { get; set; }
    [JsonPropertyName("nonce")]
    public string? Nonce { get; set; }
}

/// <summary>
/// 事件体
/// </summary>
public record KookEventObj
{
    /// <summary>
    /// 频道类型：GROUP 频道，PERSON 私聊
    /// </summary>
    [JsonPropertyName("channel_type")]
    public string? ChannelType { get; set; }
    /// <summary>
    /// 消息类型，255 是系统消息
    /// </summary>
    [JsonPropertyName("type")]
    public int Type { get; set; }
    /// <summary>
    /// 频道 id，私聊时是用户 id
    /// </summary>
    [JsonPropertyName("target_id")]
    public string? TargetId { get; set; }
    /// <summary>
    /// 发送者 id
    /// </summary>
    [JsonPropertyName("author_id")]
    public string? AuthorId { get; set; }
    /// <summary>
    /// 消息内容
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    /// <summary>
    /// 消息 id
    /// </summary>
    [JsonPropertyName("msg_id")]
    public string? MsgId { get; set; }
    /// <summary>
    /// 消息时间戳
    /// </summary>
    [JsonPropertyName("msg_timestamp")]
    public long MsgTimestamp { get; set; }
    /// <summary>
    /// 客户端带的随机串
    /// </summary>
    [JsonPropertyName("nonce")]
    public string? Nonce { get; set; }
    /// <summary>
    /// 额外信息，系统消息的类型也在这里
    /// </summary>
    [JsonPropertyName("extra")]
    public KookExtraObj? Extra { get; set; }
}

/// <summary>
/// 事件里的额外信息
/// </summary>
public record KookExtraObj
{
    /// <summary>
    /// 系统消息的子类型，例如 joined_guild
    /// </summary>
    [JsonPropertyName("type")]
    public JsonElement? Type { get; set; }

    /// <summary>
    /// 事件子类型的字符串形式：消息事件里是数字，系统消息里是 joined_guild 这类字符串
    /// </summary>
    [JsonIgnore]
    public string? TypeName => Type?.ValueKind switch
    {
        JsonValueKind.String => Type.Value.GetString(),
        JsonValueKind.Number => Type.Value.ToString(),
        _ => null
    };
    /// <summary>
    /// 服务器 id
    /// </summary>
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    /// <summary>
    /// 频道名
    /// </summary>
    [JsonPropertyName("channel_name")]
    public string? ChannelName { get; set; }
    /// <summary>
    /// 私聊会话 code
    /// </summary>
    [JsonPropertyName("chat_code")]
    public string? ChatCode { get; set; }
    /// <summary>
    /// 发送者信息
    /// </summary>
    [JsonPropertyName("author")]
    public KookAuthorObj? Author { get; set; }
    /// <summary>
    /// 系统消息的具体内容
    /// </summary>
    [JsonPropertyName("body")]
    public JsonElement? Body { get; set; }
}

/// <summary>
/// 用户信息
/// </summary>
public record KookAuthorObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    [JsonPropertyName("nickname")]
    public string? Nickname { get; set; }
    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(KookGatewayResObj))]
[JsonSerializable(typeof(KookSendObj))]
[JsonSerializable(typeof(KookSendResObj))]
[JsonSerializable(typeof(KookEventObj))]
[JsonSerializable(typeof(object))]
public partial class KookJsonContext : JsonSerializerContext
{
}
