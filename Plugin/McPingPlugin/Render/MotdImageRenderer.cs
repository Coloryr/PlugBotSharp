using System.Text;
using McPingPlugin.Ping;
using SkiaSharp;

namespace McPingPlugin.Render;

/// <summary>
/// 把查询结果画成 PNG。布局和原版 McPing 一样：左边图标，右边 MOTD，底部人数和版本，右上角延迟
/// </summary>
public sealed class MotdImageRenderer : IDisposable
{
    /// <summary>
    /// 图标边长
    /// </summary>
    private const int IconSize = 64;

    /// <summary>
    /// 图标左边距
    /// </summary>
    private const float IconLeft = 10;

    /// <summary>
    /// 图标上边距
    /// </summary>
    private const float IconTop = 10;

    /// <summary>
    /// 正文左边距
    /// </summary>
    private const float TextLeft = 84;

    /// <summary>
    /// 右边留给 Ping 的宽度
    /// </summary>
    private const float RightColumnWidth = 104;

    /// <summary>
    /// 最少高度，和原版一致
    /// </summary>
    private const int MinHeight = 84;

    /// <summary>
    /// MOTD 最多处理的字符数，防止超长文本拖垮渲染
    /// </summary>
    private const int MaxCharacters = 800;

    private readonly object _gate = new();
    private readonly MotdTheme _theme;
    private readonly SKTypeface _normal;
    private readonly SKTypeface _bold;
    private readonly SKTypeface _italic;
    private readonly SKTypeface _emoji;

    private readonly Dictionary<(bool Bold, bool Italic, int Codepoint), SKTypeface> _fallbacks = [];
    private readonly Dictionary<IntPtr, SKFont> _fonts = [];
    private readonly SKPaint _measurePaint = new() { IsAntialias = true };
    private readonly SKPaint _linePaint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
    private readonly SKPaint _fillPaint = new() { IsAntialias = true, Style = SKPaintStyle.Fill };

    private bool _disposed;

    /// <summary>
    /// 构造渲染器，字体在这里解析
    /// </summary>
    /// <param name="theme">外观</param>
    public MotdImageRenderer(MotdTheme theme)
    {
        _theme = theme;
        _normal = ResolveTypeface(theme.FontNormal, SKFontStyle.Normal);
        _bold = ResolveTypeface(theme.FontBold, SKFontStyle.Bold);
        _italic = ResolveTypeface(theme.FontItalic, SKFontStyle.Italic);
        _emoji = ResolveTypeface(theme.FontEmoji, SKFontStyle.Normal);
    }

    /// <summary>
    /// 画一张图
    /// </summary>
    /// <param name="result">查询结果</param>
    /// <returns>PNG 字节</returns>
    public byte[] RenderPng(PingResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gate)
        {
            var lines = Layout(MotdText.Flatten(result.Description));
            var lineHeight = _theme.FontSize + 4;
            var motdBottom = IconTop + Math.Max(lines.Count, 1) * lineHeight;
            var infoTop = Math.Max(58, motdBottom + 2);
            var height = Math.Max(MinHeight, (int)MathF.Ceiling(infoTop + _theme.FontSize + 14));
            var width = _theme.Width;
            var baseline = Baseline();

            using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(bitmap);

            canvas.Clear(_theme.Background);

            DrawFavicon(canvas, result.Favicon, new SKRect(IconLeft, IconTop, IconLeft + IconSize, IconTop + IconSize));

            for (var i = 0; i < lines.Count; i++)
            {
                DrawLine(canvas, lines[i], TextLeft, IconTop + i * lineHeight + baseline);
            }

            DrawInfoRow(canvas, result, TextLeft, infoTop + baseline);

            DrawPing(canvas, result.PingMs, width - 12, IconTop + baseline);

            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);

