namespace McPingPlugin.Ping;

/// <summary>
/// 解析过的服务器地址，端口没写就是 null
/// </summary>
public readonly record struct ServerAddress(string Host, int? Port)
{
    /// <summary>
    /// Java 版实际用的端口，没写就是 25565
    /// </summary>
    public int JavaPort => Port ?? MinecraftProtocol.JavaDefaultPort;

    /// <summary>
    /// 展示用的地址，IPv6 会加方括号
    /// </summary>
    public string Display
    {
        get
        {
            var host = Host.Contains(':') ? $"[{Host}]" : Host;

            return Port is { } port ? $"{host}:{port}" : host;
        }
    }

    /// <summary>
    /// 解析 主机[:端口]，支持 [IPv6]:端口、不带端口的 IPv6。
    /// 冒号写中文「：」也认，中文输入法打出来的全角数字也认
    /// </summary>
    /// <param name="input">用户输入的地址</param>
    /// <param name="address">解析结果</param>
    /// <returns>是否解析成功</returns>
    public static bool TryParse(string? input, out ServerAddress address)
    {
        address = default;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var text = Normalize(input.Trim());

        // 允许贴 minecraft:// 这类前缀
        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            text = text[(scheme + 3)..];
        }

        text = text.TrimEnd('/').Trim();

        if (text.Length == 0 || text.Any(char.IsWhiteSpace))
        {
            return false;
        }

        string host;
        int? port = null;

        if (text.StartsWith('['))
        {
            // [IPv6] 或 [IPv6]:端口
            var end = text.IndexOf(']');

            if (end <= 1)
            {
                return false;
            }

            host = text[1..end];
            var rest = text[(end + 1)..];

            if (rest.Length > 0)
            {
                if (!rest.StartsWith(':') || !TryParsePort(rest[1..], out var value))
                {
                    return false;
                }

                port = value;
            }
        }
        else
        {
            var colon = text.LastIndexOf(':');

            if (colon < 0)
            {
                host = text;
            }
            else if (text.IndexOf(':') == colon)
            {
                // 只有一个冒号，后面是端口
                host = text[..colon];

                if (!TryParsePort(text[(colon + 1)..], out var value))
                {
                    return false;
                }

                port = value;
            }
            else
            {
                // 多个冒号，当成不带端口的 IPv6
                host = text;
            }
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        address = new ServerAddress(host, port);

        return true;
    }

    /// <summary>
    /// 把中文输入法的全角冒号、全角数字换成半角，地址里最常混进来的就是这两个
    /// </summary>
    /// <param name="text">用户输入</param>
    /// <returns>换成半角后的文本</returns>
    internal static string Normalize(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var chars = text.ToCharArray();
        var changed = false;

        for (var i = 0; i < chars.Length; i++)
        {
            var value = chars[i] switch
            {
                '\uFF1A' => ':',          // ：
                >= '\uFF10' and <= '\uFF19' => (char)('0' + (chars[i] - '\uFF10')), // ０-９
                _ => chars[i]
            };

            if (value != chars[i])
            {
                chars[i] = value;
                changed = true;
            }
        }

        return changed ? new string(chars) : text;
    }

    /// <summary>
    /// 端口必须是 1 - 65535
    /// </summary>
    private static bool TryParsePort(string text, out int port)
    {
        port = 0;

        if (!int.TryParse(text, out var value) || value is <= 0 or > 65535)
        {
            return false;
        }

        port = value;

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => Display;
}
