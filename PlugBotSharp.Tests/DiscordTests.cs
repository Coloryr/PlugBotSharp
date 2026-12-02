using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.DiscordLib;
using PlugBotSharp.DiscordProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// Discord 消息转换和网关事件
/// </summary>
public class DiscordTests
{
    [Fact]
    public void Message_content_is_split_into_mentions_and_text()
    {
        var message = DiscordMessage.FromEvent(new DiscordMessageObj
        {
            Content = "<@123> 你好 @everyone"
        });

        var list = Assert.IsType<ListMessage>(message);
        Assert.Equal("123", Assert.IsType<MentionMessage>(list.Messages[0]).UserId);
        Assert.Equal(" 你好 ", Assert.IsType<TextMessage>(list.Messages[1]).Text);
        Assert.True(Assert.IsType<MentionMessage>(list.Messages[2]).Everyone);
    }

    [Fact]
    public void Role_mention_stays_in_text()
    {
        var message = DiscordMessage.FromEvent(new DiscordMessageObj { Content = "<@&456> 集合" });

        Assert.Equal("<@&456> 集合", Assert.IsType<TextMessage>(message).Text);
    }

    [Fact]
    public void Attachments_become_images_or_files()
    {
        var message = DiscordMessage.FromEvent(new DiscordMessageObj
        {
            Content = "",
            Attachments =
            [
                new DiscordAttachmentObj { Url = "https://cdn.example.com/a.png", ContentType = "image/png" },
                new DiscordAttachmentObj { Url = "https://cdn.example.com/a.txt", ContentType = "text/plain" }
            ]
        });

        var list = Assert.IsType<ListMessage>(message);
        Assert.Equal("https://cdn.example.com/a.png", Assert.IsType<ImageUrlMessage>(list.Messages[0]).Url);
        Assert.Equal("https://cdn.example.com/a.txt", Assert.IsType<FileUrlMessage>(list.Messages[1]).Url);
    }

    [Fact]
    public void Outgoing_messages_become_content()
    {
        Assert.Equal("hi", DiscordMessage.ToDiscord(new TextMessage("hi")));
        Assert.Equal("**hi**", DiscordMessage.ToDiscord(new MarkdownMessage("**hi**")));
        Assert.Equal("<@123>", DiscordMessage.ToDiscord(new MentionMessage("123")));
        Assert.Equal("@everyone", DiscordMessage.ToDiscord(new MentionMessage { Everyone = true }));
        Assert.Equal("a b", DiscordMessage.ToDiscord(new ListMessage(new TextMessage("a"), new MarkdownMessage("b"))));
        Assert.Null(DiscordMessage.ToDiscord(new FaceMessage { Id = "1" }));
    }

    [Fact]
    public void Long_content_is_truncated()
    {
        var content = new string('a', 2500);

        Assert.Equal(2000, DiscordMessage.ToDiscord(new TextMessage(content))!.Length);
    }

    [Fact]
    public void Guild_message_becomes_a_group_message()
    {
        var message = DiscordEvent.Parse("discord", Guid.Empty, "MESSAGE_CREATE", Parse("""
            {
              "id": "msg-1",
              "channel_id": "channel-1",
              "guild_id": "guild-1",
              "content": "hi",
              "author": { "id": "user-1", "username": "tester", "bot": false }
            }
            """))!;

        Assert.Equal(MessageSenderType.Group, message.SenderType);
        Assert.Equal("user-1", message.Sender);
        Assert.Equal("channel-1", message.Target);
        Assert.Equal("msg-1", message.ReplyId);
        Assert.Equal("hi", Assert.IsType<TextMessage>(message.Message).Text);
    }

    [Fact]
    public void Direct_message_has_no_guild()
    {
        var message = DiscordEvent.Parse("discord", Guid.Empty, "MESSAGE_CREATE", Parse("""
            {
              "id": "msg-2",
              "channel_id": "dm-1",
              "content": "hi",
              "author": { "id": "user-1", "bot": false }
            }
            """))!;

        Assert.Equal(MessageSenderType.User, message.SenderType);
        Assert.Equal("dm-1", message.Target);
    }

    [Fact]
    public void Bot_messages_are_ignored()
    {
        Assert.Null(DiscordEvent.Parse("discord", Guid.Empty, "MESSAGE_CREATE", Parse("""
            { "id": "msg-3", "channel_id": "channel-1", "content": "hi", "author": { "id": "bot-1", "bot": true } }
            """)));
    }

    [Fact]
    public void Guild_and_channel_events_become_typed_events()
    {
        var guild = Assert.IsType<GuildCreateMessage>(DiscordEvent.Parse("discord", Guid.Empty, "GUILD_CREATE", Parse("""
            { "id": "guild-1", "name": "测试服", "owner_id": "owner-1", "member_count": 3 }
            """))!.Message);

        var channel = Assert.IsType<ChannelCreateMessage>(DiscordEvent.Parse("discord", Guid.Empty, "CHANNEL_CREATE", Parse("""
            { "id": "channel-1", "guild_id": "guild-1", "name": "闲聊", "type": 0 }
            """))!.Message);

        Assert.Equal("测试服", guild.Name);
        Assert.Equal("owner-1", guild.OwnerOpenId);
        Assert.Equal(3, guild.MemberCount);

        Assert.Equal("channel-1", channel.ChannelOpenId);
        Assert.Equal("guild-1", channel.GuildOpenId);
        Assert.Equal(0, channel.ChannelType);
    }

    [Fact]
    public void Member_and_reaction_events_are_mapped()
    {
        var member = Assert.IsType<GuildMemberAddMessage>(DiscordEvent.Parse("discord", Guid.Empty, "GUILD_MEMBER_ADD", Parse("""
            {
              "guild_id": "guild-1",
              "nick": "小明",
              "roles": [ "1" ],
              "joined_at": "2026-01-01T00:00:00+00:00",
              "user": { "id": "user-1", "username": "ming", "bot": false }
            }
            """))!.Message);

        var reaction = Assert.IsType<MessageReactionAddMessage>(DiscordEvent.Parse("discord", Guid.Empty, "MESSAGE_REACTION_ADD", Parse("""
            {
              "user_id": "user-1",
              "channel_id": "channel-1",
              "guild_id": "guild-1",
              "message_id": "msg-1",
              "emoji": { "id": "123", "name": "👍" }
            }
            """))!.Message);

        Assert.Equal("user-1", member.MemberOpenId);
        Assert.Equal("小明", member.Nick);
        Assert.Equal([ "1" ], member.Roles);

        Assert.Equal("msg-1", reaction.MessageId);
        Assert.Equal("👍", reaction.EmojiName);
    }

    [Fact]
    public void Unknown_events_are_passed_through_raw()
    {
        var evt = Assert.IsType<RawEventMessage>(DiscordEvent.Parse("discord", Guid.Empty, "TYPING_START", Parse("""
            { "channel_id": "channel-1", "user_id": "user-1" }
            """))!.Message);

        Assert.Equal("discord.TYPING_START", evt.Name);
        Assert.Equal("channel-1", evt.Payload["channel_id"]!.GetValue<string>());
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
