using McPingPlugin.Ping;
using McPingPlugin.Render;

namespace McPingPlugin;

/// <summary>
/// 插件配置，落盘到 Configs/mcping/Config.json
/// </summary>
public sealed class McPingConfig
{
    /// <summary>
    /// 命令头
    /// </summary>
    public string Head { get; set; } = "/mc";

    /// <summary>
    /// 只发命令头时默认查询的服务器，空表示不查
    /// </summary>
    public string DefaultServer { get; set; } = "";

    /// <summary>
    /// 帮助信息，默认是内置文案；支持 {prefix} / {server} / {default}
    /// </summary>
    public string Help { get; set; } = DefaultHelp;

    /// <summary>
    /// 单次连接超时（毫秒）
    /// </summary>
    public int TimeoutMs { get; set; } = 5000;

    /// <summary>
    /// 同一个人的查询冷却（秒），0 表示不限制
    /// </summary>
    public int CooldownSeconds { get; set; } = 10;

    /// <summary>
    /// 结果缓存时间（秒），0 表示不缓存
    /// </summary>
    public int CacheSeconds { get; set; }

    /// <summary>
    /// 是否查 SRV 记录
    /// </summary>
    public bool EnableSrv { get; set; } = true;

    /// <summary>
    /// Java 版失败后是否试基岩版
    /// </summary>
    public bool EnableBedrock { get; set; } = true;

    /// <summary>
    /// Java 版失败后是否试 1.6 的旧版查询
    /// </summary>
    public bool EnableLegacy { get; set; } = true;

    /// <summary>
    /// 只回文本，不生成图片
    /// </summary>
    public bool TextOnly { get; set; }

    /// <summary>
    /// 图片宽度
    /// </summary>
    public int ImageWidth { get; set; } = 660;

    /// <summary>
    /// 字号
    /// </summary>
    public int FontSize { get; set; } = 17;

    /// <summary>
    /// MOTD 最多显示几行
    /// </summary>
    public int MaxMotdLines { get; set; } = 3;

    /// <summary>
    /// 普通字体
    /// </summary>
    public string FontNormal { get; set; } = "Microsoft YaHei";

    /// <summary>
    /// 加粗字体
    /// </summary>
    public string FontBold { get; set; } = "Microsoft YaHei";

    /// <summary>
    /// 斜体字体
    /// </summary>
    public string FontItalic { get; set; } = "Microsoft YaHei";

    /// <summary>
    /// 表情字体
    /// </summary>
    public string FontEmoji { get; set; } = "Segoe UI Emoji";

    /// <summary>
    /// 背景色
    /// </summary>
    public string BackgroundColor { get; set; } = "#1C1C1C";

    /// <summary>
    /// 延迟低的颜色
    /// </summary>
    public string GoodPingColor { get; set; } = "#7CFC00";

    /// <summary>
    /// 延迟高的颜色
    /// </summary>
    public string BadPingColor { get; set; } = "#FF4500";

    /// <summary>
    /// 在线人数的颜色
    /// </summary>
    public string PlayerColor { get; set; } = "#A020F0";

    /// <summary>
    /// 服务器版本的颜色
    /// </summary>
    public string VersionColor { get; set; } = "#8B795E";

    /// <summary>
    /// 内置帮助信息，占位符会被替换
    /// </summary>
    public const string DefaultHelp = """
        用法：{prefix} <地址>[:端口]
        例：{prefix} mc.example.com
        例：{prefix} play.example.com:25566
        支持 Java 版和基岩版，Java 版会自动查 SRV 记录
        冒号写中文「：」也认，也可以空格分开写成 {prefix} 地址 端口{default}
        """;

    /// <summary>
    /// 算好的帮助文本：占位符换成当前设置
    /// </summary>
    public string ResolveHelp()
    {
        var prefix = string.IsNullOrWhiteSpace(Head) ? "/mc" : Head.Trim();
        var server = DefaultServer?.Trim() ?? "";
        var text = string.IsNullOrWhiteSpace(Help) ? DefaultHelp : Help;
        var extra = server.Length == 0 ? "" : $"\n只发 {prefix} 时查询默认服务器：{server}";

        return text
            .Replace("{prefix}", prefix)
            .Replace("{server}", server)
            .Replace("{default}", extra)
            .TrimEnd();
    }

    /// <summary>
    /// 修掉不合理的值，配置文件被手改坏了也能跑
    /// </summary>
    public void Normalize()
    {
        Head = string.IsNullOrWhiteSpace(Head) ? "/mc" : Head.Trim();
        DefaultServer = DefaultServer?.Trim() ?? "";
        Help = string.IsNullOrWhiteSpace(Help) ? DefaultHelp : Help.TrimEnd();
        TimeoutMs = Math.Clamp(TimeoutMs, 500, 60_000);
        CooldownSeconds = Math.Clamp(CooldownSeconds, 0, 3600);
        CacheSeconds = Math.Clamp(CacheSeconds, 0, 86_400);
        ImageWidth = Math.Clamp(ImageWidth, 400, 1600);
        FontSize = Math.Clamp(FontSize, 10, 40);
        MaxMotdLines = Math.Clamp(MaxMotdLines, 1, 6);
        FontNormal = Fallback(FontNormal, "Microsoft YaHei");
        FontBold = Fallback(FontBold, FontNormal);
        FontItalic = Fallback(FontItalic, FontNormal);
        FontEmoji = Fallback(FontEmoji, "Segoe UI Emoji");
    }

    /// <summary>
    /// 拼查询开关
    /// </summary>
    /// <returns>查询开关</returns>
    public PingSettings ToPingSettings()
    {
        return new PingSettings
        {
            TimeoutMs = TimeoutMs,
            EnableSrv = EnableSrv,
            EnableBedrock = EnableBedrock,
            EnableLegacy = EnableLegacy
        };
    }

    /// <summary>
    /// 拼图片主题
    /// </summary>
    /// <returns>图片主题</returns>
    public MotdTheme ToTheme()
    {
        return new MotdTheme
        {
            Width = ImageWidth,
            FontSize = FontSize,
            MaxMotdLines = MaxMotdLines,
            FontNormal = FontNormal,
            FontBold = FontBold,
            FontItalic = FontItalic,
            FontEmoji = FontEmoji,
            Background = MotdTheme.ParseColor(BackgroundColor, new(0x1C, 0x1C, 0x1C)),
            GoodPing = MotdTheme.ParseColor(GoodPingColor, new(0x7C, 0xFC, 0x00)),
            BadPing = MotdTheme.ParseColor(BadPingColor, new(0xFF, 0x45, 0x00)),
            Player = MotdTheme.ParseColor(PlayerColor, new(0xA0, 0x20, 0xF0)),
            Version = MotdTheme.ParseColor(VersionColor, new(0x8B, 0x79, 0x5E))
        };
    }

    /// <summary>
    /// 空字符串用兜底值
    /// </summary>
    private static string Fallback(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
