using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// MOTD 文本处理：§ 格式代码、颜色名、摊平成带样式的段
/// </summary>
public static class MotdText
{
    /// <summary>
    /// § 颜色代码和十六进制值的对应
    /// </summary>
    public static IReadOnlyDictionary<char, string> MinecraftColors { get; } = new Dictionary<char, string>
    {
        ['0'] = "#000000",
        ['1'] = "#0000AA",
        ['2'] = "#00AA00",
        ['3'] = "#00AAAA",
        ['4'] = "#AA0000",
        ['5'] = "#AA00AA",
        ['6'] = "#FFAA00",
        ['7'] = "#AAAAAA",
        ['8'] = "#555555",
        ['9'] = "#5555FF",
        ['a'] = "#55FF55",
        ['b'] = "#55FFFF",
        ['c'] = "#FF5555",
        ['d'] = "#FF55FF",
        ['e'] = "#FFFF55",
        ['f'] = "#FFFFFF"
    };

    /// <summary>
    /// 服务端 JSON 里用的颜色名
    /// </summary>
    private static readonly Dictionary<string, string> NamedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["black"] = "#000000",
        ["dark_blue"] = "#0000AA",
        ["dark_green"] = "#00AA00",
        ["dark_aqua"] = "#00AAAA",
        ["dark_red"] = "#AA0000",
        ["dark_purple"] = "#AA00AA",
        ["gold"] = "#FFAA00",
        ["gray"] = "#AAAAAA",
        ["grey"] = "#AAAAAA",
        ["dark_gray"] = "#555555",
        ["dark_grey"] = "#555555",
        ["blue"] = "#5555FF",
        ["green"] = "#55FF55",
        ["aqua"] = "#55FFFF",
        ["red"] = "#FF5555",
        ["light_purple"] = "#FF55FF",
        ["yellow"] = "#FFFF55",
        ["white"] = "#FFFFFF"
    };

    /// <summary>
    /// 颜色名统一成 #RRGGBB，认不出来就原样返回
    /// </summary>
    /// <param name="color">颜色名或十六进制颜色</param>
    /// <returns>十六进制颜色，空输入返回 null</returns>
    public static string? NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return null;
        }

        color = color.Trim();

        if (color.StartsWith('#'))
        {
            return color;
        }

        return NamedColors.TryGetValue(color, out var hex) ? hex : color;
    }

    /// <summary>
    /// 把带 § 格式代码的文本解析成 chat 组件
    /// </summary>
    /// <param name="raw">原始文本，可以是 null</param>
    /// <returns>解析后的 chat 组件，永远不为 null</returns>
    public static MotdChat FromLegacy(string? raw)
    {
        var root = new MotdChat();

        if (string.IsNullOrEmpty(raw))
        {
            return root;
        }

        var style = MotdStyle.Empty;
        var buffer = new StringBuilder();
        var runs = new List<MotdRun>();

        void Flush()
        {
            if (buffer.Length == 0)
            {
                return;
            }

            runs.Add(new MotdRun(buffer.ToString(), style));
            buffer.Clear();
        }

        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];

            if (c == '§' && i + 1 < raw.Length)
            {
                Flush();
                style = ApplyCode(char.ToLowerInvariant(raw[++i]), style);
                continue;
            }

            buffer.Append(c);
        }

        Flush();

        foreach (var run in runs)
        {
            root.Extra.Add(new MotdChat
            {
                Text = run.Text,
                Bold = run.Style.Bold,
                Italic = run.Style.Italic,
                Underlined = run.Style.Underlined,
                Strikethrough = run.Style.Strikethrough,
                Obfuscated = run.Style.Obfuscated,
                Color = run.Style.Color
            });
        }

        return root;
    }

    /// <summary>
    /// 摊平成纯文本，去掉格式代码
    /// </summary>
    /// <param name="chat">chat 组件</param>
    /// <returns>纯文本</returns>
    public static string ToPlain(MotdChat? chat)
    {
        if (chat is null)
        {
            return "";
        }

        var builder = new StringBuilder();
        AppendPlain(chat, builder);

        return CleanFormat(builder.ToString());
    }

    /// <summary>
    /// 去掉格式代码，顺便把转义的 \n 还原成换行
    /// </summary>
    /// <param name="text">原始文本</param>
    /// <returns>清理后的文本</returns>
    public static string CleanFormat(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        text = text.Replace("\\n", "\n");

        var builder = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '§')
            {
                // § 后面跟一个格式字符，一起丢掉
                i++;
                continue;
            }

            builder.Append(text[i]);
        }

        return builder.ToString().Trim();
    }

    /// <summary>
    /// 摊平成带样式的段，样式按 Minecraft 的继承规则算好
    /// </summary>
    /// <param name="chat">chat 组件</param>
    /// <returns>按顺序排好的段</returns>
    public static IReadOnlyList<MotdRun> Flatten(MotdChat? chat)
    {
        var runs = new List<MotdRun>();

        FlattenInto(chat, MotdStyle.Empty, runs);
        runs.RemoveAll(run => run.Text.Length == 0);

        return runs;
    }

    /// <summary>
    /// 递归摊平
    /// </summary>
    private static void FlattenInto(MotdChat? chat, MotdStyle parent, List<MotdRun> runs)
    {
        if (chat is null)
        {
            return;
        }

        var style = new MotdStyle(
            chat.Bold ?? parent.Bold,
            chat.Italic ?? parent.Italic,
            chat.Underlined ?? parent.Underlined,
            chat.Strikethrough ?? parent.Strikethrough,
            chat.Obfuscated ?? parent.Obfuscated,
            NormalizeColor(chat.Color) ?? parent.Color);

        if (!string.IsNullOrEmpty(chat.Text))
        {
            runs.Add(new MotdRun(chat.Text, style));
        }

        if (chat.Extra is null)
        {
            return;
        }

        foreach (var child in chat.Extra)
        {
            FlattenInto(child, style, runs);
        }
    }

    /// <summary>
    /// 拼纯文本
    /// </summary>
    private static void AppendPlain(MotdChat chat, StringBuilder builder)
    {
        builder.Append(chat.Text);

        if (chat.Extra is null)
        {
            return;
        }

        foreach (var child in chat.Extra)
        {
            AppendPlain(child, builder);
        }
    }

    /// <summary>
    /// 套用一个 § 格式代码
    /// </summary>
    private static MotdStyle ApplyCode(char code, MotdStyle style)
    {
        if (MinecraftColors.TryGetValue(code, out var color))
        {
            return style with { Color = color };
        }

        return code switch
        {
            'r' => MotdStyle.Empty,
            'k' => style with { Obfuscated = true },
            'l' => style with { Bold = true },
            'm' => style with { Strikethrough = true },
            'n' => style with { Underlined = true },
            'o' => style with { Italic = true },
            _ => style
        };
    }
}
