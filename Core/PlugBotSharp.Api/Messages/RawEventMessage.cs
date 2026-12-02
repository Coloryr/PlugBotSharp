using System.Text.Json.Nodes;

namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 直通事件：代理没归类的平台事件，原样交给插件，和 <see cref="RawMessage"/> 一个思路
/// </summary>
public record RawEventMessage : EventMessage
{
    public RawEventMessage() : base(EventType.Raw)
    {
    }

    /// <summary>
    /// 事件名，代理自己定，例如 notice.group_upload
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// 原始报文
    /// </summary>
    public required JsonNode Payload { get; init; }
}
