using System.Text;
using System.Text.RegularExpressions;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.DiscordLib;

/// <summary>
/// 通用消息和 Discord 消息之间的转换
/// </summary>
public static partial class DiscordMessage
{
    /// <summary>
    /// Discord 一条消息最多 2000 字符
    /// </summary>
    public const int MaxContentLength = 2000;

    /// <summary>
    /// 事件消息转通用消息，@ 拆成 MentionMessage，附件按图片 / 文件分开
    /// </summary>
    /// <param name="message">事件里的消息</param>
    public static BaseMessage FromEvent(DiscordMessageObj message)
    {
        var parts = new List<BaseMessage>();
        var text = new StringBuilder();
        var content = message.Content ?? "";
        var index = 0;

        foreach (Match match in MentionRegex().Matches(content))
        {
            if (match.Index > index)
            {
                text.Append(content, index, match.Index - index);
            }

            var token = match.Value;

            if (token is "@everyone" or "@here")
            {
                Flush(parts, text);
                parts.Add(new MentionMessage { Everyone = true });
            }
            else if (token.StartsWith("<@&", StringComparison.Ordinal))
            {
                // 角色 @ 没有对应的消息类型，留成文本
                text.Append(token);
            }
            else
            {
                Flush(parts, text);
                parts.Add(new MentionMessage(token.TrimStart('<', '@', '!').TrimEnd('>')));
            }

            index = match.Index + match.Length;
        }

        if (index < content.Length)
        {
            text.Append(content, index, content.Length - index);
        }

        Flush(parts, text);

        foreach (var attachment in message.Attachments ?? [])
        {
            if (string.IsNullOrEmpty(attachment.Url))
            {
                continue;
            }

            parts.Add(attachment.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true
                ? new ImageUrlMessage(attachment.Url, ImageType.Png)
                : new FileUrlMessage(attachment.Url));
        }

        return parts.Count switch
        {
            0 => new TextMessage(""),
            1 => parts[0],
            _ => new ListMessage([.. parts])
        };
    }

    /// <summary>
    /// 通用消息转 Discord 的 content，转不了返回 null
    /// </summary>
    /// <param name="message">通用消息</param>
    public static string? ToDiscord(BaseMessage message)
    {
        var content = message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            MentionMessage mention => mention.Everyone ? "@everyone" : $"<@{mention.UserId}>",
            ListMessage list => string.Join(" ", list.Messages.Select(ToDiscord).Where(x => !string.IsNullOrEmpty(x))),
            _ => null
        };

        if (content is null)
        {
            return null;
        }

        if (content.Length > MaxContentLength)
        {
            LibMain.Logger?.Warn($"消息超过 {MaxContentLength} 字符，已截断");

            content = content[..MaxContentLength];
        }

        return content;
    }

    /// <summary>
    /// 把缓冲的文本加进去
    /// </summary>
    private static void Flush(List<BaseMessage> parts, StringBuilder text)
    {
        if (text.Length == 0)
        {
            return;
        }

        parts.Add(new TextMessage(text.ToString()));
        text.Clear();
    }

    /// <summary>
    /// 匹配用户 @、角色 @、@全体 和 @在线
    /// </summary>
    [GeneratedRegex(@"<@!?\d+>|<@&\d+>|@everyone\b|@here\b")]
    private static partial Regex MentionRegex();
}
