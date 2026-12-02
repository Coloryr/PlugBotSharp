using System.Text.Json.Serialization;

namespace PlugBotSharp.GitHubProxy;

/// <summary>
/// 实例配置，放在 Instances/{uuid}/config.json
/// </summary>
public record InstanceDataObj
{
    /// <summary>
    /// webhook 的 secret，配了就会校验 X-Hub-Signature-256
    /// </summary>
    public string Secret { get; set; } = "";
    /// <summary>
    /// 访问令牌，插件回评论时用；只收事件可以不填
    /// </summary>
    public string Token { get; set; } = "";
    /// <summary>
    /// 插件返回的消息是否自动发成 issue / pull request 评论
    /// </summary>
    public bool CommentOnReply { get; set; } = true;
}

/// <summary>
/// 组件配置，放在 Configs/githubproxy/Config.json
/// </summary>
public record ProxyConfigObj
{
    /// <summary>
    /// 是否记录收到的原始报文
    /// </summary>
    public bool LogEvent { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(InstanceDataObj))]
[JsonSerializable(typeof(ProxyConfigObj))]
internal partial class SourceGenerationContext : JsonSerializerContext
{
}
