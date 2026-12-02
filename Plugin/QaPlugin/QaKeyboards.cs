using System.Text.Json;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace QaPlugin;

/// <summary>
/// 把按钮矩阵拼成 QQ 的内嵌键盘，以及给不支持键盘的平台用的文字列表
/// </summary>
public static class QaKeyboards
{
    /// <summary>
    /// 拼键盘：按配置好的行来，每行几个按钮完全照配置，最多 5 行、每行最多 5 个
    /// </summary>
    /// <param name="matrix">矩阵配置</param>
    /// <param name="withHead">给按钮命令补全局指令头</param>
    /// <param name="enter">单聊里点了直接发送</param>
    /// <returns>键盘</returns>
    public static KeyboardObj Build(QaMatrix matrix, Func<string, string> withHead, bool enter)
    {
        var rows = new List<RowObj>();
        var id = 1;

        foreach (var row in matrix.Rows.Take(QaStore.MaxRows))
        {
            var buttons = row
                .Take(QaStore.MaxButtonsPerRow)
                .Select(button => CreateButton(button, withHead(button.Command), id++, enter))
                .ToList();

            if (buttons.Count > 0)
            {
                rows.Add(new RowObj { Buttons = buttons });
            }
        }

        return new KeyboardObj
        {
            Content = new KeyboardContentObj { Rows = rows }
        };
    }

    /// <summary>
    /// 把正文和键盘拼成 QQProxy 认的直通消息（键盘只能跟着 markdown 发）
    /// </summary>
    /// <param name="markdown">正文</param>
    /// <param name="keyboard">键盘</param>
    /// <returns>直通消息</returns>
    public static RawMessage Payload(string markdown, KeyboardObj keyboard)
    {
        var obj = new SendGroupMessageObj
        {
            MsgType = 2,
            Markdown = new MessageMarkdownObj { Content = markdown },
            Keyboard = keyboard
        };

        var node = JsonSerializer.SerializeToNode(obj, QQJsonContext.Default.SendGroupMessageObj)!;

        return new RawMessage(QQMessage.SendName, node);
    }

    /// <summary>
    /// 不支持键盘时，把按钮摊成文字
    /// </summary>
    /// <param name="matrix">矩阵配置</param>
    /// <param name="withHead">给按钮命令补全局指令头</param>
    /// <returns>多行文本</returns>
    public static string ButtonList(QaMatrix matrix, Func<string, string> withHead)
    {
        var lines = new List<string> { "按钮：" };

        foreach (var row in matrix.Rows)
        {
            lines.Add("· " + string.Join("  ", row.Select(button => $"{button.Label} → {withHead(button.Command)}")));
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// 拼一个指令按钮
    /// </summary>
    private static ButtonObj CreateButton(QaMatrixButton button, string command, int id, bool enter)
    {
        var label = ClampLabel(button.Label);

        return new ButtonObj
        {
            Id = id.ToString(),
            RenderData = new RenderDataObj
            {
                Label = label,
                VisitedLabel = label,
                Style = RenderDataStyle.BlueBorder
            },
            Action = button.Action == QaButtonAction.Url
                ? new ActionObj
                {
                    // 打开网页：type = 0，data 就是网址，权限同样可以配
                    Type = ActionType.JumpHttp,
                    Permission = CreatePermission(button),
                    Data = command,
                    UnsupportTips = "请升级客户端"
                }
                : new ActionObj
                {
                    // 发指令：type = 2，权限按配置给，不写权限 QQ 会提示「无权限操作」
                    Type = ActionType.Command,
                    Permission = CreatePermission(button),
                    Data = command,
                    Enter = enter,
                    Reply = false,
                    UnsupportTips = "请升级客户端"
                }
        };
    }

    /// <summary>
    /// 按配置映射 QQ 的按钮权限
    /// </summary>
    private static PermissionObj CreatePermission(QaMatrixButton button)
    {
        return button.Permission switch
        {
            QaButtonPermission.Admin => new PermissionObj
            {
                Type = PermissionType.Admin,
                SpecifyUserIds = [],
                SpecifyRoleIds = []
            },
            QaButtonPermission.Users => new PermissionObj
            {
                Type = PermissionType.User,
                SpecifyUserIds = [.. button.Users],
                SpecifyRoleIds = []
            },
            _ => new PermissionObj
            {
                Type = PermissionType.All,
                SpecifyUserIds = [],
                SpecifyRoleIds = []
            }
        };
    }

    /// <summary>
    /// 按钮文字截到 10 个字
    /// </summary>
    /// <param name="label">原始文字</param>
    /// <returns>截断后的文字</returns>
    private static string ClampLabel(string label)
    {
        var text = (label ?? "").Trim();
        var runes = text.EnumerateRunes().ToArray();

        if (runes.Length <= QaStore.MaxLabelLength)
        {
            return text;
        }

        var builder = new System.Text.StringBuilder();

        foreach (var rune in runes.Take(QaStore.MaxLabelLength - 1))
        {
            builder.Append(rune);
        }

        return builder.Append('…').ToString();
    }
}