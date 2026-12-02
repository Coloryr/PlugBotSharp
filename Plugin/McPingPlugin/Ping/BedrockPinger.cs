using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// 基岩版 ping：RakNet 的 unconnected ping / pong
/// </summary>
public static class BedrockPinger
{
    /// <summary>
    /// RakNet 的魔术字节
    /// </summary>
    private static ReadOnlySpan<byte> Magic =>
    [
        0x00, 0xFF, 0xFF, 0x00, 0xFE, 0xFE, 0xFE, 0xFE,
        0xFD, 0xFD, 0xFD, 0xFD, 0x12, 0x34, 0x56, 0x78
    ];

    /// <summary>
    /// 查一次基岩版服务器
    /// </summary>
    /// <param name="host">主机</param>
    /// <param name="port">端口</param>
    /// <param name="query">用户输入的原始地址，展示用</param>
    /// <param name="timeoutMs">超时毫秒</param>
    /// <param name="token">取消令牌</param>
    /// <returns>查询结果</returns>
    public static async Task<PingResult> PingAsync(string host, int port, string query, int timeoutMs,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);

        var watch = Stopwatch.StartNew();
        var response = await ExchangeAsync(host, port, timeout.Token).ConfigureAwait(false);
        watch.Stop();

        return Parse(query, host, port, response, (int)watch.ElapsedMilliseconds);
    }

    /// <summary>
    /// 发 ping 收 pong，新格式没回应就用不带 GUID 的老格式再试一次
    /// </summary>
    private static async Task<byte[]> ExchangeAsync(string host, int port, CancellationToken token)
    {
        IPAddress address;

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, token).ConfigureAwait(false);

            address = addresses.FirstOrDefault(item => item.AddressFamily == AddressFamily.InterNetwork)
                ?? addresses.FirstOrDefault()
                ?? throw new PingException(PingFailureReason.Resolve, "无法解析地址");
        }
        catch (SocketException e)
        {
            throw new PingException(PingFailureReason.Resolve, $"无法解析地址：{e.SocketErrorCode}");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "解析地址超时");
        }

        try
        {
            using var udp = new UdpClient(address.AddressFamily);
            udp.Connect(new IPEndPoint(address, port));

            try
            {
                return await RoundTripAsync(udp, BuildPing(true), token).ConfigureAwait(false);
            }
            catch (PingException e) when (e.Reason == PingFailureReason.Timeout)
            {
                // 老服务端不认带 GUID 的包，退回 25 字节的格式
                return await RoundTripAsync(udp, BuildPing(false), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "基岩版没有响应");
        }
        catch (SocketException e)
        {
            throw new PingException(PingFailureReason.Unreachable, $"基岩版连接失败：{e.SocketErrorCode}");
        }
    }

    /// <summary>
    /// 发一次收一次
    /// </summary>
    private static async Task<byte[]> RoundTripAsync(UdpClient udp, byte[] ping, CancellationToken token)
    {
        await udp.SendAsync(ping, ping.Length).WaitAsync(token).ConfigureAwait(false);

        try
        {
            var result = await udp.ReceiveAsync(token).ConfigureAwait(false);

            return result.Buffer;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PingException(PingFailureReason.Timeout, "基岩版没有响应");
        }
        catch (SocketException e)
        {
            throw new PingException(PingFailureReason.Unreachable, $"基岩版接收失败：{e.SocketErrorCode}");
        }
    }

    /// <summary>
    /// 拼 unconnected ping：0x01 + 时间 + (客户端 GUID) + 魔术字节
    /// </summary>
    private static byte[] BuildPing(bool withGuid)
    {
        var buffer = new byte[withGuid ? 33 : 25];
        buffer[0] = 0x01;

        BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(1, 8), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        if (withGuid)
        {
            Random.Shared.NextBytes(buffer.AsSpan(9, 8));
        }

        Magic.CopyTo(buffer.AsSpan(withGuid ? 17 : 9, 16));

        return buffer;
    }

    /// <summary>
    /// 解析 unconnected pong
    /// </summary>
    private static PingResult Parse(string query, string host, int port, byte[] response, int pingMs)
    {
        // 0x1C + 时间(8) + 服务端 GUID(8) + 魔术字节(16) + 长度(2) + 文本
        if (response.Length < 35 || response[0] != 0x1C)
        {
            throw new PingException(PingFailureReason.Protocol, "基岩版响应格式不对");
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(response.AsSpan(33, 2));

        if (length == 0 || 35 + length > response.Length)
        {
            length = (ushort)(response.Length - 35);
        }

        var text = Encoding.UTF8.GetString(response, 35, length);
        var fields = text.Split(';');

        if (fields.Length < 6)
        {
            throw new PingException(PingFailureReason.Protocol, "基岩版响应字段不全");
        }

        var motd = new MotdChat();
        motd.Extra.AddRange(MotdText.FromLegacy(fields[1]).Extra);

        // 第二行 MOTD，有的服务端放着色码
        if (fields.Length > 7 && !string.IsNullOrWhiteSpace(fields[7]))
        {
            motd.Extra.Add(new MotdChat { Text = "\n" });
            motd.Extra.AddRange(MotdText.FromLegacy(fields[7]).Extra);
        }

        return new PingResult
        {
            Query = query,
            Host = host,
            Port = port,
            Edition = PingEdition.Bedrock,
            VersionName = fields[3].Trim(),
            Protocol = int.TryParse(fields[2], out var protocol) ? protocol : 0,
            Online = int.TryParse(fields[4], out var online) ? online : 0,
            Max = int.TryParse(fields[5], out var max) ? max : 0,
            GameMode = fields.Length > 8 && !string.IsNullOrWhiteSpace(fields[8]) ? fields[8].Trim() : null,
            Description = motd,
            PingMs = pingMs
        };
    }
}
