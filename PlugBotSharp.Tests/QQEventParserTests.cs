using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// 平台事件解析成通用消息事件
/// </summary>
public class QQEventParserTests
{
    private const string GroupEvent = """
        {
          "op": 0,
          "t": "GROUP_MESSAGE_CREATE",
          "id": "GROUP_MESSAGE_CREATE:test",
          "d": {
            "id": "msg-1",
            "content": " <@REPLIED_USER> zssm",
            "timestamp": "2026-08-05T12:51:27+08:00",
            "group_openid": "GROUP",
            "group_id": "GROUP",
            "author": { "id": "SENDER", "username": "sender", "bot": false, "member_openid": "SENDER" },
            "mentions": [ { "id": "REPLIED_USER", "username": "target", "member_openid": "REPLIED_USER", "scope": "single", "is_you": false } ]
          }
        }
        """;

    private const string C2CEvent = """
        {
          "op": 0,
          "t": "C2C_MESSAGE_CREATE",
          "d": {
            "id": "msg-2",
            "content": "hello",
            "author": { "id": "USER", "user_openid": "USER_OPENID" }
          }
        }
        """;

    [Fact]
    public void Group_message_becomes_a_group_proxy_message()
    {
        var message = Parse(GroupEvent)!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("SENDER", message.Sender);
        Assert.Equal("GROUP", message.Target);
        Assert.Equal("msg-1", message.ReplyId);
        Assert.Equal("zssm", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void C2C_message_becomes_a_user_proxy_message()
    {
        var message = Parse(C2CEvent)!;

        Assert.Equal(MessageSenderType.User, message.SenderType);
        Assert.Equal("USER_OPENID", message.Sender);
        Assert.Equal("", message.Target);
        Assert.Equal("msg-2", message.ReplyId);
        Assert.Equal("hello", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void Message_with_only_an_attachment_becomes_that_attachment()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_AT_MESSAGE_CREATE",
              "d": {
                "id": "msg-3",
                "content": "",
                "group_openid": "GROUP",
                "author": { "id": "SENDER", "member_openid": "SENDER" },
                "attachments": [ { "content_type": "image/png", "url": "https://example.com/a.png" } ]
              }
            }
            """)!;

        var image = Assert.IsType<ImageUrlMessage>(message.Message);
        Assert.Equal(ImageType.Png, image.ImageType);
        Assert.Equal("https://example.com/a.png", image.Url);
    }

    [Fact]
    public void Unknown_events_are_ignored()
    {
        Assert.Null(Parse("""{"op":0,"t":"GROUP_FILE_UPLOAD","d":{}}"""));
    }

    [Fact]
    public void Group_add_robot_becomes_a_bot_added_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_ADD_ROBOT",
              "id": "GROUP_ADD_ROBOT:test",
              "d": {
                "group_openid": "GROUP",
                "op_member_openid": "OPERATOR",
                "timestamp": 1784570534
              }
            }
            """)!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("GROUP", message.Target);
        Assert.Equal("OPERATOR", message.Sender);

        var evt = Assert.IsType<GroupAddRobotMessage>(message.Message);
        Assert.Equal(EventType.GroupAddRobot, evt.Event);
        Assert.Equal(MessageType.Event, evt.Type);
        Assert.Equal("GROUP_ADD_ROBOT:test", evt.EventId);
        Assert.Equal("GROUP", evt.GroupOpenId);
        Assert.Equal("OPERATOR", evt.OperatorOpenId);
        Assert.Equal(1784570534L, evt.Timestamp);
    }

    [Fact]
    public void Group_del_robot_becomes_a_bot_removed_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_DEL_ROBOT",
              "d": { "group_openid": "GROUP", "op_member_openid": "OPERATOR", "timestamp": 1784570535 }
            }
            """)!;

        var evt = Assert.IsType<GroupDelRobotMessage>(message.Message);
        Assert.Equal(EventType.GroupDelRobot, evt.Event);
        Assert.Equal("OPERATOR", evt.OperatorOpenId);
        Assert.Equal(1784570535L, evt.Timestamp);
    }

    [Fact]
    public void Group_events_carry_the_event_id_for_a_passive_reply()
    {
        var added = Parse("""
            {
              "op": 0,
              "t": "GROUP_ADD_ROBOT",
              "id": "GROUP_ADD_ROBOT:test",
              "d": { "group_openid": "GROUP", "op_member_openid": "OPERATOR", "timestamp": 1784570534 }
            }
            """)!;
        var removed = Parse("""
            {
              "op": 0,
              "t": "GROUP_DEL_ROBOT",
              "id": "GROUP_DEL_ROBOT:test",
              "d": { "group_openid": "GROUP", "op_member_openid": "OPERATOR", "timestamp": 1784570535 }
            }
            """)!;

        // 回复进群这类事件用 event_id，算被动回复，不占主动消息额度
        Assert.Null(added.ReplyId);
        Assert.Equal("GROUP_ADD_ROBOT:test", added.ReplyEventId);
        Assert.Equal("GROUP_DEL_ROBOT:test", removed.ReplyEventId);
    }

    [Fact]
    public void Member_events_have_no_passive_reply_id()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_MEMBER_ADD",
              "id": "GROUP_MEMBER_ADD:test",
              "d": { "group_openid": "GROUP", "member_openid": "MEMBER", "timestamp": 1784276757 }
            }
            """)!;

        // 平台不支持被动回复成员变动，回复只能走主动消息
        Assert.Null(message.ReplyEventId);
    }

    [Fact]
    public void Friend_events_carry_the_event_id_for_a_passive_reply()
    {
        var added = Parse("""
            {
              "op": 0,
              "t": "FRIEND_ADD",
              "id": "FRIEND_ADD:test",
              "d": { "openid": "USER", "timestamp": 1784570523 }
            }
            """)!;

        Assert.Equal("FRIEND_ADD:test", added.ReplyEventId);
    }

    [Fact]
    public void Group_message_switch_events_become_receive_and_reject_events()
    {
        var on = Assert.IsType<GroupMsgReceiveMessage>(Parse("""
            {
              "op": 0,
              "t": "GROUP_MSG_RECEIVE",
              "d": { "group_openid": "GROUP", "op_member_openid": "ADMIN", "timestamp": 1784276800 }
            }
            """)!.Message);
        var off = Assert.IsType<GroupMsgRejectMessage>(Parse("""
            {
              "op": 0,
              "t": "GROUP_MSG_REJECT",
              "d": { "group_openid": "GROUP", "op_member_openid": "ADMIN", "timestamp": 1784276810 }
            }
            """)!.Message);

        Assert.Equal("ADMIN", on.OperatorOpenId);
        Assert.Equal("ADMIN", off.OperatorOpenId);
        Assert.Equal(EventType.GroupMsgReceive, on.Event);
        Assert.Equal(EventType.GroupMsgReject, off.Event);
    }

    [Fact]
    public void Group_member_add_becomes_a_member_added_event()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_MEMBER_ADD",
              "d": {
                "group_openid": "GROUP",
                "member_openid": "MEMBER",
                "union_group_openid": "UNION_GROUP",
                "timestamp": 1784276757
              }
            }
            """)!;

        Assert.Equal("MEMBER", message.Sender);

        var evt = Assert.IsType<GroupMemberAddMessage>(message.Message);
        Assert.Equal(EventType.GroupMemberAdd, evt.Event);
        Assert.Equal("MEMBER", evt.MemberOpenId);
        Assert.Equal("", evt.OperatorOpenId);
        Assert.Equal("UNION_GROUP", evt.UnionGroupOpenId);
    }

    [Fact]
    public void Group_member_remove_keeps_the_user_openid()
    {
        var evt = Assert.IsType<GroupMemberRemoveMessage>(Parse("""
            {
              "op": 0,
              "t": "GROUP_MEMBER_REMOVE",
              "d": {
                "group_openid": "GROUP",
                "member_openid": "MEMBER",
                "user_openid": "USER",
                "timestamp": 1784276759
              }
            }
            """)!.Message);

        Assert.Equal(EventType.GroupMemberRemove, evt.Event);
        Assert.Equal("MEMBER", evt.MemberOpenId);
        Assert.Equal("USER", evt.UserOpenId);
    }

    [Fact]
    public void Group_join_request_carries_the_application()
    {
        var message = Parse("""
            {
              "op": 0,
              "t": "GROUP_JOIN_REQUEST",
              "d": {
                "group_openid": "GROUP",
                "join_request_id": "REQUEST",
                "member_openid": "MEMBER",
                "username": "nick",
                "apply_at": "2026-08-05T16:21:40+08:00",
                "apply_source": "invited",
                "invited_by": "INVITER",
                "bot": false,
                "risk_tips": "",
                "verify_info": { "method": "verify_message", "verify_message": "hello" }
              }
            }
            """)!;

        Assert.Equal("MEMBER", message.Sender);

        var evt = Assert.IsType<GroupJoinRequestMessage>(message.Message);
        var request = Assert.IsType<JoinRequestInfo>(evt.JoinRequest);
        Assert.Equal(EventType.GroupJoinRequest, evt.Event);
        Assert.Equal("MEMBER", evt.MemberOpenId);
        Assert.Equal("REQUEST", request.RequestId);
        Assert.Equal("nick", request.UserName);
        Assert.Equal("invited", request.ApplySource);
        Assert.Equal("INVITER", request.InvitedBy);
        Assert.Equal("verify_message", request.VerifyMethod);
        Assert.Equal("hello", request.VerifyMessage);
        Assert.Equal(new DateTimeOffset(2026, 8, 5, 16, 21, 40, TimeSpan.FromHours(8)), request.ApplyTime);
    }

    [Fact]
    public void Friend_events_become_user_events()
    {
        var add = Parse("""
            {
              "op": 0,
              "t": "FRIEND_ADD",
              "d": {
                "openid": "USER",
                "timestamp": 1784570523,
                "scene": 1001,
                "scene_param": "from-search",
                "short_code": "short-1",
                "author": { "union_openid": "UNION" }
              }
            }
            """)!;
        var del = Parse("""
            {
              "op": 0,
              "t": "FRIEND_DEL",
              "d": { "openid": "USER", "timestamp": 1784570524 }
            }
            """)!;

        Assert.Equal(MessageSenderType.User, add.SenderType);
        Assert.Equal("USER", add.Sender);
        Assert.Equal("", add.Target);

        var added = Assert.IsType<FriendAddMessage>(add.Message);
        Assert.Equal(1001, added.Scene);
        Assert.Equal("from-search", added.SceneParam);
        Assert.Equal("short-1", added.ShortCode);
        Assert.Equal("UNION", added.UnionOpenId);

        var deleted = Assert.IsType<FriendDeleteMessage>(del.Message);
        Assert.Equal(EventType.FriendDelete, deleted.Event);
        Assert.Equal("USER", deleted.UserOpenId);
    }

    [Fact]
    public void Friend_message_switch_events_are_parsed()
    {
        var on = Assert.IsType<FriendMsgReceiveMessage>(Parse("""
            { "op": 0, "t": "C2C_MSG_RECEIVE", "d": { "openid": "USER", "timestamp": 1784570617 } }
            """)!.Message);
        var off = Assert.IsType<FriendMsgRejectMessage>(Parse("""
            { "op": 0, "t": "C2C_MSG_REJECT", "d": { "openid": "USER", "timestamp": 1784570599 } }
            """)!.Message);

        Assert.Equal(EventType.FriendMsgReceive, on.Event);
        Assert.Equal(EventType.FriendMsgReject, off.Event);
        Assert.Equal(1784570617L, on.Timestamp);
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
