using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.KookLib;

/// <summary>
/// 通用消息和 KOOK 消息之间的转换
/// </summary>
public static partial class KookMessage
{
    /// <summary>
    /// 直通消息的名字，Payload 是 KookSendObj
    /// </summary>
    public const string SendName = "kook.send";

    /// <summary>
    /// 事件内容转通用消息
    /// </summary>
    /// <param name="type">消息类型</param>
    /// <param name="content">消息内容</param>
    public static BaseMessage FromEvent(int type, string? content)
    {
        var text = content ?? "";

        return type switch
        {
            2 => new ImageUrlMessage(text, GuessImageType(text)),
            3 => new VideoMessage { Url = text },
            4 => new FileUrlMessage(text),
            8 => new RecordMessage { Url = text },
            9 => FromKMarkdown(text),
            10 => new CardMessage { Data = text },
            _ => new TextMessage(text)
        };
    }

    /// <summary>
    /// kmarkdown 拆成文本和 @，方便插件按普通文本处理命令
    /// </summary>
    /// <param name="content">kmarkdown 内容</param>
    public static BaseMessage FromKMarkdown(string content)
    {
        var parts = new List<BaseMessage>();
        var text = new StringBuilder();
        var index = 0;

        foreach (Match match in MentionRegex().Matches(content))
        {
            if (match.Index > index)
            {
                text.Append(content, index, match.Index - index);
            }

            var id = match.Groups["id"].Value;

            if (match.Groups["kind"].Value == "met")
            {
                Flush(parts, text);

                parts.Add(string.Equals(id, "all", StringComparison.OrdinalIgnoreCase)
                    ? new MentionMessage { Everyone = true }
                    : new MentionMessage(id));
            }
            else
            {
                // 身份组的 @ 没有对应的消息类型，留成文本
                text.Append('@').Append(id);
            }

            index = match.Index + match.Length;
        }

        if (index < content.Length)
        {
            text.Append(content, index, content.Length - index);
        }

        Flush(parts, text);

        return parts.Count switch
        {
            0 => new TextMessage(""),
            1 => parts[0],
            _ => new ListMessage([.. parts])
        };
    }

    /// <summary>
    /// 通用消息转 KOOK 的消息类型和内容，转不了返回 null
    /// </summary>
    /// <param name="message">通用消息</param>
    public static (int Type, string Content)? ToKook(BaseMessage message)
    {
        switch (message)
        {
            case TextMessage text:
                return (1, text.Text);
            case MarkdownMessage markdown:
                return (9, markdown.Content);
            case ImageUrlMessage image:
                return (2, image.Url);
            case ImageFileMessage image:
                return (2, image.File);
            case VideoMessage video:
                return (3, video.Url ?? video.File ?? "");
            case FileUrlMessage file:
                return (4, file.Url);
            case RecordMessage record:
                return (8, record.Url ?? record.File ?? "");
            case CardMessage card:
                return (10, card.Data);
            case RawMessage raw when raw.Name == SendName:
                var obj = raw.Payload.Deserialize(KookJsonContext.Default.KookSendObj);

                return obj is null ? null : (obj.Type, obj.Content ?? "");
            default:
                return null;
        }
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

    /// <summary>
    /// 匹配 (met)xxx(met) 和 (rol)xxx(rol)
    /// </summary>
    [GeneratedRegex(@"\((?<kind>met|rol)\)(?<id>.*?)\(\k<kind>\)")]
    private static partial Regex MentionRegex();
}
