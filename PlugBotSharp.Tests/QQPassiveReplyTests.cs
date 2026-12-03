using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// 回复带哪个 id：消息用 msg_id，事件用 event_id，都没有就只能主动发
/// </summary>
public class QQPassiveReplyTests
{
    [Fact]
    public void Message_id_wins_when_both_are_present()
    {
        var (id, fromEvent) = ProxyInstance.PassiveTarget(Context("msg-1", "event-1"));

        Assert.Equal("msg-1", id);
        Assert.False(fromEvent);
    }

    [Fact]
    public void Event_id_is_used_when_the_message_has_no_id()
    {
        var (id, fromEvent) = ProxyInstance.PassiveTarget(Context(null, "event-1"));

        Assert.Equal("event-1", id);
        Assert.True(fromEvent);
    }

    [Fact]
    public void Without_any_id_the_reply_cannot_be_passive()
    {
        var (id, fromEvent) = ProxyInstance.PassiveTarget(Context(null, null));

        Assert.Null(id);
        Assert.False(fromEvent);
    }

    [Fact]
    public void Empty_ids_count_as_missing()
    {
        var (id, fromEvent) = ProxyInstance.PassiveTarget(Context("", ""));

        Assert.Null(id);
        Assert.False(fromEvent);
    }

    /// <summary>
    /// 造一条带回复 id 的上报消息
    /// </summary>
    private static ProxyMessage Context(string? replyId, string? replyEventId)
    {
        return new ProxyMessage
        {
            Id = "qq",
            Uuid = Guid.Empty,
            SenderType = MessageSenderType.Group,
            Sender = "OPERATOR",
            Target = "GROUP",
            ReplyId = replyId,
            ReplyEventId = replyEventId,
            Message = new GroupAddRobotMessage { GroupOpenId = "GROUP", EventId = "event-1" }
        };
    }
}
