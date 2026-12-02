using System.Text.Json.Serialization;

namespace PlugBotSharp.DiscordProxy;

/// <summary>
/// 实例配置，放在 Instances/{uuid}/config.json
/// </summary>
public record InstanceDataObj
{
    /// <summary>
    /// 机器人 token，Discord 开发者后台 Bot 页的 Token
    /// </summary>
    public string Token { get; set; } = "";
    /// <summary>
    /// 要订阅的事件位，默认 GUILDS | GUILD_MESSAGES | DIRECT_MESSAGES | MESSAGE_CONTENT
    /// </summary>
    public int Intents { get; set; } = 37377;
    /// <summary>
    /// 断线后多少秒重连
    /// </summary>
    public int ReconnectSeconds { get; set; } = 5;
}

/// <summary>
/// 组件配置，放在 Configs/discordproxy/Config.json
/// </summary>
public record ProxyConfigObj
{
    /// <summary>
    /// 是否记录收到的原始事件
    /// </summary>
    public bool LogEvent { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(InstanceDataObj))]
[JsonSerializable(typeof(ProxyConfigObj))]
internal partial class SourceGenerationContext : JsonSerializerContext
{
}
