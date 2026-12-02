using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// MOTD 的样式。继承规则和 Minecraft 客户端一致：子段没写的字段用父段的
/// </summary>
public readonly record struct MotdStyle(
    bool Bold,
    bool Italic,
    bool Underlined,
    bool Strikethrough,
    bool Obfuscated,
    string? Color)
{
    /// <summary>
    /// 没有任何样式
    /// </summary>
    public static readonly MotdStyle Empty = new(false, false, false, false, false, null);
}

/// <summary>
/// MOTD 摊平之后的一段文本，带最终生效的样式
/// </summary>
public sealed record MotdRun(string Text, MotdStyle Style);

/// <summary>
/// Minecraft 的 chat 组件，服务端 status 里的 description 就是它
/// </summary>
public sealed class MotdChat
{
    /// <summary>
    /// 文本
    /// </summary>
    public string Text { get; set; } = "";

    /// <summary>
    /// 加粗，null 表示继承父段
    /// </summary>
    public bool? Bold { get; set; }

    /// <summary>
    /// 斜体，null 表示继承父段
    /// </summary>
    public bool? Italic { get; set; }

    /// <summary>
    /// 下划线，null 表示继承父段
    /// </summary>
    public bool? Underlined { get; set; }

    /// <summary>
    /// 删除线，null 表示继承父段
    /// </summary>
    public bool? Strikethrough { get; set; }

    /// <summary>
    /// 乱码（obfuscated），null 表示继承父段
    /// </summary>
    public bool? Obfuscated { get; set; }

    /// <summary>
    /// 颜色，可以是 #RRGGBB 或 Minecraft 的颜色名
    /// </summary>
    public string? Color { get; set; }

    /// <summary>
    /// 子段
    /// </summary>
    public List<MotdChat> Extra { get; set; } = [];

    /// <summary>
    /// 摊平成一段纯文本，格式代码会去掉
    /// </summary>
    public override string ToString() => MotdText.ToPlain(this);
}
