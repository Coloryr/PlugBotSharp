using System.Text.Json.Serialization;

namespace McPingPlugin.Ping;

/// <summary>
/// Java 版状态响应体，字段名和协议里的一致
/// </summary>
public sealed class ServerStatus
{
    /// <summary>
    /// 版本信息
    /// </summary>
    [JsonPropertyName("version")]
    public ServerVersion? Version { get; set; }

    /// <summary>
    /// 玩家信息
    /// </summary>
    [JsonPropertyName("players")]
    public ServerPlayers? Players { get; set; }

    /// <summary>
    /// MOTD
    /// </summary>
    [JsonPropertyName("description")]
    public MotdChat? Description { get; set; }

    /// <summary>
    /// 图标，data:image/png;base64, 开头
    /// </summary>
    [JsonPropertyName("favicon")]
    public string? Favicon { get; set; }

    /// <summary>
    /// Forge / FML 的模组信息
    /// </summary>
    [JsonPropertyName("modinfo")]
    public ServerModInfo? ModInfo { get; set; }
}

/// <summary>
/// 服务端版本
/// </summary>
public sealed class ServerVersion
{
    /// <summary>
    /// 版本名，比如 1.20.4
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// 协议号
    /// </summary>
    [JsonPropertyName("protocol")]
    public int Protocol { get; set; }
}

/// <summary>
/// 玩家信息
/// </summary>
public sealed class ServerPlayers
{
    /// <summary>
    /// 最大人数
    /// </summary>
    [JsonPropertyName("max")]
    public int Max { get; set; }

    /// <summary>
    /// 在线人数
    /// </summary>
    [JsonPropertyName("online")]
    public int Online { get; set; }

    /// <summary>
    /// 在线玩家取样，很多服务端不返回
    /// </summary>
    [JsonPropertyName("sample")]
    public List<ServerPlayer>? Sample { get; set; }
}

/// <summary>
/// 在线玩家
/// </summary>
public sealed class ServerPlayer
{
    /// <summary>
    /// 玩家名
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// 玩家 UUID
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

/// <summary>
/// 模组信息，Forge 系服务端会带
/// </summary>
public sealed class ServerModInfo
{
    /// <summary>
    /// 类型，比如 FML
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>
    /// 模组列表
    /// </summary>
    [JsonPropertyName("modList")]
    public List<ServerMod>? ModList { get; set; }
}

/// <summary>
/// 单个模组
/// </summary>
public sealed class ServerMod
{
    /// <summary>
    /// 模组 id
    /// </summary>
    [JsonPropertyName("modid")]
    public string? ModId { get; set; }

    /// <summary>
    /// 模组版本
    /// </summary>
    [JsonPropertyName("version")]
    public string? Version { get; set; }
}
