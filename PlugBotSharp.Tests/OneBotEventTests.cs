using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.OneBotLib;
using PlugBotSharp.OneBotProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// OneBot 11 / 12 的通知和请求事件
/// </summary>
public class OneBotEventTests
{
    [Fact]
    public void Group_increase_becomes_a_member_added_event()
    {
        var message = Parse("""
            {
              "time": 1700000000, "self_id": 10000, "post_type": "notice", "notice_type": "group_increase",
              "sub_type": "approve", "group_id": 30000, "operator_id": 20001, "user_id": 20002
            }
            """)!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("30000", message.Target);
        Assert.Equal("20001", message.Sender);

        var evt = Assert.IsType<GroupMemberAddMessage>(message.Message);
        Assert.Equal(EventType.GroupMemberAdd, evt.Event);
        Assert.Equal("30000", evt.GroupOpenId);
        Assert.Equal("20001", evt.OperatorOpenId);
        Assert.Equal("20002", evt.MemberOpenId);
        Assert.Equal(1700000000L, evt.Timestamp);
    }

    [Fact]
    public void Group_decrease_becomes_a_member_removed_event()
    {
        var evt = Assert.IsType<GroupMemberRemoveMessage>(Parse("""
            {
              "time": 1700000001, "post_type": "notice", "notice_type": "group_decrease",
              "sub_type": "kick", "group_id": 30000, "operator_id": 20001, "user_id": 20002
            }
            """)!.Message);

        Assert.Equal(EventType.GroupMemberRemove, evt.Event);
        Assert.Equal("20001", evt.OperatorOpenId);
        Assert.Equal("20002", evt.MemberOpenId);
    }

    [Fact]
    public void Group_admin_and_ban_keep_their_flags()
    {
        var admin = Assert.IsType<GroupAdminMessage>(Parse("""
            {
              "time": 1700000002, "post_type": "notice", "notice_type": "group_admin",
              "sub_type": "set", "group_id": 30000, "user_id": 20002
            }
            """)!.Message);
        var ban = Assert.IsType<GroupBanMessage>(Parse("""
            {
              "time": 1700000003, "post_type": "notice", "notice_type": "group_ban",
              "sub_type": "ban", "group_id": 30000, "operator_id": 20001, "user_id": 20002, "duration": 600
            }
            """)!.Message);

        Assert.True(admin.IsSet);
        Assert.Equal("20002", admin.MemberOpenId);
        Assert.False(ban.Lifted);
        Assert.Equal(600L, ban.Duration);
        Assert.Equal("20001", ban.OperatorOpenId);
    }

    [Fact]
    public void Friend_add_becomes_a_user_event()
    {
        var message = Parse("""
            { "time": 1700000004, "post_type": "notice", "notice_type": "friend_add", "user_id": 20002 }
            """)!;

        Assert.Equal(MessageSenderType.User, message.SenderType);
        Assert.Equal("", message.Target);

        var evt = Assert.IsType<FriendAddMessage>(message.Message);
        Assert.Equal("20002", evt.UserOpenId);
    }

    [Fact]
    public void Recalls_carry_the_message_id()
    {
        var group = Assert.IsType<MessageRecallMessage>(Parse("""
            {
              "time": 1700000005, "post_type": "notice", "notice_type": "group_recall",
              "group_id": 30000, "operator_id": 20001, "user_id": 20002, "message_id": 90001
            }
            """)!.Message);
        var friend = Assert.IsType<MessageRecallMessage>(Parse("""
            { "time": 1700000006, "post_type": "notice", "notice_type": "friend_recall", "user_id": 20002, "message_id": 90002 }
            """)!.Message);

        Assert.Equal("90001", group.MessageId);
        Assert.Equal("30000", group.GroupOpenId);
        Assert.Equal("20001", group.OperatorOpenId);
        Assert.Equal("20002", group.MemberOpenId);
        Assert.Equal("90002", friend.MessageId);
        Assert.Equal("", friend.GroupOpenId);
    }

    [Fact]
    public void Friend_request_keeps_the_flag()
    {
        var message = Parse("""
            {
              "time": 1700000007, "post_type": "request", "request_type": "friend",
              "user_id": 20002, "comment": "hello", "flag": "flag-1"
            }
            """)!;

        Assert.Equal(MessageSenderType.User, message.SenderType);

        var evt = Assert.IsType<FriendRequestMessage>(message.Message);
        Assert.Equal("20002", evt.UserOpenId);
        Assert.Equal("flag-1", evt.RequestId);
        Assert.Equal("hello", evt.VerifyMessage);
    }