            return data.ToArray();
        }
    }

    /// <summary>
    /// 第一行文字的基线偏移
    /// </summary>
    private float Baseline()
    {
        var metrics = GetFont(_normal).Metrics;

        return -metrics.Ascent;
    }

    /// <summary>
    /// 画图标，解不出来就画个占位
    /// </summary>
    private void DrawFavicon(SKCanvas canvas, byte[]? png, SKRect dest)
    {
        if (png is { Length: > 0 })
        {
            try
            {
                using var bitmap = SKBitmap.Decode(png);

                if (bitmap is not null)
                {
                    canvas.DrawBitmap(bitmap, new SKRect(0, 0, bitmap.Width, bitmap.Height), dest,
                        new SKSamplingOptions(SKCubicResampler.Mitchell), _fillPaint);

                    return;
                }
            }
            catch
            {
                // 图标数据坏了，走占位
            }
        }

        _linePaint.Color = new SKColor(0x44, 0x44, 0x44);

        canvas.DrawRoundRect(dest, 8, 8, _linePaint);

        var font = GetFont(_normal);
        _fillPaint.Color = _theme.Version;

        canvas.DrawText("?", dest.MidX, dest.MidY + _theme.FontSize / 2f, SKTextAlign.Center, font, _fillPaint);
    }

    /// <summary>
    /// 画一行 MOTD
    /// </summary>
    private void DrawLine(SKCanvas canvas, LayoutLine line, float x, float baseline)
    {
        foreach (var piece in line.Pieces)
        {
            var start = x;

            x = DrawStyled(canvas, piece.Text, piece.Style, x, baseline, _theme.MotdDefault);

            if (piece.Style.Underlined)
            {
                _linePaint.Color = ResolveColor(piece.Style.Color, _theme.MotdDefault);

                canvas.DrawLine(start, baseline + 2, x, baseline + 2, _linePaint);
            }

            if (piece.Style.Strikethrough)
            {
                _linePaint.Color = ResolveColor(piece.Style.Color, _theme.MotdDefault);

                canvas.DrawLine(start, baseline - _theme.FontSize * 0.3f, x, baseline - _theme.FontSize * 0.3f,
                    _linePaint);
            }
        }
    }

    /// <summary>
    /// 底部一行：在线人数和版本
    /// </summary>
    private void DrawInfoRow(SKCanvas canvas, PingResult result, float x, float baseline)
    {
        var font = GetFont(_normal);

        _fillPaint.Color = _theme.Player;
        var online = $"在线人数：{result.Online}/{result.Max}";
        canvas.DrawText(online, x, baseline, SKTextAlign.Left, font, _fillPaint);
        x += font.MeasureText(online, _measurePaint) + 14;

        _fillPaint.Color = _theme.Version;
        var label = "服务器版本：";
        canvas.DrawText(label, x, baseline, SKTextAlign.Left, font, _fillPaint);
        x += font.MeasureText(label, _measurePaint);

        var version = string.IsNullOrWhiteSpace(result.VersionName) ? "未知" : result.VersionName;

        if (result.Edition == PingEdition.Bedrock && !string.IsNullOrWhiteSpace(result.GameMode))
        {
            version = $"{version} {result.GameMode}";
        }

        DrawStyled(canvas, version, MotdStyle.Empty, x, baseline, _theme.Version);

        if (result.ModCount > 0)
        {
            var mods = $"  · 模组 {result.ModCount}";
            var modsX = _theme.Width - RightColumnWidth;

            _fillPaint.Color = _theme.Version;
            canvas.DrawText(mods, modsX, baseline, SKTextAlign.Left, font, _fillPaint);
        }
    }

    /// <summary>
    /// 右上角的延迟
    /// </summary>
    private void DrawPing(SKCanvas canvas, int pingMs, float right, float baseline)
    {
        var font = GetFont(_normal);

        _fillPaint.Color = _theme.GoodPing;
        canvas.DrawText("Ping", right, baseline, SKTextAlign.Right, font, _fillPaint);

        _fillPaint.Color = pingMs > _theme.BadPingThreshold ? _theme.BadPing : _theme.GoodPing;
        canvas.DrawText($"{pingMs}ms", right, baseline + _theme.FontSize + 4, SKTextAlign.Right, font, _fillPaint);
    }

    /// <summary>
    /// 画一段带样式的文本，返回画完的 x
    /// </summary>
    private float DrawStyled(SKCanvas canvas, string text, MotdStyle style, float x, float baseline, SKColor fallback)
    {
        if (string.IsNullOrEmpty(text))
        {
            return x;
        }

        _fillPaint.Color = ResolveColor(style.Color, fallback);

        var runes = text.EnumerateRunes().ToArray();
        var index = 0;

        while (index < runes.Length)
        {
            var typeface = ResolveTypeface(style, runes[index].Value);
            var builder = new StringBuilder();
            var next = index;

            while (next < runes.Length && ReferenceEquals(ResolveTypeface(style, runes[next].Value), typeface))
            {
                builder.Append(runes[next]);
                next++;
            }

            var chunk = builder.ToString();
            var font = GetFont(typeface);

            canvas.DrawText(chunk, x, baseline, SKTextAlign.Left, font, _fillPaint);
            x += font.MeasureText(chunk, _measurePaint);
            index = next;
        }

        return x;
    }

    /// <summary>
    /// 排成若干行，超宽自动换行，超出行数用省略号截掉
    /// </summary>
    private List<LayoutLine> Layout(IReadOnlyList<MotdRun> runs)
    {
        var maxWidth = _theme.Width - TextLeft - RightColumnWidth;
        var lines = new List<LayoutLine> { new() };
        var current = lines[0];
        var random = new Random();
        var total = 0;

        foreach (var run in runs)
        {
            var text = run.Style.Obfuscated ? Obfuscate(run.Text, random) : run.Text;

            foreach (var rune in text.EnumerateRunes())
            {
                if (++total > MaxCharacters)
                {
                    break;
                }

                if (rune.Value is '\n' or '\r')
                {
                    current = NewLine(lines);
                    continue;
                }

                var token = rune.ToString();
                var width = Measure(token, run.Style, rune.Value);

                if (current.Width + width > maxWidth && current.Chars.Count > 0)
                {
                    current = BreakLine(lines, current);

                    if (rune.Value == ' ' && current.Chars.Count == 0)
                    {
                        continue;
                    }
                }

                current.Chars.Add(new LayoutChar(token, run.Style, width));
                current.Width += width;
            }

            if (total > MaxCharacters)
            {
                break;
            }
        }

        while (lines.Count > 1 && lines[^1].Chars.Count == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (lines.Count == 0)
        {
            lines.Add(new LayoutLine());
        }

        if (lines.Count > Math.Max(_theme.MaxMotdLines, 1))
        {
            lines.RemoveRange(Math.Max(_theme.MaxMotdLines, 1), lines.Count - Math.Max(_theme.MaxMotdLines, 1));

            var last = lines[^1];
            var ellipsis = Measure("…", MotdStyle.Empty, '…');

            while (last.Chars.Count > 0 && last.Width + ellipsis > maxWidth)
            {
                last.Width -= last.Chars[^1].Width;
                last.Chars.RemoveAt(last.Chars.Count - 1);
            }

            last.Chars.Add(new LayoutChar("…", MotdStyle.Empty, ellipsis));
            last.Width += ellipsis;
        }

        return lines;
    }

    /// <summary>
    /// 换行：当前行有空格就在空格处断，让英文单词整个掉到下一行
    /// </summary>
    private LayoutLine BreakLine(List<LayoutLine> lines, LayoutLine current)
    {
        var space = -1;

        for (var i = current.Chars.Count - 1; i >= 0; i--)
        {
            if (current.Chars[i].Text == " ")
            {
                space = i;

                break;
            }
        }

        if (space < 0 || space >= current.Chars.Count - 1)
        {
            return NewLine(lines);
        }

        var tail = current.Chars.Skip(space + 1).ToArray();

        current.Chars.RemoveRange(space + 1, current.Chars.Count - space - 1);
        current.Width = current.Chars.Sum(item => item.Width);

        var next = NewLine(lines);

        foreach (var item in tail)
        {
            next.Chars.Add(item);
            next.Width += item.Width;
        }

        return next;
    }

    /// <summary>
    /// 加一个空行并返回它
    /// </summary>
    private static LayoutLine NewLine(List<LayoutLine> lines)
    {
        var line = new LayoutLine();
        lines.Add(line);

        return line;
    }

    /// <summary>
    /// 量一个字符的宽度
    /// </summary>
    private float Measure(string text, MotdStyle style, int codepoint)
    {
        var font = GetFont(ResolveTypeface(style, codepoint));

        return font.MeasureText(text, _measurePaint);
    }

    /// <summary>
    /// 乱码效果：换成随机可见字符
    /// </summary>
    private static string Obfuscate(string text, Random random)
    {
        var builder = new StringBuilder(text.Length);

        foreach (var rune in text.EnumerateRunes())
        {
            builder.Append(rune.Value == ' ' ? ' ' : (char)random.Next(33, 127));
        }

        return builder.ToString();
    }

    /// <summary>
    /// 按样式挑字体，缺字就用系统里能显示这个字的字体
    /// </summary>
    private SKTypeface ResolveTypeface(MotdStyle style, int codepoint)
    {
        var primary = style.Bold ? _bold : style.Italic ? _italic : _normal;
        var font = GetFont(primary);

        if (font.ContainsGlyph(codepoint))
        {
            return primary;
        }

        // 表情优先用配的表情字体
        if (IsEmoji(codepoint) && GetFont(_emoji).ContainsGlyph(codepoint))
        {
            return _emoji;
        }

        var key = (style.Bold, style.Italic, codepoint);

        if (_fallbacks.TryGetValue(key, out var cached))
        {
            return cached;
        }

        SKTypeface resolved;

        try
        {
            var candidate = SKFontManager.Default.MatchCharacter(primary.FamilyName,
                new SKFontStyle(style.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
                    style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright), null, codepoint);

            resolved = candidate ?? primary;
        }
        catch
        {
            resolved = primary;
        }

        _fallbacks[key] = resolved;

        return resolved;
    }

    /// <summary>
    /// 粗判是不是表情字符
    /// </summary>
    private static bool IsEmoji(int codepoint)
    {
        return codepoint is >= 0x1F000 and <= 0x1FAFF
            or >= 0x2600 and <= 0x27BF
            or 0xFE0F or 0x200D;
    }

    /// <summary>
    /// 颜色解析，空的时候用兜底色
    /// </summary>
    private static SKColor ResolveColor(string? color, SKColor fallback)
    {
        return MotdTheme.ParseColor(MotdText.NormalizeColor(color), fallback);
    }

    /// <summary>
    /// 按句柄缓存字体对象
    /// </summary>
    private SKFont GetFont(SKTypeface typeface)
    {
        if (_fonts.TryGetValue(typeface.Handle, out var font))
        {
            return font;
        }

        font = new SKFont(typeface, _theme.FontSize);
        _fonts[typeface.Handle] = font;

        return font;
    }

    /// <summary>
    /// 解析字体族，找不到就用系统默认
    /// </summary>
    private static SKTypeface ResolveTypeface(string family, SKFontStyle style)
    {
        try
        {
            return SKTypeface.FromFamilyName(family, style) ?? SKTypeface.Default;
        }
        catch
        {
            return SKTypeface.Default;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (var font in _fonts.Values)
            {
                font.Dispose();
            }

            foreach (var typeface in _fallbacks.Values)
            {
                Release(typeface);
            }

            Release(_normal);
            Release(_bold);
            Release(_italic);
            Release(_emoji);

            _measurePaint.Dispose();
            _linePaint.Dispose();
            _fillPaint.Dispose();
        }
    }

    /// <summary>
    /// 释放字体，系统默认字体是共享的，不能动
    /// </summary>
    private static void Release(SKTypeface typeface)
    {
        if (!ReferenceEquals(typeface, SKTypeface.Default))
        {
            typeface.Dispose();
        }
    }

    /// <summary>
    /// 一行排版结果
    /// </summary>
    private sealed class LayoutLine
    {
        /// <summary>
        /// 每个字符一项，换行时好挪
        /// </summary>
        public List<LayoutChar> Chars { get; } = [];

        /// <summary>
        /// 当前行宽度
        /// </summary>
        public float Width { get; set; }

        /// <summary>
        /// 同样式的合并成一段，画的时候少调用几次
        /// </summary>
        public IEnumerable<LayoutPiece> Pieces
        {
            get
            {
                var builder = new StringBuilder();
                var style = Chars.Count > 0 ? Chars[0].Style : MotdStyle.Empty;

                foreach (var item in Chars)
                {
                    if (item.Style != style)
                    {
                        if (builder.Length > 0)
                        {
                            yield return new LayoutPiece(builder.ToString(), style);
                            builder.Clear();
                        }

                        style = item.Style;
                    }

                    builder.Append(item.Text);
                }

                if (builder.Length > 0)
                {
                    yield return new LayoutPiece(builder.ToString(), style);
                }
            }
        }
    }

    /// <summary>
    /// 一个字符
    /// </summary>
    private sealed record LayoutChar(string Text, MotdStyle Style, float Width);

    /// <summary>
    /// 同样式的一段文本
    /// </summary>
    private sealed record LayoutPiece(string Text, MotdStyle Style);
}