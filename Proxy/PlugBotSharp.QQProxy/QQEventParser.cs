using System.Text.Json;
using System.Text.RegularExpressions;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.QQProxy;

/// <summary>
/// 把平台的回调事件转成通用的消息事件
/// </summary>
internal static partial class QQEventParser
{
    /// <summary>
    /// 解析事件，不是消息事件时返回 null
    /// </summary>
    /// <param name="proxyId">代理组件 id</param>
    /// <param name="uuid">实例 uuid</param>
    /// <param name="envelope">回调信封</param>
    public static ProxyMessage? Parse(string proxyId, Guid uuid, BaseMessageObj envelope)
    {
        try
        {
            return envelope.Type switch
            {
                EventNames.GroupAtMessageCreate or EventNames.GroupMessage => ParseGroup(proxyId, uuid, envelope),
                EventNames.GroupMessageCreate => ParseC2C(proxyId, uuid, envelope),
                EventNames.GroupAdd => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupAddRobot),
                EventNames.GroupRemove => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupDelRobot),
                EventNames.GroupMessageOn => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupMsgReceive),
                EventNames.GroupMessageOff => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupMsgReject),
                EventNames.GroupMemberAdd => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupMemberAdd),
                EventNames.GroupMemberRemove => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupMemberRemove),
                EventNames.GroupJoinRequest => ParseGroupEvent(proxyId, uuid, envelope, EventType.GroupJoinRequest),
                EventNames.FriendAdd => ParseFriendEvent(proxyId, uuid, envelope, EventType.FriendAdd),
                EventNames.FriendDelete => ParseFriendEvent(proxyId, uuid, envelope, EventType.FriendDelete),
                EventNames.FriendMessageOn => ParseFriendEvent(proxyId, uuid, envelope, EventType.FriendMsgReceive),
                EventNames.FriendMessageOff => ParseFriendEvent(proxyId, uuid, envelope, EventType.FriendMsgReject),
                EventNames.GuildCreate => ParseGuildEvent(proxyId, uuid, envelope, EventType.GuildCreate),
                EventNames.GuildUpdate => ParseGuildEvent(proxyId, uuid, envelope, EventType.GuildUpdate),
                EventNames.GuildDelete => ParseGuildEvent(proxyId, uuid, envelope, EventType.GuildDelete),
                EventNames.GuildChannelCreate => ParseChannelEvent(proxyId, uuid, envelope, EventType.ChannelCreate),
                EventNames.GuildChannelUpdate => ParseChannelEvent(proxyId, uuid, envelope, EventType.ChannelUpdate),
                EventNames.GuildChannelDelete => ParseChannelEvent(proxyId, uuid, envelope, EventType.ChannelDelete),
                EventNames.GuildMemberAdd => ParseGuildMemberEvent(proxyId, uuid, envelope, EventType.GuildMemberAdd),
                EventNames.GuildMemberUpdate => ParseGuildMemberEvent(proxyId, uuid, envelope, EventType.GuildMemberUpdate),
                EventNames.GuildMemberRemove => ParseGuildMemberEvent(proxyId, uuid, envelope, EventType.GuildMemberRemove),
                EventNames.GuildMessageDelete or EventNames.MessageDelete or EventNames.UserMessageDelete
                    => ParseMessageDeleteEvent(proxyId, uuid, envelope),
                EventNames.GuildMessageReactionAdd => ParseReactionEvent(proxyId, uuid, envelope, EventType.ReactionAdd),
                EventNames.GuildMessageReactionRemove => ParseReactionEvent(proxyId, uuid, envelope, EventType.ReactionRemove),
                EventNames.AtMessageCreate or EventNames.GuildMessageCreate
                    => ParseGuildMessage(proxyId, uuid, envelope, MessageSenderType.Guild),
                EventNames.UserMessageCreate => ParseGuildMessage(proxyId, uuid, envelope, MessageSenderType.GuildUser),
                _ when envelope.Type?.StartsWith("FORUM_", StringComparison.Ordinal) == true
                    || envelope.Type?.StartsWith("AUDIO_", StringComparison.Ordinal) == true
                    || envelope.Type is EventNames.InteractionCreate or EventNames.MessageAuditPass or EventNames.MessageAuditReject
                    => ParseRawEvent(proxyId, uuid, envelope),
                _ => null
            };
        }
        catch (Exception e)
        {
            // 解析失败要把报文留下来，不然只能看到一句"收到事件"
            ProxyInstance.Logger.Error(e, ProxyLang.GetLang(ProxyLangKey.EventParseError, envelope.Type, envelope.Data));

            return null;
        }
    }

    /// <summary>
    /// 群消息
    /// </summary>
    private static ProxyMessage? ParseGroup(string proxyId, Guid uuid, BaseMessageObj envelope)
    {
        var data = envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQGroupMessageObj);

        if (data is null)
        {
            return null;
        }

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            Sender = data.Author?.MemberOpenId ?? data.Author?.Id ?? "",
            Target = data.GroupOpenId ?? data.GroupId ?? "",
            ReplyId = data.Id,
            Message = Build(data.Content, data.Attachments)
        };
    }

    /// <summary>
    /// 单聊消息
    /// </summary>
    private static ProxyMessage? ParseC2C(string proxyId, Guid uuid, BaseMessageObj envelope)
    {
        var data = envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQC2CMessageObj);

        if (data is null)
        {
            return null;
        }

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.User,
            Sender = data.Author?.UserOpenId ?? data.Author?.Id ?? "",
            ReplyId = data.Id,
            Message = Build(data.Content, data.Attachments)
        };
    }

    /// <summary>
    /// 群事件：机器人进群 / 退群、消息推送开关、成员变动、加群申请
    /// </summary>
    private static ProxyMessage? ParseGroupEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToGroupEvent(envelope);

        if (data is null)
        {
            return null;
        }

        var eventId = envelope.Id ?? "";
        var timestamp = ParseTimestamp(data.Timestamp);
        var unionOpenId = data.UnionOpenId ?? "";
        var group = data.GroupOpenId ?? "";
        var op = data.OpMemberOpenId ?? "";
        var unionGroup = data.UnionGroupOpenId ?? "";
        var member = data.MemberOpenId ?? "";

        GroupEventMessage message = type switch
        {
            EventType.GroupAddRobot => new GroupAddRobotMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup
            },
            EventType.GroupDelRobot => new GroupDelRobotMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup
            },
            EventType.GroupMsgReceive => new GroupMsgReceiveMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup
            },
            EventType.GroupMsgReject => new GroupMsgRejectMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup
            },
            EventType.GroupMemberAdd => new GroupMemberAddMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup, MemberOpenId = member
            },
            EventType.GroupMemberRemove => new GroupMemberRemoveMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup,
                MemberOpenId = member, UserOpenId = data.UserOpenId ?? ""
            },
            EventType.GroupJoinRequest => new GroupJoinRequestMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId,
                GroupOpenId = group, OperatorOpenId = op, UnionGroupOpenId = unionGroup,
                MemberOpenId = member, JoinRequest = BuildJoinRequest(data)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            // 群成员加入没有操作者，其余事件的操作者就是当事人自己
            Sender = op.Length == 0 ? member : op,
            Target = group,
            // 可回复的事件带上 event_id，插件回复时就是被动回复，不占主动消息额度
            ReplyEventId = SupportsPassiveReply(type) && eventId.Length > 0 ? eventId : null,
            Message = message
        };
    }

    /// <summary>
    /// 好友 / 单聊事件：加好友、删好友、单聊消息推送开关
    /// </summary>
    private static ProxyMessage? ParseFriendEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToFriendEvent(envelope);

        if (data is null)
        {
            return null;
        }

        var eventId = envelope.Id ?? "";
        var timestamp = ParseTimestamp(data.Timestamp);
        var unionOpenId = data.Author?.UnionOpenId ?? "";
        var openId = data.OpenId ?? "";

        FriendEventMessage message = type switch
        {
            EventType.FriendAdd => new FriendAddMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId, UserOpenId = openId,
                Scene = data.Scene, SceneParam = data.SceneParam ?? "", ShortCode = data.ShortCode ?? ""
            },
            EventType.FriendDelete => new FriendDeleteMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId, UserOpenId = openId
            },
            EventType.FriendMsgReceive => new FriendMsgReceiveMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId, UserOpenId = openId
            },
            EventType.FriendMsgReject => new FriendMsgRejectMessage
            {
                EventId = eventId, Timestamp = timestamp, UnionOpenId = unionOpenId, UserOpenId = openId
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.User,
            Sender = openId,
            // 好友类的四个事件都支持用 event_id 被动回复
            ReplyEventId = eventId.Length > 0 ? eventId : null,
            Message = message
        };
    }

    /// <summary>
    /// 频道事件：创建 / 更新 / 解散
    /// </summary>
    private static ProxyMessage? ParseGuildEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToGuildEvent(envelope);

        if (data is null)
        {
            return null;
        }

        GuildDetailEventMessage message = type switch
        {
            EventType.GuildCreate => new GuildCreateMessage(),
            EventType.GuildUpdate => new GuildUpdateMessage(),
            EventType.GuildDelete => new GuildDeleteMessage(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        message = message with
        {
            GuildOpenId = data.Id ?? "",
            OperatorOpenId = data.OpUserId ?? "",
            EventId = envelope.Id ?? "",
            Name = data.Name ?? "",
            Icon = data.Icon ?? "",
            OwnerOpenId = data.OwnerId ?? "",
            MemberCount = data.MemberCount,
            MaxMembers = data.MaxMembers,
            Description = data.Description ?? "",
            JoinedAt = data.JoinedAt ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = message.OperatorOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 子频道事件：创建 / 更新 / 删除
    /// </summary>
    private static ProxyMessage? ParseChannelEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToGuildEvent(envelope);

        if (data is null)
        {
            return null;
        }

        ChannelEventMessage message = type switch
        {
            EventType.ChannelCreate => new ChannelCreateMessage(),
            EventType.ChannelUpdate => new ChannelUpdateMessage(),
            EventType.ChannelDelete => new ChannelDeleteMessage(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        message = message with
        {
            GuildOpenId = data.GuildId ?? "",
            ChannelOpenId = data.Id ?? "",
            Name = data.Name ?? "",
            ChannelType = data.Type,
            SubType = data.SubType,
            OwnerOpenId = data.OwnerId ?? "",
            OperatorOpenId = data.OpUserId ?? "",
            EventId = envelope.Id ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = message.OperatorOpenId,
            Target = message.ChannelOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 频道成员事件：加入 / 更新 / 退出
    /// </summary>
    private static ProxyMessage? ParseGuildMemberEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToGuildEvent(envelope);

        if (data is null)
        {
            return null;
        }

        GuildMemberEventMessage message = type switch
        {
            EventType.GuildMemberAdd => new GuildMemberAddMessage(),
            EventType.GuildMemberUpdate => new GuildMemberUpdateMessage(),
            EventType.GuildMemberRemove => new GuildMemberRemoveMessage(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        message = message with
        {
            GuildOpenId = data.GuildId ?? "",
            MemberOpenId = data.User?.Id ?? "",
            Nick = data.Nick ?? "",
            Roles = data.Roles ?? [],
            JoinedAt = data.JoinedAt ?? "",
            OperatorOpenId = data.OpUserId ?? "",
            EventId = envelope.Id ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = message.OperatorOpenId.Length > 0 ? message.OperatorOpenId : message.MemberOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 频道消息撤回
    /// </summary>
    private static ProxyMessage? ParseMessageDeleteEvent(string proxyId, Guid uuid, BaseMessageObj envelope)
    {
        var data = ToGuildEvent(envelope);

        if (data is null)
        {
            return null;
        }

        var message = new MessageDeleteMessage
        {
            GuildOpenId = data.GuildId ?? "",
            ChannelOpenId = data.ChannelId ?? "",
            MessageId = data.Id ?? "",
            OperatorOpenId = data.OpUserId ?? "",
            EventId = envelope.Id ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = message.OperatorOpenId,
            Target = message.ChannelOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 频道消息的表情表态
    /// </summary>
    private static ProxyMessage? ParseReactionEvent(string proxyId, Guid uuid, BaseMessageObj envelope, EventType type)
    {
        var data = ToGuildEvent(envelope);

        if (data is null)
        {
            return null;
        }

        MessageReactionEventMessage message = type switch
        {
            EventType.ReactionAdd => new MessageReactionAddMessage(),
            EventType.ReactionRemove => new MessageReactionRemoveMessage(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        message = message with
        {
            GuildOpenId = data.GuildId ?? "",
            ChannelOpenId = data.ChannelId ?? "",
            MessageId = data.Target?.Id ?? "",
            UserOpenId = data.UserId ?? "",
            EmojiId = data.Emoji?.Id ?? "",
            EmojiName = data.Emoji?.Name ?? "",
            OperatorOpenId = data.UserId ?? "",
            EventId = envelope.Id ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = message.UserOpenId,
            Target = message.ChannelOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 子频道消息，私信走同一个消息体
    /// </summary>
    private static ProxyMessage? ParseGuildMessage(string proxyId, Guid uuid, BaseMessageObj envelope, MessageSenderType senderType)
    {
        var data = envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQGuildMessageObj);

        if (data is null)
        {
            return null;
        }

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = senderType,
            Sender = data.Author?.Id ?? "",
            Target = data.ChannelId ?? "",
            ReplyId = data.Id,
            ReplyEventId = envelope.Id,
            Message = Build(data.Content, data.Attachments)
        };
    }

    /// <summary>
    /// 代理还没归类的频道事件（审核、互动、论坛、音频）原样直通
    /// </summary>
    private static ProxyMessage? ParseRawEvent(string proxyId, Guid uuid, BaseMessageObj envelope)
    {
        if (envelope.Data is null)
        {
            return null;
        }

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Any,
            Sender = "",
            Message = new RawEventMessage
            {
                Name = envelope.Type,
                Payload = JsonSerializer.SerializeToNode(envelope.Data)!,
                EventId = envelope.Id ?? ""
            }
        };
    }

    /// <summary>
    /// 频道事件的数据体
    /// </summary>
    private static QQGuildEventObj? ToGuildEvent(BaseMessageObj envelope)
    {
        return envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQGuildEventObj);
    }

    /// <summary>
    /// 平台允许用 event_id 被动回复的群事件：机器人进群 / 退群、群消息推送开关
    /// </summary>
    /// <param name="type">事件类型</param>
    private static bool SupportsPassiveReply(EventType type)
    {
        return type is EventType.GroupAddRobot or EventType.GroupDelRobot
            or EventType.GroupMsgReceive or EventType.GroupMsgReject;
    }

    /// <summary>
    /// 群事件的数据体
    /// </summary>
    private static QQGroupEventObj? ToGroupEvent(BaseMessageObj envelope)
    {
        return envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQGroupEventObj);
    }

    /// <summary>
    /// 好友事件的数据体
    /// </summary>
    private static QQFriendEventObj? ToFriendEvent(BaseMessageObj envelope)
    {
        return envelope.Data == null
            ? null
            : JsonUtils.ToObj(envelope.Data.ToJsonString(), QQJsonContext.Default.QQFriendEventObj);
    }

    /// <summary>
    /// 加群申请的详情
    /// </summary>
    private static JoinRequestInfo BuildJoinRequest(QQGroupEventObj data)
    {
        return new JoinRequestInfo
        {
            RequestId = data.JoinRequestId ?? "",
            UserName = data.Username ?? "",
            ApplyTime = ParseTime(data.ApplyAt),
            ApplySource = data.ApplySource ?? "",
            InvitedBy = data.InvitedBy ?? "",
            VerifyMethod = data.VerifyInfo?.Method ?? "",
            VerifyMessage = data.VerifyInfo?.VerifyMessage ?? "",
            IsBot = data.Bot,
            RiskTips = data.RiskTips ?? ""
        };
    }

    /// <summary>
    /// 事件时间戳统一成 Unix 秒，平台一般给整数，偶尔给字符串
    /// </summary>
    private static long ParseTimestamp(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds))
        {
            return NormalizeTimestamp(seconds);
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();

            if (long.TryParse(text, out seconds))
            {
                return NormalizeTimestamp(seconds);
            }

            if (DateTimeOffset.TryParse(text, out var time))
            {
                return time.ToUnixTimeSeconds();
            }
        }

        return 0;
    }

    /// <summary>
    /// 毫秒时间戳按秒算
    /// </summary>
    private static long NormalizeTimestamp(long value)
    {
        return value > 10_000_000_000 ? value / 1000 : value;
    }

    /// <summary>
    /// 解析时间，平台给的就是 RFC3339
    /// </summary>
    private static DateTimeOffset? ParseTime(string? text)
    {
        return DateTimeOffset.TryParse(text, out var time) ? time : null;
    }

    /// <summary>
    /// 文本和附件组成通用消息
    /// </summary>
    private static BaseMessage Build(string? content, List<QQAttachmentObj>? attachments)
    {
        var text = CleanContent(content);
        var media = new List<BaseMessage>();

        foreach (var item in attachments ?? [])
        {
            if (string.IsNullOrWhiteSpace(item.Url))
            {
                continue;
            }

            media.Add(IsImage(item.ContentType)
                ? new ImageUrlMessage(item.Url, GuessImageType(item.Url))
                : new FileUrlMessage(item.Url));
        }

        if (media.Count == 0)
        {
            return new TextMessage(text);
        }

        if (text.Length == 0)
        {
            return media.Count == 1 ? media[0] : new ListMessage([.. media]);
        }

        return new ListMessage([new TextMessage(text), .. media]);
    }

    /// <summary>
    /// 去掉 content 里的 @ 标记，和平台一样把开头的空格去掉
    /// </summary>
    private static string CleanContent(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return "";
        }

        var text = MentionRegex().Replace(content, " ");
        text = MentionTagRegex().Replace(text, " ");

        return WhitespaceRegex().Replace(text, " ").Trim();
    }

    /// <summary>
    /// 附件是不是图片
    /// </summary>
    private static bool IsImage(string? contentType)
    {
        return contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// 从地址猜图片类型
    /// </summary>
    private static ImageType GuessImageType(string url)
    {
        var path = url.Split('?')[0].ToLowerInvariant();

        if (path.EndsWith(".png"))
        {
            return ImageType.Png;
        }

        return path.EndsWith(".webp") ? ImageType.Webp : ImageType.Jpeg;
    }

    [GeneratedRegex(@"<@!?[^>]+>|<qqbot-at-user[^>]*/>", RegexOptions.IgnoreCase)]
    private static partial Regex MentionRegex();

    [GeneratedRegex(@"</?[a-z][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MentionTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}