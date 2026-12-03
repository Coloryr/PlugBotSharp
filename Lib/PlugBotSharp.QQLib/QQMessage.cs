using System.Text.Json;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.QQLib;

/// <summary>
/// 通用消息和 QQ 消息体之间的转换
/// </summary>
public static class QQMessage
{
    /// <summary>
    /// 直通消息的名字，Payload 是 SendGroupMessageObj 的 JSON
    /// </summary>
    public const string SendName = "qq.send";

    /// <summary>
    /// 转成平台的消息体，转不了返回 null
    /// </summary>
    /// <param name="message">通用消息</param>
    /// <param name="replyId">被动回复的平台消息 id</param>
    /// <param name="replyEventId">被动回复的平台事件 id</param>
    /// <param name="sequence">回复序号</param>
    public static SendGroupMessageObj? From(BaseMessage message, string? replyId = null, string? replyEventId = null, int sequence = 0)
    {
        // 一条 QQ 消息只能有一个 msg_type，List 里取第一个能发的
        var obj = PickContent(message) switch
        {
            TextMessage text => new SendGroupMessageObj
            {
                MsgType = 0,
                Content = text.Text
            },
            MarkdownMessage markdown => new SendGroupMessageObj
            {
                MsgType = 2,
                Markdown = new MessageMarkdownObj { Content = markdown.Content }
            },
            RawMessage raw when raw.Name == SendName => raw.Payload.Deserialize(QQJsonContext.Default.SendGroupMessageObj),
            _ => null
        };

        if (obj is null)
        {
            return null;
        }

        // 内容里带 ReplyMessage 时转成引用回复
        if (FindReplyId(message) is { } quoted)
        {
            obj.MessageReference = new MessageReferenceObj { MessageId = quoted };
        }

        obj.MsgId = replyId;
        obj.EventId = replyEventId;
        obj.MsgSeq = sequence;

        return obj;
    }

    /// <summary>
    /// 取第一条真正能发出去的消息，跳过引用类型
    /// </summary>
    private static BaseMessage? PickContent(BaseMessage message)
    {
        if (message is not ListMessage list)
        {
            return message is ReplyMessage ? null : message;
        }

        foreach (var item in list.Messages)
        {
            if (PickContent(item) is { } picked)
            {
                return picked;
            }
        }

        return null;
    }

    /// <summary>
    /// 转成子频道消息体，只支持文本，引用消息转成 message_reference
    /// </summary>
    /// <param name="message">通用消息</param>
    /// <returns>内容为空且没有引用时返回 null</returns>
    public static SendGuildMessageObj? ToGuild(BaseMessage message)
    {
        var content = PickContent(message) switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            _ => null
        };

        var quoted = FindReplyId(message);

        if (string.IsNullOrEmpty(content) && quoted is null)
        {
            return null;
        }

        return new SendGuildMessageObj
        {
            Content = content,
            MessageReference = quoted is null ? null : new MessageReferenceObj { MessageId = quoted }
        };
    }

    /// <summary>
    /// 找内容里的图片，图片可以和按钮并成一条 markdown 发
    /// </summary>
    /// <param name="message">要发的消息</param>
    /// <returns>没有图片返回 null</returns>
    public static BaseMessage? FindImage(BaseMessage message)
    {
        return message switch
        {
            ImageMessage or ImageFileMessage or ImageUrlMessage => message,
            ListMessage list => list.Messages.Select(FindImage).FirstOrDefault(x => x is not null),
            _ => null
        };
    }

    /// <summary>
    /// 找内容里的键盘，QQ 的键盘挂在 qq.send 的 payload 上
    /// </summary>
    /// <param name="message">要发的消息</param>
    /// <returns>没有键盘返回 null</returns>
    public static KeyboardObj? FindKeyboard(BaseMessage message)
    {
        return message switch
        {
            RawMessage raw when raw.Name == SendName => KeyboardOf(raw),
            ListMessage list => list.Messages.Select(FindKeyboard).FirstOrDefault(x => x is not null),
            _ => null
        };
    }

    /// <summary>
    /// 找内容里的 markdown 文本，内嵌图片时当正文
    /// </summary>
    /// <param name="message">要发的消息</param>
    /// <returns>没有 markdown 返回 null</returns>
    public static string? FindMarkdown(BaseMessage message)
    {
        return message switch
        {
            MarkdownMessage markdown => markdown.Content,
            RawMessage raw when raw.Name == SendName => MarkdownOf(raw),
            ListMessage list => list.Messages.Select(FindMarkdown)
                .FirstOrDefault(x => !string.IsNullOrEmpty(x)),
            _ => null
        };
    }

    /// <summary>
    /// 图片和按钮能不能并成一条：图片走素材管理内嵌进 markdown，按钮挂在同一条消息上
    /// </summary>
    /// <param name="message">要发的消息</param>
    public static bool CanInlineImage(BaseMessage message)
    {
        return FindImage(message) is not null && FindKeyboard(message) is not null;
    }

    /// <summary>
    /// 把图片写成 markdown 图片、按钮挂上，合成一条 msg_type=2 的消息
    /// </summary>
    /// <param name="message">原来的消息，图片和按钮从这里取</param>
    /// <param name="url">图片地址，qqbot-media://image/v1/xxx 或者公网地址</param>
    /// <param name="width">图片宽度，给了就写进 markdown 的尺寸标记</param>
    /// <param name="height">图片高度，给了就写进 markdown 的尺寸标记</param>
    /// <returns>拼不出消息返回 null</returns>
    public static SendGroupMessageObj? WithInlineImage(BaseMessage message, string url,
        int width = 0, int height = 0)
    {
        var keyboard = FindKeyboard(message);

        if (keyboard is null || string.IsNullOrEmpty(url))
        {
            return null;
        }

        // QQ 的 markdown 图片要带尺寸标记才认：![说明 #宽px #高px](地址)
        var alt = width > 0 && height > 0 ? $"图片 #{width}px #{height}px" : "图片";

        return new SendGroupMessageObj
        {
            MsgType = 2,
            Markdown = new MessageMarkdownObj
            {
                // 图片转存失败就别发出去，qqproxy 会退回「图片 + 按钮」两条
                Content = $"![{alt}]({url})",
                ForceVerifyImageResource = true
            },
            Keyboard = keyboard
        };
    }

    /// <summary>
    /// qq.send 里的 keyboard
    /// </summary>
    private static KeyboardObj? KeyboardOf(RawMessage raw)
    {
        try
        {
            return raw.Payload["keyboard"]?.Deserialize(QQJsonContext.Default.KeyboardObj);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// qq.send 里的 markdown 正文
    /// </summary>
    private static string? MarkdownOf(RawMessage raw)
    {
        try
        {
            return raw.Payload["markdown"]?["content"]?.GetValue<string>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// 找内容里的引用消息 id
    /// </summary>
    public static string? FindReplyId(BaseMessage message)
    {
        return message switch
        {
            ReplyMessage reply => string.IsNullOrEmpty(reply.MessageId) ? null : reply.MessageId,
            ListMessage list => list.Messages.Select(FindReplyId).FirstOrDefault(x => x is not null),
            _ => null
        };
    }
}
