using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// 一条 SRV 记录
/// </summary>
public sealed record SrvRecord(string Target, int Port, int Priority, int Weight);

/// <summary>
/// 自己实现的 SRV 查询：先问本机 DNS，失败再问公共 DNS。
/// 只用来查 _minecraft._tcp，够用就行
/// </summary>
public static class SrvResolver
{
    /// <summary>
    /// 查 _minecraft._tcp.{host} 的 SRV 记录
    /// </summary>
    /// <param name="host">服务器域名</param>
    /// <param name="timeoutMs">超时毫秒</param>
    /// <param name="token">取消令牌</param>
    /// <returns>挑好的记录，没有就是 null</returns>
    public static async Task<SrvRecord?> ResolveAsync(string host, int timeoutMs, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var name = $"_minecraft._tcp.{host.Trim().TrimEnd('.')}";
        var servers = GetDnsServers();

        foreach (var server in servers)
        {
            if (token.IsCancellationRequested)
            {
                return null;
            }

            try
            {
                var records = await QueryAsync(server, name, timeoutMs, token).ConfigureAwait(false);

                if (records.Count > 0)
                {
                    return Pick(records);
                }

                return null;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return null;
            }
            catch
            {
                // 这个 DNS 不通，换下一个
            }
        }

        return null;
    }

    /// <summary>
    /// 按 RFC 2782 挑：优先级最低的一组里按权重随机
    /// </summary>
    /// <param name="records">候选记录</param>
    /// <returns>挑出来的记录</returns>
    public static SrvRecord Pick(IReadOnlyList<SrvRecord> records)
    {
        var priority = records.Min(record => record.Priority);
        var candidates = records.Where(record => record.Priority == priority).ToArray();

        if (candidates.Length == 1)
        {
            return candidates[0];
        }

        var total = candidates.Sum(record => Math.Max(record.Weight, 0));

        if (total <= 0)
        {
            return candidates[0];
        }

        var roll = Random.Shared.Next(total);

        foreach (var candidate in candidates)
        {
            roll -= Math.Max(candidate.Weight, 0);

            if (roll < 0)
            {
                return candidate;
            }
        }

        return candidates[^1];
    }

    /// <summary>
    /// 往一个 DNS 服务器发查询
    /// </summary>
    private static async Task<List<SrvRecord>> QueryAsync(IPAddress server, string name, int timeoutMs,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);

        var id = (ushort)Random.Shared.Next(0, ushort.MaxValue);
        var query = BuildQuery(id, name);

        using var udp = new UdpClient(server.AddressFamily);
        udp.Connect(new IPEndPoint(server, 53));

        await udp.SendAsync(query, query.Length).WaitAsync(timeout.Token).ConfigureAwait(false);

        using var timeout2 = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout2.CancelAfter(timeoutMs);

        var response = (await udp.ReceiveAsync(timeout2.Token).ConfigureAwait(false)).Buffer;

        return Parse(id, response);
    }

    /// <summary>
    /// 拼 DNS 查询包，问 A 记录以外只问 SRV
    /// </summary>
    private static byte[] BuildQuery(ushort id, string name)
    {
        using var stream = new MemoryStream();

        WriteUInt16(stream, id);
        WriteUInt16(stream, 0x0100); // 递归查询
        WriteUInt16(stream, 1);      // 问题数
        WriteUInt16(stream, 0);      // 回答数
        WriteUInt16(stream, 0);      // 授权数
        WriteUInt16(stream, 0);      // 附加数

        foreach (var label in name.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var bytes = Encoding.ASCII.GetBytes(label);

            if (bytes.Length > 63)
            {
                throw new ArgumentException("DNS 标签太长", nameof(name));
            }

            stream.WriteByte((byte)bytes.Length);
            stream.Write(bytes);
        }

        stream.WriteByte(0);
        WriteUInt16(stream, 33); // SRV
        WriteUInt16(stream, 1);  // IN

        return stream.ToArray();
    }

    /// <summary>
    /// 解析 DNS 响应
    /// </summary>
    private static List<SrvRecord> Parse(ushort id, byte[] data)
    {
        var records = new List<SrvRecord>();

        if (data.Length < 12)
        {
            return records;
        }

        if (BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(0, 2)) != id)
        {
            return records;
        }

        var flags = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(2, 2));

        if ((flags & 0x000F) != 0)
        {
            // RCODE 不是 0，域名不存在之类
            return records;
        }

        var questions = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4, 2));
        var answers = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(6, 2));
        var offset = 12;

        for (var i = 0; i < questions; i++)
        {
            ReadName(data, ref offset);
            offset += 4;
        }

        for (var i = 0; i < answers && offset + 10 <= data.Length; i++)
        {
            ReadName(data, ref offset);

            var type = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
            var klass = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 2, 2));
            var length = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 8, 2));
            offset += 10;

            if (offset + length > data.Length)
            {
                break;
            }

            if (type == 33 && klass == 1 && length >= 7)
            {
                var priority = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
                var weight = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 2, 2));
                var port = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 4, 2));
                var targetOffset = offset + 6;
                var target = ReadName(data, ref targetOffset);

                if (!string.IsNullOrWhiteSpace(target))
                {
                    records.Add(new SrvRecord(target.TrimEnd('.'), port, priority, weight));
                }
            }

            offset += length;
        }

        return records;
    }

    /// <summary>
    /// 读一个域名，支持压缩指针
    /// </summary>
    private static string ReadName(byte[] data, ref int offset)
    {
        var builder = new StringBuilder();
        var jumps = 0;
        var position = offset;

        while (true)
        {
            if (position >= data.Length || jumps > 16)
            {
                break;
            }

            var length = data[position];

            if (length == 0)
            {
                position++;

                if (jumps == 0)
                {
                    offset = position;
                }

                break;
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (position + 1 >= data.Length)
                {
                    break;
                }

                var pointer = ((length & 0x3F) << 8) | data[position + 1];

                if (jumps == 0)
                {
                    offset = position + 2;
                }

                position = pointer;
                jumps++;
                continue;
            }

            if (position + 1 + length > data.Length)
            {
                break;
            }

            if (builder.Length > 0)
            {
                builder.Append('.');
            }

            builder.Append(Encoding.ASCII.GetString(data, position + 1, length));
            position += 1 + length;
        }

        return builder.ToString();
    }

    /// <summary>
    /// 本机配置的 DNS，一个都没有就用公共 DNS 兜底
    /// </summary>
    private static IReadOnlyList<IPAddress> GetDnsServers()
    {
        var servers = new List<IPAddress>();

        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                foreach (var address in adapter.GetIPProperties().DnsAddresses)
                {
                    if (address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6
                        && !address.IsIPv6LinkLocal
                        && !servers.Contains(address))
                    {
                        servers.Add(address);
                    }
                }
            }
        }
        catch
        {
            // 拿不到网卡信息，走下面的兜底
        }

        if (servers.Count == 0)
        {
            servers.Add(IPAddress.Parse("8.8.8.8"));
            servers.Add(IPAddress.Parse("1.1.1.1"));
        }

        return servers;
    }

    /// <summary>
    /// 写一个大端 16 位整数
    /// </summary>
    private static void WriteUInt16(Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        stream.Write(buffer);
    }
}
