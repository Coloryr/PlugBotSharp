using SkiaSharp;

namespace McPingPlugin.Render;

/// <summary>
/// MOTD 图片的外观，插件从配置里拼出来
/// </summary>
public sealed record MotdTheme
{
    /// <summary>
    /// 图片宽度，太小会挤成一团
    /// </summary>
    public int Width { get; init; } = 660;

    /// <summary>
    /// 字号
    /// </summary>
    public int FontSize { get; init; } = 17;

    /// <summary>
    /// 普通字体
    /// </summary>
    public string FontNormal { get; init; } = "Microsoft YaHei";

    /// <summary>
    /// 加粗字体
    /// </summary>
    public string FontBold { get; init; } = "Microsoft YaHei";

    /// <summary>
    /// 斜体字体
    /// </summary>
    public string FontItalic { get; init; } = "Microsoft YaHei";

    /// <summary>
    /// 表情字体
    /// </summary>
    public string FontEmoji { get; init; } = "Segoe UI Emoji";

    /// <summary>
    /// 背景色
    /// </summary>
    public SKColor Background { get; init; } = new(0x1C, 0x1C, 0x1C);

    /// <summary>
    /// 延迟低的时候 Ping 的颜色
    /// </summary>
    public SKColor GoodPing { get; init; } = new(0x7C, 0xFC, 0x00);

    /// <summary>
    /// 延迟高的时候 Ping 的颜色
    /// </summary>
    public SKColor BadPing { get; init; } = new(0xFF, 0x45, 0x00);

    /// <summary>
    /// 在线人数的颜色
    /// </summary>
    public SKColor Player { get; init; } = new(0xA0, 0x20, 0xF0);

    /// <summary>
    /// 服务器版本的颜色
    /// </summary>
    public SKColor Version { get; init; } = new(0x8B, 0x79, 0x5E);

    /// <summary>
    /// MOTD 没写颜色时的默认颜色
    /// </summary>
    public SKColor MotdDefault { get; init; } = SKColors.White;

    /// <summary>
    /// 超过这个延迟就用 BadPing 的颜色
    /// </summary>
    public int BadPingThreshold { get; init; } = 100;

    /// <summary>
    /// MOTD 最多显示几行，超出的用省略号截掉
    /// </summary>
    public int MaxMotdLines { get; init; } = 3;

    /// <summary>
    /// 解析颜色，认不出来就用兜底色
    /// </summary>
    /// <param name="text">#RRGGBB 之类的颜色文本</param>
    /// <param name="fallback">兜底色</param>
    /// <returns>颜色</returns>
    public static SKColor ParseColor(string? text, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        try
        {
            return SKColor.Parse(text.Trim());
        }
        catch (ArgumentException)
        {
            return fallback;
        }
    }
}
