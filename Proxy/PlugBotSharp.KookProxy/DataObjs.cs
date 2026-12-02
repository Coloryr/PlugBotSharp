using System.Text.Json.Serialization;

namespace PlugBotSharp.KookProxy;

/// <summary>
/// 实例配置，放在 Instances/{uuid}/config.json
/// </summary>
public record InstanceDataObj
{
    /// <summary>
    /// 机器人 token，KOOK 开发者后台的机器人 Token
    /// </summary>
    public string Token { get; set; } = "";
    /// <summary>
    /// 网关下发的数据是否 zlib 压缩，默认不压缩
    /// </summary>
    public bool Compress { get; set; }
    /// <summary>
    /// 断线后多少秒重连
    /// </summary>
    public int ReconnectSeconds { get; set; } = 5;
}

/// <summary>
/// 组件配置，放在 Configs/kookproxy/Config.json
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
