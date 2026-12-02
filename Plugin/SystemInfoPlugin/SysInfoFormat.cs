using System.Globalization;

namespace SystemInfoPlugin;

/// <summary>
/// 容量、速率、百分比、时长的显示格式，数字统一用固定区域性，避免不同机器的小数点不一致
/// </summary>
public static class SysInfoFormat
{
    private static readonly string[] ByteUnits = ["B", "KB", "MB", "GB", "TB", "PB"];

    private static readonly string[] BitUnits = ["bps", "Kbps", "Mbps", "Gbps", "Tbps"];

    /// <summary>
    /// 字节数转成人看的单位，1024 进制
    /// </summary>
    /// <param name="bytes">字节数</param>
    /// <returns>比如 1.5 GB</returns>
    public static string Bytes(double bytes)
    {
        if (double.IsNaN(bytes) || double.IsInfinity(bytes) || bytes <= 0)
        {
            return "0 B";
        }

        var value = bytes;
        var unit = 0;

        while (value >= 1024 && unit < ByteUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? value.ToString("0", CultureInfo.InvariantCulture) + " B"
            : value.ToString("0.0", CultureInfo.InvariantCulture) + " " + ByteUnits[unit];
    }

    /// <summary>
    /// 每秒字节数
    /// </summary>
    /// <param name="bytesPerSecond">每秒字节数</param>
    /// <returns>比如 1.2 MB/s</returns>
    public static string Rate(double bytesPerSecond)
    {
        return Bytes(bytesPerSecond) + "/s";
    }

    /// <summary>
    /// 百分比，保留一位小数
    /// </summary>
    /// <param name="percent">百分比数值</param>
    /// <returns>比如 42.0%</returns>
    public static string Percent(double percent)
    {
        return double.IsNaN(percent)
            ? "未知"
            : percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// 数字格式化，默认最多两位小数
    /// </summary>
    /// <param name="value">数值</param>
    /// <param name="format">格式串</param>
    /// <returns>格式化后的文本</returns>
    public static string Number(double value, string format = "0.##")
    {
        return value.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 时长转成「x 天 x 小时 x 分」这样的文本
    /// </summary>
    /// <param name="span">时长</param>
    /// <returns>可读文本</returns>
    public static string Duration(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        if (span.Days > 0)
        {
            return $"{span.Days} 天 {span.Hours} 小时 {span.Minutes} 分";
        }

        if (span.Hours > 0)
        {
            return $"{span.Hours} 小时 {span.Minutes} 分";
        }

        if (span.Minutes > 0)
        {
            return $"{span.Minutes} 分 {span.Seconds} 秒";
        }

        return $"{span.Seconds} 秒";
    }

    /// <summary>
    /// 网卡速率，1000 进制
    /// </summary>
    /// <param name="bitsPerSecond">每秒位数</param>
    /// <returns>比如 1.0 Gbps</returns>
    public static string BitsPerSecond(long bitsPerSecond)
    {
        if (bitsPerSecond <= 0)
        {
            return "未知";
        }

        var value = (double)bitsPerSecond;
        var unit = 0;

        while (value >= 1000 && unit < BitUnits.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        return unit == 0
            ? value.ToString("0", CultureInfo.InvariantCulture) + " " + BitUnits[unit]
            : value.ToString("0.0", CultureInfo.InvariantCulture) + " " + BitUnits[unit];
    }
}
