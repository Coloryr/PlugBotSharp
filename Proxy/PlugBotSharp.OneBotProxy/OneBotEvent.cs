using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.OneBotLib;

namespace PlugBotSharp.OneBotProxy;

/// <summary>
/// OneBot 事件转成通用消息事件
/// </summary>
internal static class OneBotEvent
{
    /// <summary>
    /// 解析事件，不认识的事件返回 null
    /// </summary>
    /// <param name="proxyId">代理组件 id</param>
    /// <param name="uuid">实例 uuid</param>
    /// <param name="evt">上报的事件</param>
    /// <param name="version">协议版本</param>
    public static ProxyMessage? Parse(string proxyId, Guid uuid, JsonElement evt, OneBotVersion version = OneBotVersion.V11)
    {
        return version == OneBotVersion.V12
            ? ParseV12(proxyId, uuid, evt)
            : ParseV11(proxyId, uuid, evt);
    }

    /// <summary>
    /// v11：post_type 区分消息、通知、请求
    /// </summary>
    private static ProxyMessage? ParseV11(string proxyId, Guid uuid, JsonElement evt)
    {
        if (!evt.TryGetProperty("post_type", out var postType))
        {
            return null;
        }

        return postType.GetString() switch
        {
            "message" => ParseMessage(proxyId, uuid, evt, OneBotVersion.V11),
            "notice" => ParseNotice(proxyId, uuid, evt, OneBotVersion.V11),
            "request" => ParseRequest(proxyId, uuid, evt, OneBotVersion.V11),
            _ => null
        };
    }

    /// <summary>
    /// v12：type 区分消息、通知、请求，detail_type 再细分
    /// </summary>
    private static ProxyMessage? ParseV12(string proxyId, Guid uuid, JsonElement evt)
    {
        if (!evt.TryGetProperty("type", out var type))
        {
            return null;
        }

        return type.GetString() switch
        {
            "message" => ParseMessage(proxyId, uuid, evt, OneBotVersion.V12),
            "notice" => ParseNotice(proxyId, uuid, evt, OneBotVersion.V12),
            "request" => ParseRequest(proxyId, uuid, evt, OneBotVersion.V12),
            _ => null
        };
    }

    /// <summary>
    /// 消息事件：群聊 / 私聊转成对应类型
    /// </summary>
    private static ProxyMessage? ParseMessage(string proxyId, Guid uuid, JsonElement evt, OneBotVersion version)
    {
        var detail = GetString(evt, version == OneBotVersion.V12 ? "detail_type" : "message_type");

        if (detail is not ("group" or "private"))
        {
            return null;
        }

        if (!evt.TryGetProperty("message", out var message))
        {
            return null;
        }

        var isGroup = detail == "group";

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = isGroup ? MessageSenderType.Group : MessageSenderType.User,
            Sender = GetString(evt, "user_id"),
            Target = isGroup ? GetString(evt, "group_id") : "",
            ReplyId = GetString(evt, "message_id"),
            Message = OneBotMessage.FromSegments(message, out _, version)
        };
    }

    /// <summary>
    /// 通知事件：成员进出、管理员、禁言、撤回这些
    /// </summary>
    private static ProxyMessage? ParseNotice(string proxyId, Guid uuid, JsonElement evt, OneBotVersion version)
    {
        var detail = GetString(evt, version == OneBotVersion.V12 ? "detail_type" : "notice_type");
        var sub = GetString(evt, "sub_type");
        var group = GetString(evt, "group_id");
        var user = GetString(evt, "user_id");
        var op = GetString(evt, "operator_id");
        var messageId = GetString(evt, "message_id");

        EventMessage message = detail switch
        {
            "group_increase" => new GroupMemberAddMessage
            {
                GroupOpenId = group,
                OperatorOpenId = op,
                MemberOpenId = user
            },
            "group_decrease" => new GroupMemberRemoveMessage
            {
                GroupOpenId = group,
                OperatorOpenId = op,
                MemberOpenId = user
            },
            "group_admin" => new GroupAdminMessage
            {
                GroupOpenId = group,
                MemberOpenId = user,
                IsSet = sub == "set"
            },
            "group_ban" => new GroupBanMessage
            {
                GroupOpenId = group,
                OperatorOpenId = op,
                MemberOpenId = user,
                Lifted = sub == "lift_ban",
                Duration = GetLong(evt, "duration")
            },
            "friend_add" => new FriendAddMessage
            {
                UserOpenId = user
            },
            "group_recall" => new MessageRecallMessage
            {
                GroupOpenId = group,
                OperatorOpenId = op,
                MemberOpenId = user,
                MessageId = messageId
            },
            "friend_recall" => new MessageRecallMessage
            {
                MemberOpenId = user,
                MessageId = messageId
            },
            _ => new RawEventMessage
            {
                Name = EventName("notice", detail, sub),
                Payload = JsonSerializer.SerializeToNode(evt)!
            }
        };

        message = message with { Timestamp = GetLong(evt, "time") };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = group.Length > 0 ? MessageSenderType.Group : MessageSenderType.User,
            // 没有操作者的事件（比如成员自己进群）就当当事人触发的
            Sender = op.Length > 0 ? op : user,
            Target = group,
            Message = message
        };
    }

    /// <summary>
    /// 请求事件：加好友、加群申请
    /// </summary>
    private static ProxyMessage? ParseRequest(string proxyId, Guid uuid, JsonElement evt, OneBotVersion version)
    {
        var detail = GetString(evt, version == OneBotVersion.V12 ? "detail_type" : "request_type");
        var sub = GetString(evt, "sub_type");
        var group = GetString(evt, "group_id");
        var user = GetString(evt, "user_id");
        var flag = GetString(evt, "flag");
        var comment = GetString(evt, "comment");

        EventMessage message = detail switch
        {
            "friend" => new FriendRequestMessage
            {
                UserOpenId = user,
                RequestId = flag,
                VerifyMessage = comment
            },
            "group" => new GroupJoinRequestMessage
            {
                GroupOpenId = group,
                MemberOpenId = user,
                JoinRequest = new JoinRequestInfo
                {
                    RequestId = flag,
                    ApplySource = sub,
                    VerifyMessage = comment
                }
            },
            _ => new RawEventMessage
            {
                Name = EventName("request", detail, sub),
                Payload = JsonSerializer.SerializeToNode(evt)!
            }
        };

        message = message with { Timestamp = GetLong(evt, "time") };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = group.Length > 0 ? MessageSenderType.Group : MessageSenderType.User,
            Sender = user,
            Target = group,
            Message = message
        };
    }

    /// <summary>
    /// 事件名，代理没归类时给插件看：notice.group_upload、notice.notify.poke
    /// </summary>
    private static string EventName(string kind, string detail, string sub)
    {
        if (string.IsNullOrEmpty(detail))
        {
            return kind + ".unknown";
        }

        return string.IsNullOrEmpty(sub) ? kind + "." + detail : kind + "." + detail + "." + sub;
    }

    /// <summary>
    /// 取字段，v11 是数字，v12 是字符串
    /// </summary>
    private static string GetString(JsonElement evt, string name)
    {
        if (!evt.TryGetProperty(name, out var value))
        {
            return "";
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => ""
        };
    }

    /// <summary>
    /// 取数字字段
    /// </summary>
    private static long GetLong(JsonElement evt, string name)
    {
        if (!evt.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number) ? number : 0;
    }
}
