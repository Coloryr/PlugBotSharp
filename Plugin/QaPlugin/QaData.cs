using System.Text.Json;
using System.Text.Json.Serialization;

namespace QaPlugin;

/// <summary>
/// 回复内容的类型
/// </summary>
public enum QaContentKind
{
    /// <summary>
    /// 文本
    /// </summary>
    Text,
    /// <summary>
    /// 图片：http(s) 地址，或者相对 Configs/qa 的路径
    /// </summary>
    Image
}

/// <summary>
/// 一条问答：命令 -&gt; 文本或图片
/// </summary>
public sealed class QaAnswer
{
    /// <summary>
    /// 触发命令
    /// </summary>
    public string Command { get; set; } = "";

    /// <summary>
    /// 回复内容的类型
    /// </summary>
    public QaContentKind Kind { get; set; } = QaContentKind.Text;

    /// <summary>
    /// 回复内容：文本，或者图片地址
    /// </summary>
    public string Content { get; set; } = "";
}

/// <summary>
/// 按钮点下去干什么
/// </summary>
public enum QaButtonAction
{
    /// <summary>
    /// 发指令（action.type = 2）
    /// </summary>
    Command,
    /// <summary>
    /// 打开网页（action.type = 0）
    /// </summary>
    Url
}

/// <summary>
/// 按钮的点击权限，对应 QQ 的 action.permission.type
/// </summary>
public enum QaButtonPermission
{
    /// <summary>
    /// 所有人（type = 2）
    /// </summary>
    All,
    /// <summary>
    /// 管理员（type = 1）
    /// </summary>
    Admin,
    /// <summary>
    /// 指定用户（type = 0，要填 openid）
    /// </summary>
    Users
}

/// <summary>
/// 矩阵里的一个按钮
/// </summary>
public sealed class QaMatrixButton
{
    /// <summary>
    /// 按钮文字，QQ 最多 10 个字
    /// </summary>
    public string Label { get; set; } = "";

    /// <summary>
    /// 点了之后发送的命令，动作是「打开网页」时这里存网址
    /// </summary>
    public string Command { get; set; } = "";

    /// <summary>
    /// 点下去是发指令还是打开网页，默认发指令
    /// </summary>
    public QaButtonAction Action { get; set; } = QaButtonAction.Command;

    /// <summary>
    /// 谁能点这个按钮，默认所有人
    /// </summary>
    public QaButtonPermission Permission { get; set; } = QaButtonPermission.All;

    /// <summary>
    /// 指定用户模式下有权限的 openid
    /// </summary>
    public List<string> Users { get; set; } = [];
}

/// <summary>
/// 一个按钮矩阵：命令 -&gt; 一段内容 + 若干行按钮，每行几个由配置自己决定
/// </summary>
public sealed class QaMatrix
{
    /// <summary>
    /// 触发命令
    /// </summary>
    public string Command { get; set; } = "";

    /// <summary>
    /// 和键盘一起发的内容类型
    /// </summary>
    public QaContentKind Kind { get; set; } = QaContentKind.Text;

    /// <summary>
    /// 和键盘一起发的内容
    /// </summary>
    public string Content { get; set; } = "";

    /// <summary>
    /// 按钮行，每行的按钮数可以不一样，最多 5 行、每行最多 5 个
    /// </summary>
    public List<List<QaMatrixButton>> Rows { get; set; } = [];

