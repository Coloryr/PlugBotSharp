using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.DiscordLib;

namespace PlugBotSharp.DiscordProxy;

/// <summary>
/// 网关事件转成通用消息事件
/// </summary>
internal static class DiscordEvent
{
    /// <summary>
    /// 解析事件，机器人自己发的消息返回 null
    /// </summary>
    /// <param name="proxyId">代理组件 id</param>
    /// <param name="uuid">实例 uuid</param>
    /// <param name="type">事件名</param>
    /// <param name="data">事件体</param>
    public static ProxyMessage? Parse(string proxyId, Guid uuid, string type, JsonElement data)
    {
        return type switch
        {
            "MESSAGE_CREATE" => ParseMessage(proxyId, uuid, data),
            "GUILD_CREATE" => ParseGuild(proxyId, uuid, data, EventType.GuildCreate),
            "GUILD_UPDATE" => ParseGuild(proxyId, uuid, data, EventType.GuildUpdate),
            "GUILD_DELETE" => ParseGuild(proxyId, uuid, data, EventType.GuildDelete),
            "CHANNEL_CREATE" => ParseChannel(proxyId, uuid, data, EventType.ChannelCreate),
            "CHANNEL_UPDATE" => ParseChannel(proxyId, uuid, data, EventType.ChannelUpdate),
            "CHANNEL_DELETE" => ParseChannel(proxyId, uuid, data, EventType.ChannelDelete),
            "GUILD_MEMBER_ADD" => ParseMember(proxyId, uuid, data, EventType.GuildMemberAdd),
            "GUILD_MEMBER_UPDATE" => ParseMember(proxyId, uuid, data, EventType.GuildMemberUpdate),
            "GUILD_MEMBER_REMOVE" => ParseMember(proxyId, uuid, data, EventType.GuildMemberRemove),
            "MESSAGE_DELETE" => ParseDelete(proxyId, uuid, data),
            "MESSAGE_REACTION_ADD" => ParseReaction(proxyId, uuid, data, EventType.ReactionAdd),
            "MESSAGE_REACTION_REMOVE" => ParseReaction(proxyId, uuid, data, EventType.ReactionRemove),
            _ => ParseRaw(proxyId, uuid, type, data)
        };
    }

    /// <summary>
    /// 消息：频道消息是群，私信是单聊，回复目标都是子频道 id
    /// </summary>
    private static ProxyMessage? ParseMessage(string proxyId, Guid uuid, JsonElement data)
    {
        var msg = data.Deserialize(DiscordJsonContext.Default.DiscordMessageObj);

        if (msg?.Author is null)
        {
            return null;
        }

        // 机器人自己发的消息不处理，避免两个机器人来回刷
        if (msg.Author.Bot)
        {
            return null;
        }

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = string.IsNullOrEmpty(msg.GuildId) ? MessageSenderType.User : MessageSenderType.Group,
            Sender = msg.Author.Id ?? "",
            Target = msg.ChannelId ?? "",
            ReplyId = msg.Id,
            Message = DiscordMessage.FromEvent(msg)
        };
    }

    /// <summary>
    /// 服务器事件
    /// </summary>
    private static ProxyMessage? ParseGuild(string proxyId, Guid uuid, JsonElement data, EventType type)
    {
        var guild = data.Deserialize(DiscordJsonContext.Default.DiscordGuildObj);

        if (guild?.Id is null)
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
            GuildOpenId = guild.Id,
            Name = guild.Name ?? "",
            Icon = guild.Icon ?? "",
            OwnerOpenId = guild.OwnerId ?? "",
            MemberCount = guild.MemberCount
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = "",
            Message = message
        };
    }

    /// <summary>
    /// 子频道事件
    /// </summary>
    private static ProxyMessage? ParseChannel(string proxyId, Guid uuid, JsonElement data, EventType type)
    {
        var channel = data.Deserialize(DiscordJsonContext.Default.DiscordChannelObj);

        if (channel?.Id is null)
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
            GuildOpenId = channel.GuildId ?? "",
            ChannelOpenId = channel.Id,
            Name = channel.Name ?? "",
            ChannelType = channel.Type
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = "",
            Target = message.ChannelOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 成员事件
    /// </summary>
    private static ProxyMessage? ParseMember(string proxyId, Guid uuid, JsonElement data, EventType type)
    {
        var member = data.Deserialize(DiscordJsonContext.Default.DiscordMemberEventObj);

        if (member?.User?.Id is null)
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
            GuildOpenId = member.GuildId ?? "",
            MemberOpenId = member.User.Id,
            Nick = member.Nick ?? "",
            Roles = member.Roles ?? [],
            JoinedAt = member.JoinedAt ?? ""
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = member.User.Id,
            Message = message
        };
    }

    /// <summary>
    /// 消息撤回
    /// </summary>
    private static ProxyMessage? ParseDelete(string proxyId, Guid uuid, JsonElement data)
    {
        var deleted = data.Deserialize(DiscordJsonContext.Default.DiscordMessageDeleteObj);

        if (deleted?.Id is null)
        {
            return null;
        }

        var message = new MessageDeleteMessage
        {
            GuildOpenId = deleted.GuildId ?? "",
            ChannelOpenId = deleted.ChannelId ?? "",
            MessageId = deleted.Id
        };

        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Guild,
            Sender = "",
            Target = message.ChannelOpenId,
            Message = message
        };
    }

    /// <summary>
    /// 表情表态
    /// </summary>
    private static ProxyMessage? ParseReaction(string proxyId, Guid uuid, JsonElement data, EventType type)
    {
        var reaction = data.Deserialize(DiscordJsonContext.Default.DiscordReactionObj);

        if (reaction?.MessageId is null)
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
            GuildOpenId = reaction.GuildId ?? "",
            ChannelOpenId = reaction.ChannelId ?? "",
            MessageId = reaction.MessageId,
            UserOpenId = reaction.UserId ?? "",
            EmojiId = reaction.Emoji?.Id ?? "",
            EmojiName = reaction.Emoji?.Name ?? "",
            OperatorOpenId = reaction.UserId ?? ""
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
    /// 没归类的 Discord 事件原样直通
    /// </summary>
    private static ProxyMessage? ParseRaw(string proxyId, Guid uuid, string type, JsonElement data)
    {
        return new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid,
            SenderType = MessageSenderType.Any,
            Sender = "",
            Message = new RawEventMessage
            {
                Name = "discord." + type,
                Payload = JsonNode.Parse(data.GetRawText())!
            }
        };
    }
}
