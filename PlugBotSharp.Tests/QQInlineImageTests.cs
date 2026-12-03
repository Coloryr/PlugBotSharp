using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.Tests;

/// <summary>
/// 图片和按钮并成一条 markdown：图片走素材管理内嵌，按钮挂同一条消息
/// </summary>
public class QQInlineImageTests
{
    [Fact]
    public void Image_is_found_in_a_list()
    {
        var image = new ImageFileMessage("card.png", ImageType.Png);
        var list = new ListMessage(image, KeyboardPayload("打开仓库", "https://github.com/a/b"));

        Assert.Same(image, QQMessage.FindImage(list));
    }

    [Fact]
    public void Image_is_missing_without_one()
    {
        Assert.Null(QQMessage.FindImage(new TextMessage("hi")));
    }

    [Fact]
    public void Keyboard_is_read_from_the_raw_payload()
    {
        var keyboard = QQMessage.FindKeyboard(KeyboardPayload("打开仓库", "https://github.com/a/b"));

        Assert.NotNull(keyboard);
        Assert.Equal("打开仓库", keyboard!.Content!.Rows[0].Buttons[0].RenderData.Label);
        Assert.Equal("https://github.com/a/b", keyboard.Content.Rows[0].Buttons[0].Action.Data);
    }

    [Fact]
    public void Keyboard_is_missing_in_a_plain_markdown_message()
    {
        Assert.Null(QQMessage.FindKeyboard(new MarkdownMessage("hi")));
    }

    [Fact]
    public void Image_and_keyboard_can_be_merged()
    {
        var message = Mergeable();

        Assert.True(QQMessage.CanInlineImage(message));
    }

    [Fact]
    public void Image_alone_cannot_be_merged()
    {
        Assert.False(QQMessage.CanInlineImage(new ImageFileMessage("card.png", ImageType.Png)));
    }

    [Fact]
    public void Merged_message_is_markdown_with_the_image_only()
    {
        var obj = QQMessage.WithInlineImage(Mergeable(), "qqbot-media://image/v1/abc");

        Assert.NotNull(obj);
        Assert.Equal(2, obj!.MsgType);
        Assert.Equal("![图片](qqbot-media://image/v1/abc)", obj.Markdown!.Content);
        Assert.True(obj.Markdown.ForceVerifyImageResource);
        Assert.Equal("打开仓库", obj.Keyboard!.Content!.Rows[0].Buttons[0].RenderData.Label);
    }

    [Fact]
    public void Merged_message_keeps_the_image_size()
    {
        var obj = QQMessage.WithInlineImage(Mergeable(), "qqbot-media://image/v1/abc", 900, 400);

        Assert.NotNull(obj);
        Assert.Equal("![图片 #900px #400px](qqbot-media://image/v1/abc)", obj!.Markdown!.Content);
    }

    [Fact]
    public void Merged_message_needs_a_keyboard()
    {
        var message = new ListMessage(new ImageFileMessage("card.png", ImageType.Png));

        Assert.Null(QQMessage.WithInlineImage(message, "qqbot-media://image/v1/abc"));
    }

    [Fact]
    public void Merged_message_needs_an_url()
    {
        Assert.Null(QQMessage.WithInlineImage(Mergeable(), ""));
    }

    /// <summary>
    /// 图片 + 带按钮的 markdown，和插件发出来的一样
    /// </summary>
    private static ListMessage Mergeable()
    {
        return new ListMessage(
            new ImageFileMessage("card.png", ImageType.Png),
            KeyboardPayload("@a/b", "https://github.com/a/b"));
    }

    /// <summary>
    /// 造一条 qq.send 的 markdown + 键盘
    /// </summary>
    private static RawMessage KeyboardPayload(string caption, string url)
    {
        var obj = new SendGroupMessageObj
        {
            MsgType = 2,
            Markdown = new MessageMarkdownObj { Content = caption },
            Keyboard = new KeyboardObj
            {
                Content = new KeyboardContentObj
                {
                    Rows =
                    [
                        new RowObj
                        {
                            Buttons =
                            [
                                new ButtonObj
                                {
                                    Id = "1",
                                    RenderData = new RenderDataObj
                                    {
                                        Label = "打开仓库",
                                        VisitedLabel = "打开仓库",
                                        Style = RenderDataStyle.BlueBorder
                                    },
                                    Action = new ActionObj
                                    {
                                        Type = ActionType.JumpHttp,
                                        Permission = new PermissionObj { Type = PermissionType.All },
                                        Data = url
                                    }
                                }
                            ]
                        }
                    ]
                }
            }
        };

        return new RawMessage(QQMessage.SendName,
            JsonSerializer.SerializeToNode(obj, QQJsonContext.Default.SendGroupMessageObj)!);
    }
}
