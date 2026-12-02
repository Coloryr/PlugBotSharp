using System.Buffers.Binary;
using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// Minecraft 的底层协议：VarInt、字符串、握手包、状态请求包
/// </summary>
public static class MinecraftProtocol
{
    /// <summary>
    /// Java 版默认端口
    /// </summary>
    public const int JavaDefaultPort = 25565;

    /// <summary>
    /// 基岩版默认端口
    /// </summary>
    public const int BedrockDefaultPort = 19132;

    /// <summary>
    /// 握手用的协议号。状态查询不看版本，随便挑一个服务端都认的
    /// </summary>
    public const int StatusProtocolVersion = 754;

    /// <summary>
    /// 单个响应包的大小上限，防止被喂垃圾数据
    /// </summary>
    public const int MaxPacketSize = 4 * 1024 * 1024;

    /// <summary>
    /// 把整数编成 VarInt
    /// </summary>
    /// <param name="value">整数</param>
    /// <returns>编码后的字节</returns>
    public static byte[] VarInt(int value)
    {
        var buffer = new byte[5];
        var count = 0;

        while ((value & ~0x7F) != 0)
        {
            buffer[count++] = (byte)((value & 0x7F) | 0x80);
            value = (int)((uint)value >> 7);
        }

        buffer[count++] = (byte)value;

        return buffer[..count];
    }

    /// <summary>
    /// 往流里写一个 VarInt
    /// </summary>
    /// <param name="stream">目标流</param>
    /// <param name="value">整数</param>
    public static void WriteVarInt(Stream stream, int value)
    {
        stream.Write(VarInt(value));
    }

    /// <summary>
    /// 从缓冲区里读一个 VarInt
    /// </summary>
    /// <param name="data">缓冲区</param>
    /// <param name="offset">读到的位置</param>
    /// <returns>读出来的整数</returns>
    public static int ReadVarInt(ReadOnlySpan<byte> data, ref int offset)
    {
        var value = 0;
        var shift = 0;

        while (true)
        {
            if (offset >= data.Length)
            {
                throw new PingException(PingFailureReason.Protocol, "数据提前结束");
            }

            var current = data[offset++];
            value |= (current & 0x7F) << shift;

            if ((current & 0x80) == 0)
            {
                return value;
            }

            shift += 7;

            if (shift > 35)
            {
                throw new PingException(PingFailureReason.Protocol, "VarInt 超出范围");
            }
        }
    }

    /// <summary>
    /// 从缓冲区里读一个 UTF-8 字符串
    /// </summary>
    /// <param name="data">缓冲区</param>
    /// <param name="offset">读到的位置</param>
    /// <returns>字符串</returns>
    public static string ReadString(ReadOnlySpan<byte> data, ref int offset)
    {
        var length = ReadVarInt(data, ref offset);

        if (length < 0 || offset + length > data.Length)
        {
            throw new PingException(PingFailureReason.Protocol, "字符串长度超出数据范围");
        }

        var text = Encoding.UTF8.GetString(data.Slice(offset, length));
        offset += length;

        return text;
    }

    /// <summary>
    /// 从流里读一个 VarInt
    /// </summary>
    /// <param name="stream">来源流</param>
    /// <param name="token">取消令牌</param>
    /// <returns>读出来的整数</returns>
    public static async Task<int> ReadVarIntAsync(Stream stream, CancellationToken token)
    {
        var value = 0;
        var shift = 0;
        var buffer = new byte[1];

        while (true)
        {
            await stream.ReadExactlyAsync(buffer, token).ConfigureAwait(false);

            var current = buffer[0];
            value |= (current & 0x7F) << shift;

            if ((current & 0x80) == 0)
            {
                return value;
            }

            shift += 7;

            if (shift > 35)
            {
                throw new PingException(PingFailureReason.Protocol, "VarInt 超出范围");
            }
        }
    }

    /// <summary>
    /// 读一个长度前缀的数据包
    /// </summary>
    /// <param name="stream">来源流</param>
    /// <param name="token">取消令牌</param>
    /// <returns>包体（不含长度前缀）</returns>
    public static async Task<byte[]> ReadPacketAsync(Stream stream, CancellationToken token)
    {
        var length = await ReadVarIntAsync(stream, token).ConfigureAwait(false);

        if (length <= 0 || length > MaxPacketSize)
        {
            throw new PingException(PingFailureReason.Protocol, $"响应包长度异常：{length}");
        }

        var buffer = new byte[length];
        await stream.ReadExactlyAsync(buffer, token).ConfigureAwait(false);

        return buffer;
    }

    /// <summary>
    /// 拼握手包：协议号 + 地址 + 端口 + 下一阶段（1 = 状态查询）
    /// </summary>
    /// <param name="host">握手地址，SRV 解析前的主机名</param>
    /// <param name="port">端口</param>
    /// <param name="protocol">协议号</param>
    /// <returns>完整的包（带长度前缀）</returns>
    public static byte[] BuildHandshake(string host, int port, int protocol = StatusProtocolVersion)
    {
        var hostBytes = Encoding.UTF8.GetBytes(host);

        using var body = new MemoryStream();
        WriteVarInt(body, 0x00);
        WriteVarInt(body, protocol);
        WriteVarInt(body, hostBytes.Length);
        body.Write(hostBytes);

        var portBytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(portBytes, (ushort)port);
        body.Write(portBytes);
        WriteVarInt(body, 1);

        var payload = body.ToArray();

        using var packet = new MemoryStream();
        packet.Write(VarInt(payload.Length));
        packet.Write(payload);

        return packet.ToArray();
    }

    /// <summary>
    /// 状态请求包：长度 1，包 id 0
    /// </summary>
    /// <returns>完整的包</returns>
    public static byte[] BuildStatusRequest() => [0x01, 0x00];
}
