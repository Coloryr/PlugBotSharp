using System.Net;
using System.Text;
using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.QQProxy;

/// <summary>
/// 把 QQ 的 RawMessage 渲染成 html，调试面板里当控件显示
/// </summary>
internal static class QQMessageView
{
    /// <summary>
    /// 原始 JSON 最多显示这么多字符，超了截断
    /// </summary>
    private const int MaxJson = 6000;

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    /// <summary>
    /// 渲染，不是 qq.send 时返回 null
    /// </summary>
    public static string? Render(RawMessage message)
    {
        if (!string.Equals(message.Name, QQMessage.SendName, StringComparison.Ordinal))
        {
            return null;
        }

        SendGroupMessageObj? obj = null;

        try
        {
            obj = message.Payload.Deserialize(QQJsonContext.Default.SendGroupMessageObj);
        }
        catch (JsonException)
        {
            // 结构不对时只显示原始 JSON
        }

        var sb = new StringBuilder();

        sb.Append("<div class=\"raw-qq\">");
        sb.Append("<div class=\"raw-qq-head\"><span class=\"raw-qq-badge\">QQ</span>");
        sb.Append("<span class=\"raw-qq-type\">").Append(obj is null ? "原始 JSON" : TypeName(obj.MsgType)).Append("</span>");

        if (obj is not null && !string.IsNullOrEmpty(obj.MsgId))
        {
            sb.Append("<span class=\"raw-qq-seq\">msg_seq ").Append(obj.MsgSeq).Append("</span>");
        }

        sb.Append("</div>");

        if (obj is not null)
        {
            AppendBody(sb, obj);
        }

        sb.Append("<details class=\"raw-json\"><summary>原始 JSON</summary><pre>")
            .Append(WebUtility.HtmlEncode(PrettyJson(message.Payload)))
            .Append("</pre></details>");
        sb.Append("</div>");

        return sb.ToString();
    }

    /// <summary>
    /// 按消息类型渲染正文
    /// </summary>
    private static void AppendBody(StringBuilder sb, SendGroupMessageObj obj)
    {
        if (obj.MessageReference is { } reference)
        {
            sb.Append("<div class=\"raw-qq-ref\">引用消息 <code>")
                .Append(WebUtility.HtmlEncode(reference.MessageId))
                .Append("</code></div>");
        }

        if (!string.IsNullOrEmpty(obj.Content))
        {
            sb.Append("<div class=\"raw-qq-text\">")
                .Append(WebUtility.HtmlEncode(obj.Content))
                .Append("</div>");
        }

        if (obj.Markdown is { Content: { Length: > 0 } markdown })
        {
            sb.Append("<pre class=\"raw-qq-markdown\">")
                .Append(WebUtility.HtmlEncode(markdown))
                .Append("</pre>");
        }

        if (obj.Card is { Content: { } card })
        {
            sb.Append("<div class=\"raw-qq-card\">");

            if (!string.IsNullOrEmpty(card.PicUrl))
            {
                sb.Append("<img class=\"raw-qq-cover\" src=\"")
                    .Append(WebUtility.HtmlEncode(card.PicUrl))
                    .Append("\" alt=\"\" />");
            }

            sb.Append("<div class=\"raw-qq-card-body\">");
            sb.Append("<div class=\"raw-qq-card-title\">")
                .Append(WebUtility.HtmlEncode(card.Title ?? ""))
                .Append("</div>");

            if (!string.IsNullOrEmpty(card.Description))
            {
                sb.Append("<div class=\"raw-qq-card-desc\">")
                    .Append(WebUtility.HtmlEncode(card.Description))
                    .Append("</div>");
            }

            if (!string.IsNullOrEmpty(card.Url))
            {
                sb.Append("<div class=\"raw-qq-card-url\">")
                    .Append(WebUtility.HtmlEncode(card.Url))
                    .Append("</div>");
            }

            sb.Append("</div></div>");
        }

        if (obj.Media is { FileInfo.Length: > 0 } media)
        {
            sb.Append("<div class=\"raw-qq-media\">富媒体 <code>")
                .Append(WebUtility.HtmlEncode(Shorten(media.FileInfo, 64)))
                .Append("</code></div>");
        }

        if (obj.Keyboard is { } keyboard)
        {
            AppendKeyboard(sb, keyboard);
        }
    }

    /// <summary>
    /// 键盘按钮按行排成小标签
    /// </summary>
    private static void AppendKeyboard(StringBuilder sb, KeyboardObj keyboard)
    {
        sb.Append("<div class=\"raw-qq-keyboard\">");

        if (!string.IsNullOrEmpty(keyboard.Id))
        {
            sb.Append("<span class=\"raw-qq-key\">模板 ")
                .Append(WebUtility.HtmlEncode(keyboard.Id))
                .Append("</span>");
        }

        if (keyboard.Content?.Rows is { } rows)
        {
            foreach (var row in rows)
            {
                if (row.Buttons is not { Count: > 0 } buttons)
                {
                    continue;
                }

                sb.Append("<div class=\"raw-qq-row\">");

                foreach (var button in buttons)
                {
                    var label = button.RenderData?.Label;

                    if (string.IsNullOrEmpty(label))
                    {
                        continue;
                    }

                    sb.Append("<span class=\"raw-qq-key\">")
                        .Append(WebUtility.HtmlEncode(label))
                        .Append("</span>");
                }

                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
    }

    /// <summary>
    /// 把 payload 转成缩进的 JSON，太长就截断
    /// </summary>
    private static string PrettyJson(System.Text.Json.Nodes.JsonNode payload)
    {
        try
        {
            return Shorten(payload.ToJsonString(Pretty), MaxJson);
        }
        catch (Exception)
        {
            return Shorten(payload.ToJsonString(), MaxJson);
        }
    }

    /// <summary>
    /// 截断超长文本
    /// </summary>
    private static string Shorten(string value, int max)
    {
        return value.Length <= max ? value : value[..max] + "…";
    }

    /// <summary>
    /// 消息类型名称
    /// </summary>
    private static string TypeName(int type)
    {
        return type switch
        {
            0 => "文本",
            2 => "Markdown",
            3 => "图文卡片",
            7 => "富媒体",
            _ => "类型 " + type
        };
    }
}
