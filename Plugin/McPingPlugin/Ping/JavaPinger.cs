using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// Java 版 ping：现代（1.7+）走状态查询，旧版走 0xFE 0x01
/// </summary>
public static class JavaPinger
{
    /// <summary>
    /// 现代 Java 版查询
    /// </summary>
    /// <param name="connectHost">实际连接的主机，SRV 解析后的目标</param>
    /// <param name="port">端口</param>
    /// <param name="handshakeHost">握手包里写的主机名，一般是用户输入的域名</param>
    /// <param name="query">用户输入的原始地址，展示用</param>
    /// <param name="timeoutMs">超时毫秒</param>
    /// <param name="token">取消令牌</param>
    /// <returns>查询结果</returns>
    public static async Task<PingResult> PingAsync(string connectHost, int port, string handshakeHost, string query,
        int timeoutMs, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);

        var watch = Stopwatch.StartNew();
        using var client = new TcpClient { NoDelay = true };

        try
        {
            await client.ConnectAsync(connectHost, port, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "连接超时");
        }
        catch (SocketException e)
        {
            throw new PingException(MapSocketReason(e), $"连接失败：{e.SocketErrorCode}");
        }

        try
        {
            var stream = client.GetStream();

            await stream.WriteAsync(MinecraftProtocol.BuildHandshake(handshakeHost, port), timeout.Token)
                .ConfigureAwait(false);
            await stream.WriteAsync(MinecraftProtocol.BuildStatusRequest(), timeout.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);

            var packet = await MinecraftProtocol.ReadPacketAsync(stream, timeout.Token).ConfigureAwait(false);
            watch.Stop();

            var offset = 0;
            var packetId = MinecraftProtocol.ReadVarInt(packet, ref offset);

            if (packetId != 0x00)
            {
                throw new PingException(PingFailureReason.Protocol, $"意外的响应包 id：{packetId}");
            }

            var json = MinecraftProtocol.ReadString(packet, ref offset);
            var status = MotdJson.ParseStatus(json)
                ?? throw new PingException(PingFailureReason.Protocol, "状态响应解析失败");

            return BuildResult(query, handshakeHost, port, status, (int)watch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "读取状态超时");
        }
        catch (EndOfStreamException)
        {
            throw new PingException(PingFailureReason.Protocol, "服务端提前断开了连接");
        }
        catch (IOException e)
        {
            throw new PingException(PingFailureReason.Protocol, $"连接中断：{e.Message}");
        }
        catch (SocketException e)
        {
            throw new PingException(MapSocketReason(e), $"读取失败：{e.SocketErrorCode}");
        }
    }

    /// <summary>
    /// 旧版（1.6 及以前）查询，现代服务端会直接断开，所以只当兜底
    /// </summary>
    /// <param name="connectHost">实际连接的主机</param>
    /// <param name="port">端口</param>
    /// <param name="query">用户输入的原始地址，展示用</param>
    /// <param name="timeoutMs">超时毫秒</param>
    /// <param name="token">取消令牌</param>
    /// <returns>查询结果</returns>
    public static async Task<PingResult> PingLegacyAsync(string connectHost, int port, string query, int timeoutMs,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);

        var watch = Stopwatch.StartNew();
        using var client = new TcpClient { NoDelay = true };

        try
        {
            await client.ConnectAsync(connectHost, port, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "连接超时");
        }
        catch (SocketException e)
        {
            throw new PingException(MapSocketReason(e), $"连接失败：{e.SocketErrorCode}");
        }

        try
        {
            var stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 0xFE, 0x01 }, timeout.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);

            var header = new byte[3];
            await stream.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);

            if (header[0] != 0xFF)
            {
                throw new PingException(PingFailureReason.Protocol, "旧版响应格式不对");
            }

            var length = (header[1] << 8) | header[2];

            if (length <= 0)
            {
                throw new PingException(PingFailureReason.Protocol, "旧版响应长度异常");
            }

            var payload = new byte[length * 2];
            await stream.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
            watch.Stop();

            var text = Encoding.BigEndianUnicode.GetString(payload);
            var fields = text.Split('\0');

            if (fields.Length < 6)
            {
                throw new PingException(PingFailureReason.Protocol, "旧版响应字段不全");
            }

            var motd = MotdText.FromLegacy(fields[3]);

            return new PingResult
            {
                Query = query,
                Host = connectHost,
                Port = port,
                Edition = PingEdition.Java,
                VersionName = fields[2].Trim(),
                Protocol = int.TryParse(fields[1], out var protocol) ? protocol : 0,
                Online = int.TryParse(fields[4], out var online) ? online : 0,
                Max = int.TryParse(fields[5], out var max) ? max : 0,
                Description = motd,
                PingMs = (int)watch.ElapsedMilliseconds
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "读取旧版响应超时");
        }
        catch (EndOfStreamException)
        {
            throw new PingException(PingFailureReason.Protocol, "服务端提前断开了连接");
        }
        catch (IOException e)
        {
            throw new PingException(PingFailureReason.Protocol, $"连接中断：{e.Message}");
        }
    }

    /// <summary>
    /// 把状态响应转成查询结果
    /// </summary>
    private static PingResult BuildResult(string query, string host, int port, ServerStatus status, int pingMs)
    {
        var description = status.Description ?? new MotdChat();
        IReadOnlyList<string> players = status.Players?.Sample?
            .Where(player => !string.IsNullOrWhiteSpace(player.Name))
            .Select(player => player.Name!)
            .ToArray() ?? [];

        return new PingResult
        {
            Query = query,
            Host = host,
            Port = port,
            Edition = PingEdition.Java,
            VersionName = status.Version?.Name,
            Protocol = status.Version?.Protocol ?? 0,
            Online = status.Players?.Online ?? 0,
            Max = status.Players?.Max ?? 0,
            ModCount = status.ModInfo?.ModList?.Count ?? 0,
            PlayerNames = players,
            Description = description,
            Favicon = DecodeFavicon(status.Favicon),
            PingMs = pingMs
        };
    }

    /// <summary>
    /// 把 data:image/png;base64,xxx 解成 PNG 字节
    /// </summary>
    private static byte[]? DecodeFavicon(string? favicon)
    {
        if (string.IsNullOrWhiteSpace(favicon))
        {
            return null;
        }

        var comma = favicon.IndexOf(',');
        var base64 = comma >= 0 ? favicon[(comma + 1)..] : favicon;

        try
        {
            return Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Socket 错误转成失败原因
    /// </summary>
    private static PingFailureReason MapSocketReason(SocketException e)
    {
        return e.SocketErrorCode switch
        {
            SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => PingFailureReason.Resolve,
            SocketError.ConnectionRefused => PingFailureReason.Refused,
            SocketError.TimedOut => PingFailureReason.Timeout,
            _ => PingFailureReason.Unreachable
        };
    }
}
