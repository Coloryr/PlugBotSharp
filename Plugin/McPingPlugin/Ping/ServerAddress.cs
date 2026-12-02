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
    /// 解析 主机[:端口]，支持 [IPv6]:端口、不带端口的 IPv6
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

        var text = input.Trim();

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