    /// <summary>
    /// 老格式的按钮列表，只在读旧配置时用，不再写出去
    /// </summary>
    [JsonPropertyName("buttons")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<QaMatrixButton>? LegacyButtons { get; set; }

    /// <summary>
    /// 老格式的每行按钮数，只在读旧配置时用，不再写出去
    /// </summary>
    [JsonPropertyName("columns")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyColumns { get; set; }
}

/// <summary>
/// 问答和矩阵的存取、校验。两个面板各自管一个 json
/// </summary>
public static class QaStore
{
    /// <summary>
    /// QQ 键盘每行最多几个按钮
    /// </summary>
    public const int MaxButtonsPerRow = 5;

    /// <summary>
    /// QQ 键盘最多几行
    /// </summary>
    public const int MaxRows = 5;

    /// <summary>
    /// 按钮文字最多几个字
    /// </summary>
    public const int MaxLabelLength = 10;

    /// <summary>
    /// 落盘用的 json 选项：camelCase、枚举写成 text / image
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    /// <summary>
    /// 读一个列表，文件不存在或者坏了都返回空列表
    /// </summary>
    /// <typeparam name="T">元素类型</typeparam>
    /// <param name="file">文件路径</param>
    /// <param name="warn">出错时的日志</param>
    /// <returns>读到的列表</returns>
    public static List<T> Load<T>(string file, Action<string>? warn = null)
    {
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<T>>(File.ReadAllText(file), Options) ?? [];
        }
        catch (Exception e)
        {
            warn?.Invoke($"读取 {Path.GetFileName(file)} 失败：{e.Message}");

            return [];
        }
    }

    /// <summary>
    /// 写一个列表
    /// </summary>
    /// <typeparam name="T">元素类型</typeparam>
    /// <param name="file">文件路径</param>
    /// <param name="items">要写的列表</param>
    public static void Save<T>(string file, List<T> items)
    {
        var directory = Path.GetDirectoryName(file);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(file, JsonSerializer.Serialize(items, Options));
    }

    /// <summary>
    /// 校验问答：空命令、空内容、重复命令都丢掉
    /// </summary>
    /// <param name="source">面板提交的列表</param>
    /// <returns>是否成功、提示、清理后的列表</returns>
    public static (bool Ok, string Message, List<QaAnswer> Items) NormalizeAnswers(IEnumerable<QaAnswer>? source)
    {
        var result = new List<QaAnswer>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dropped = 0;

        foreach (var item in source ?? [])
        {
            var command = (item.Command ?? "").Trim();
            var content = (item.Content ?? "").Trim();

            if (command.Length == 0 || content.Length == 0 || !used.Add(command))
            {
                dropped++;

                continue;
            }

            result.Add(new QaAnswer
            {
                Command = command,
                Kind = item.Kind,
                Content = content
            });
        }

        var message = dropped == 0 ? "" : $"已忽略 {dropped} 条空命令、空内容或重复命令";

        return (true, message, result);
    }

    /// <summary>
    /// 校验矩阵：空命令、空内容、没有按钮的丢掉；超过 5 行、某行超过 5 个直接报错
    /// </summary>
    /// <param name="source">面板提交的列表</param>
    /// <returns>是否成功、提示、清理后的列表</returns>
    public static (bool Ok, string Message, List<QaMatrix> Items) NormalizeMatrices(IEnumerable<QaMatrix>? source)
    {
        var result = new List<QaMatrix>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        var dropped = 0;

        foreach (var item in source ?? [])
        {
            var command = (item.Command ?? "").Trim();
            var content = (item.Content ?? "").Trim();
            var rows = CleanRows(item);

            if (command.Length == 0 || content.Length == 0 || rows.Count == 0 || !used.Add(command))
            {
                dropped++;

                continue;
            }

            if (rows.Count > MaxRows)
            {
                errors.Add($"「{command}」有 {rows.Count} 行，最多 {MaxRows} 行");

                continue;
            }

            var overflow = -1;

            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Count > MaxButtonsPerRow)
                {
                    overflow = i;

                    break;
                }
            }

            if (overflow >= 0)
            {
                errors.Add($"「{command}」第 {overflow + 1} 行有 {rows[overflow].Count} 个按钮，最多 {MaxButtonsPerRow} 个");

                continue;
            }

            var missingUsers = (Row: -1, Button: default(QaMatrixButton));

            for (var i = 0; i < rows.Count && missingUsers.Button is null; i++)
            {
                foreach (var button in rows[i])
                {
                    if (button.Permission == QaButtonPermission.Users && button.Users.Count == 0)
                    {
                        missingUsers = (i, button);

                        break;
                    }
                }
            }

            if (missingUsers.Button is not null)
            {
                errors.Add(
                    $"「{command}」第 {missingUsers.Row + 1} 行按钮「{missingUsers.Button.Label}」选了指定用户，但没有填用户 id");

                continue;
            }

            result.Add(new QaMatrix
            {
                Command = command,
                Kind = item.Kind,
                Content = content,
                Rows = rows
            });
        }

        if (errors.Count > 0)
        {
            return (false, string.Join("；", errors), result);
        }

        var message = dropped == 0 ? "" : $"已忽略 {dropped} 条空命令、空内容或重复矩阵";

        return (true, message, result);
    }

    /// <summary>
    /// 整理按钮行：去掉空行、空按钮；老格式的 buttons + columns 按列数切行
    /// </summary>
    private static List<List<QaMatrixButton>> CleanRows(QaMatrix item)
    {
        var rows = new List<List<QaMatrixButton>>();

        if (item.Rows is { Count: > 0 })
        {
            foreach (var row in item.Rows)
            {
                var buttons = CleanButtons(row);

                if (buttons.Count > 0)
                {
                    rows.Add(buttons);
                }
            }

            return rows;
        }

        var legacy = CleanButtons(item.LegacyButtons);

        if (legacy.Count == 0)
        {
            return rows;
        }

        var size = Math.Clamp(item.LegacyColumns ?? 3, 1, MaxButtonsPerRow);

        foreach (var chunk in legacy.Chunk(size))
        {
            rows.Add([.. chunk]);
        }

        return rows;
    }

    /// <summary>
    /// 去掉空按钮，顺便整理权限和指定用户
    /// </summary>
    private static List<QaMatrixButton> CleanButtons(IEnumerable<QaMatrixButton>? source)
    {
        var buttons = new List<QaMatrixButton>();

        foreach (var button in source ?? [])
        {
            var label = (button.Label ?? "").Trim();
            var target = (button.Command ?? "").Trim();

            if (label.Length == 0 || target.Length == 0)
            {
                continue;
            }

            var users = new List<string>();

            if (button.Permission == QaButtonPermission.Users)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);

                foreach (var user in button.Users ?? [])
                {
                    var id = (user ?? "").Trim();

                    if (id.Length > 0 && seen.Add(id))
                    {
                        users.Add(id);
                    }
                }
            }

            buttons.Add(new QaMatrixButton
            {
                Label = label,
                Command = target,
                Action = button.Action,
                Permission = button.Permission,
                Users = users
            });
        }

        return buttons;
    }
}