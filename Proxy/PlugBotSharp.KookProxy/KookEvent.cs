using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.KookLib;

namespace PlugBotSharp.KookProxy;

/// <summary>
/// 网关事件转成通用消息事件
/// </summary>
internal static class KookEvent
{
    /// <summary>
    /// 系统消息的类型
    /// </summary>
    private const int SystemMessage = 255;

    /// <summary>
    /// 解析事件，机器人自己发的消息返回 null
    /// </summary>
    /// <param name="proxyId">代理组件 id</param>
    /// <param name="uuid">实例 uuid</param>
    /// <param name="data">事件体</param>
    public static ProxyMessage? Parse(string proxyId, Guid uuid, JsonElement data)
    {
        var evt = data.Deserialize(KookJsonContext.Default.KookEventObj);

        if (evt is null)
        {
            return null;
        }

        // 机器人自己发的消息不处理，避免两个机器人来回刷
        if (evt.Extra?.Author?.Bot == true)
        {
            return null;
        }

        var isGroup = string.Equals(evt.ChannelType, "GROUP", StringComparison.OrdinalIgnoreCase);

        var message = evt.Type == SystemMessage
            ? new RawEventMessage
            {
                Name = "kook." + (evt.Extra?.TypeName ?? "system"),
                Payload = JsonNode.Parse(data.GetRawText())!
            }
            : KookMessage.FromEvent(evt.Type, evt.Content);

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = isGroup ? MessageSenderType.Group : MessageSenderType.User,
            Sender = evt.AuthorId ?? "",
            Target = isGroup ? evt.TargetId ?? "" : "",
            ReplyId = evt.MsgId,
            Message = message
        };
    }
}
