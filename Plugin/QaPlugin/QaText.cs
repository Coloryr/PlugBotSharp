using PlugBotSharp.Api.Messages;

namespace QaPlugin;

/// <summary>
/// 消息文本处理
/// </summary>
public static class QaText
{
    /// <summary>
    /// 把一条消息摊成文本：@ 和图片不算内容，列表递归拼起来
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>纯文本</returns>
    public static string Extract(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(Extract)),
            _ => ""
        };
    }
}
