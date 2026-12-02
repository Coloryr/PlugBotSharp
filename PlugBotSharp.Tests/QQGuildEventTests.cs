using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// 频道（guild）事件解析
/// </summary>
public class QQGuildEventTests
{
    [Fact]
    public void Guild_create_becomes_a_guild_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GUILD_CREATE",
              "id": "GUILD_CREATE:1",
              "d": {
                "id": "guild-1",
                "name": "技术交流频道",
                "icon": "https://example.com/icon.png",
                "owner_id": "owner-1",
                "member_count": 100,
                "max_members": 1000,
                "description": "一起聊技术",
                "joined_at": "2026-01-01T00:00:00+08:00",
                "op_user_id": "operator-1"
              }
            }
            """)!;

        Assert.Equal(MessageSenderType.Guild, message.SenderType);
        Assert.Equal("operator-1", message.Sender);

        var evt = Assert.IsType<GuildCreateMessage>(message.Message);
        Assert.Equal(EventType.GuildCreate, evt.Event);
        Assert.Equal("guild-1", evt.GuildOpenId);
        Assert.Equal("技术交流频道", evt.Name);
        Assert.Equal("owner-1", evt.OwnerOpenId);
        Assert.Equal(100, evt.MemberCount);
        Assert.Equal(1000, evt.MaxMembers);
        Assert.Equal("operator-1", evt.OperatorOpenId);
        Assert.Equal("GUILD_CREATE:1", evt.EventId);
    }

    [Fact]
    public void Channel_create_becomes_a_channel_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "CHANNEL_CREATE",
              "d": {
                "id": "channel-1",
                "guild_id": "guild-1",
                "name": "新子频道",
                "type": 0,
                "sub_type": 2,
                "owner_id": "owner-1",
                "op_user_id": "operator-1"
              }
            }
            """)!;

        var evt = Assert.IsType<ChannelCreateMessage>(message.Message);
        Assert.Equal("guild-1", evt.GuildOpenId);
        Assert.Equal("channel-1", evt.ChannelOpenId);
        Assert.Equal("新子频道", evt.Name);
        Assert.Equal(0, evt.ChannelType);
        Assert.Equal(2, evt.SubType);
        Assert.Equal("channel-1", message.Target);
    }

    [Fact]
    public void Guild_member_add_becomes_a_member_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GUILD_MEMBER_ADD",
              "d": {
                "guild_id": "guild-1",
                "nick": "小明",
                "roles": [ "1", "2" ],
                "joined_at": "2026-01-02T00:00:00+08:00",
                "op_user_id": "operator-1",
                "user": { "id": "user-1", "username": "ming", "bot": false }
              }
            }
            """)!;

        var evt = Assert.IsType<GuildMemberAddMessage>(message.Message);
        Assert.Equal("guild-1", evt.GuildOpenId);
        Assert.Equal("user-1", evt.MemberOpenId);
        Assert.Equal("小明", evt.Nick);
        Assert.Equal([ "1", "2" ], evt.Roles);
        Assert.Equal("2026-01-02T00:00:00+08:00", evt.JoinedAt);
        Assert.Equal("operator-1", evt.OperatorOpenId);
        Assert.Equal("operator-1", message.Sender);
    }

    [Fact]
    public void Guild_message_becomes_a_channel_message()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "AT_MESSAGE_CREATE",
              "id": "event-1",
              "d": {
                "id": "msg-1",
                "channel_id": "channel-1",
                "guild_id": "guild-1",
                "content": "<@!bot-1> 你好",
                "timestamp": "2026-01-03T00:00:00+08:00",
                "author": { "id": "user-1", "username": "ming", "bot": false },
                "member": { "nick": "小明", "joined_at": "2026-01-02T00:00:00+08:00", "roles": [] }
              }
            }
            """)!;

        Assert.Equal(MessageSenderType.Guild, message.SenderType);
        Assert.Equal("user-1", message.Sender);
        Assert.Equal("channel-1", message.Target);
        Assert.Equal("msg-1", message.ReplyId);
        Assert.Equal("event-1", message.ReplyEventId);
        Assert.Equal("你好", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void Direct_message_uses_the_guild_user_sender_type()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "DIRECT_MESSAGE_CREATE",
              "d": {
                "id": "msg-2",
                "channel_id": "dm-1",
                "content": "hi",
                "author": { "id": "user-1" }
              }
            }
            """)!;

        Assert.Equal(MessageSenderType.GuildUser, message.SenderType);
        Assert.Equal("dm-1", message.Target);
        Assert.Equal("hi", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void Message_delete_keeps_the_message_id()
    {
        var evt = Assert.IsType<MessageDeleteMessage>(Parse("""
            {
              "op": 0,
              "t": "MESSAGE_DELETE",
              "d": { "id": "msg-1", "channel_id": "channel-1", "guild_id": "guild-1", "op_user_id": "operator-1" }
            }
            """)!.Message);

        Assert.Equal("msg-1", evt.MessageId);
        Assert.Equal("channel-1", evt.ChannelOpenId);
        Assert.Equal("guild-1", evt.GuildOpenId);
        Assert.Equal("operator-1", evt.OperatorOpenId);
    }

    [Fact]
    public void Reaction_add_carries_the_emoji()
    {
        var evt = Assert.IsType<MessageReactionAddMessage>(Parse("""
            {
              "op": 0,
              "t": "MESSAGE_REACTION_ADD",
              "d": {
                "guild_id": "guild-1",
                "channel_id": "channel-1",
                "user_id": "user-1",
                "emoji": { "id": "4", "name": "赞", "type": 1 },
                "target": { "id": "msg-1", "type": 0 }
              }
            }
            """)!.Message);

        Assert.Equal("msg-1", evt.MessageId);
        Assert.Equal("user-1", evt.UserOpenId);
        Assert.Equal("4", evt.EmojiId);
        Assert.Equal("赞", evt.EmojiName);
        Assert.Equal("channel-1", evt.ChannelOpenId);
    }

    [Fact]
    public void Unknown_guild_events_are_passed_through_raw()
    {
        var evt = Assert.IsType<RawEventMessage>(Parse("""
            {
              "op": 0,
              "t": "INTERACTION_CREATE",
              "id": "event-2",
              "d": { "id": "interaction-1", "type": 11 }
            }
            """)!.Message);

        Assert.Equal("INTERACTION_CREATE", evt.Name);
        Assert.Equal("event-2", evt.EventId);
        Assert.Equal("interaction-1", evt.Payload["id"]!.GetValue<string>());
    }

    [Fact]
    public void Unrelated_events_are_still_ignored()
    {
        Assert.Null(Parse("""{"op":0,"t":"SOMETHING_ELSE","d":{}}"""));
    }

    /// <summary>
    /// 解析一条事件
    /// </summary>
    private static ProxyMessage? Parse(string json)
    {
        var envelope = JsonSerializer.Deserialize(json, JsonContext.Default.BaseMessageObj)!;

        return QQEventParser.Parse("qq", Guid.Empty, envelope);
    }
}
