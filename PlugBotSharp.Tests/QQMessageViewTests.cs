using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;
using PlugBotSharp.QQProxy;

namespace PlugBotSharp.Tests;

public class QQMessageViewTests
{
    [Fact]
    public void Text_content_is_escaped()
    {
        var payload = JsonNode.Parse("""
            { "msg_type": 0, "content": "<script>alert(1)</script>" }
            """)!;

        var html = QQMessageView.Render(new RawMessage(QQMessage.SendName, payload));

        Assert.NotNull(html);
        Assert.Contains("raw-qq", html);
        Assert.Contains("文本", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void Markdown_and_keyboard_are_rendered()
    {
        var payload = JsonNode.Parse("""
            {
              "msg_type": 2,
              "markdown": { "content": "# 标题" },
              "keyboard": {
                "content": {
                  "rows": [
                    { "buttons": [ { "render_data": { "label": "点我" } } ] }
                  ]
                }
              }
            }
            """)!;

        var html = QQMessageView.Render(new RawMessage(QQMessage.SendName, payload));

        Assert.NotNull(html);
        Assert.Contains("Markdown", html);
        Assert.Contains("点我", html);
        Assert.Contains("raw-json", html);
    }

    [Fact]
    public void Other_raw_name_returns_null()
    {
        var payload = JsonNode.Parse("{}")!;

        Assert.Null(QQMessageView.Render(new RawMessage("other.send", payload)));
    }
}
