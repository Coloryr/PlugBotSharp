using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.KookLib;
using PlugBotSharp.KookProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// KOOK 消息转换和网关事件
/// </summary>
public class KookTests
{
    [Fact]
    public void Kmarkdown_is_split_into_text_and_mentions()
    {
        var message = KookMessage.FromKMarkdown("(met)123(met) 你好 (met)all(met)");

        var list = Assert.IsType<ListMessage>(message);
        Assert.Equal("123", Assert.IsType<MentionMessage>(list.Messages[0]).UserId);
        Assert.Equal(" 你好 ", Assert.IsType<TextMessage>(list.Messages[1]).Text);
        Assert.True(Assert.IsType<MentionMessage>(list.Messages[2]).Everyone);
    }

    [Fact]
    public void Plain_kmarkdown_without_mention_is_text()
    {
        var message = KookMessage.FromKMarkdown("hello");

        Assert.Equal("hello", Assert.IsType<TextMessage>(message).Text);
    }

    [Fact]
    public void Role_mention_stays_in_the_text()
    {
        var message = KookMessage.FromKMarkdown("(rol)702(rol) 收到");

        var text = Assert.IsType<TextMessage>(message);
        Assert.Equal("@702 收到", text.Text);
    }

    [Fact]
    public void Outgoing_messages_get_the_matching_type()
    {
        Assert.Equal((1, "hi"), KookMessage.ToKook(new TextMessage("hi"))!.Value);
        Assert.Equal((9, "**hi**"), KookMessage.ToKook(new MarkdownMessage("**hi**"))!.Value);
        Assert.Equal((2, "https://example.com/a.png"),
            KookMessage.ToKook(new ImageUrlMessage("https://example.com/a.png", ImageType.Png))!.Value);
        Assert.Equal((10, "{}"), KookMessage.ToKook(new CardMessage { Data = "{}" })!.Value);
        Assert.Null(KookMessage.ToKook(new FaceMessage { Id = "1" }));
    }

    [Fact]
    public void Group_event_becomes_a_group_message()
    {
        var message = KookEvent.Parse("kook", Guid.Empty, Parse("""
            {
              "channel_type": "GROUP",
              "type": 9,
              "target_id": "channel-1",
              "author_id": "user-1",
              "content": "hi",
              "msg_id": "msg-1",
              "extra": { "type": 1, "guild_id": "guild-1", "author": { "id": "user-1", "bot": false } }
            }
            """))!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("user-1", message.Sender);
        Assert.Equal("channel-1", message.Target);
        Assert.Equal("msg-1", message.ReplyId);
        Assert.Equal("hi", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void Person_event_has_no_target()
    {
        var message = KookEvent.Parse("kook", Guid.Empty, Parse("""
            {
              "channel_type": "PERSON",
              "type": 1,
              "author_id": "user-1",
              "content": "hi",
              "msg_id": "msg-2",
              "extra": { "author": { "id": "user-1", "bot": false } }
            }
            """))!;

        Assert.Equal(MessageSenderType.User, message.SenderType);
        Assert.Equal("", message.Target);
    }

    [Fact]
    public void Bot_messages_are_ignored()
    {
        Assert.Null(KookEvent.Parse("kook", Guid.Empty, Parse("""
            { "channel_type": "GROUP", "type": 1, "author_id": "bot", "content": "hi", "extra": { "author": { "id": "bot", "bot": true } } }
            """)));
    }

    [Fact]
    public void System_event_becomes_a_raw_event()
    {
        var message = KookEvent.Parse("kook", Guid.Empty, Parse("""
            {
              "channel_type": "GROUP",
              "type": 255,
              "target_id": "channel-1",
              "author_id": "user-1",
              "msg_id": "msg-3",
              "extra": { "type": "joined_guild", "body": { "user_id": "user-1" } }
            }
            """))!;

        var evt = Assert.IsType<RawEventMessage>(message.Message);
        Assert.Equal("kook.joined_guild", evt.Name);
        Assert.Equal("user-1", evt.Payload["extra"]!["body"]!["user_id"]!.GetValue<string>());
    }

    /// <summary>
    /// 解析一段事件体
    /// </summary>
    private static JsonElement Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);

        return doc.RootElement.Clone();
    }
}