    [Fact]
    public void Group_request_becomes_a_join_request()
    {
        var message = Parse("""
            {
              "time": 1700000008, "post_type": "request", "request_type": "group",
              "sub_type": "add", "group_id": 30000, "user_id": 20002, "comment": "让我进群", "flag": "flag-2"
            }
            """)!;

        var evt = Assert.IsType<GroupJoinRequestMessage>(message.Message);
        var request = Assert.IsType<JoinRequestInfo>(evt.JoinRequest);
        Assert.Equal("30000", evt.GroupOpenId);
        Assert.Equal("20002", evt.MemberOpenId);
        Assert.Equal("flag-2", request.RequestId);
        Assert.Equal("add", request.ApplySource);
        Assert.Equal("让我进群", request.VerifyMessage);
    }

    [Fact]
    public void Unmapped_notices_are_passed_through_raw()
    {
        var evt = Assert.IsType<RawEventMessage>(Parse("""
            {
              "time": 1700000009, "post_type": "notice", "notice_type": "notify", "sub_type": "poke",
              "group_id": 30000, "user_id": 20002, "target_id": 10000
            }
            """)!.Message);

        Assert.Equal(EventType.Raw, evt.Event);
        Assert.Equal("notice.notify.poke", evt.Name);
        Assert.Equal(20002, evt.Payload["user_id"]!.GetValue<int>());
    }

    [Fact]
    public void Meta_events_are_ignored()
    {
        Assert.Null(Parse("""
            { "time": 1700000010, "post_type": "meta_event", "meta_event_type": "heartbeat", "interval": 5000 }
            """));
    }

    [Fact]
    public void V12_group_increase_uses_detail_type()
    {
        var message = Parse("""
            {
              "id": "event-2", "time": 1700000011, "type": "notice", "detail_type": "group_increase", "sub_type": "invite",
              "self": { "platform": "qq", "user_id": "10000" },
              "group_id": "30000", "operator_id": "20001", "user_id": "20002"
            }
            """, OneBotVersion.V12)!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("20001", message.Sender);

        var evt = Assert.IsType<GroupMemberAddMessage>(message.Message);
        Assert.Equal("30000", evt.GroupOpenId);
        Assert.Equal("20001", evt.OperatorOpenId);
        Assert.Equal("20002", evt.MemberOpenId);
        Assert.Equal(1700000011L, evt.Timestamp);
    }

    [Fact]
    public void V12_group_request_becomes_a_join_request()
    {
        var evt = Assert.IsType<GroupJoinRequestMessage>(Parse("""
            {
              "time": 1700000012, "type": "request", "detail_type": "group", "sub_type": "invite",
              "self": { "platform": "qq", "user_id": "10000" },
              "group_id": "30000", "user_id": "20002", "comment": "来玩", "flag": "flag-3"
            }
            """, OneBotVersion.V12)!.Message);

        var request = Assert.IsType<JoinRequestInfo>(evt.JoinRequest);
        Assert.Equal("flag-3", request.RequestId);
        Assert.Equal("invite", request.ApplySource);
        Assert.Equal("来玩", request.VerifyMessage);
    }

    [Fact]
    public void V12_ban_and_friend_add_are_understood()
    {
        var ban = Assert.IsType<GroupBanMessage>(Parse("""
            {
              "time": 1700000013, "type": "notice", "detail_type": "group_ban", "sub_type": "lift_ban",
              "self": { "platform": "qq", "user_id": "10000" },
              "group_id": "30000", "operator_id": "20001", "user_id": "20002", "duration": 0
            }
            """, OneBotVersion.V12)!.Message);
        var add = Assert.IsType<FriendAddMessage>(Parse("""
            {
              "time": 1700000014, "type": "notice", "detail_type": "friend_add",
              "self": { "platform": "qq", "user_id": "10000" }, "user_id": "20002"
            }
            """, OneBotVersion.V12)!.Message);

        Assert.True(ban.Lifted);
        Assert.Equal("20002", add.UserOpenId);
    }

    [Fact]
    public void V12_unknown_types_are_ignored()
    {
        Assert.Null(Parse("""
            { "time": 1700000015, "type": "meta_event", "detail_type": "heartbeat", "interval": 5000 }
            """, OneBotVersion.V12));
    }

    /// <summary>
    /// 解析一条事件
    /// </summary>
    private static ProxyMessage? Parse(string json, OneBotVersion version = OneBotVersion.V11)
    {
        return OneBotEvent.Parse("onebot", Guid.Empty, JsonDocument.Parse(json).RootElement, version);
    }
}
