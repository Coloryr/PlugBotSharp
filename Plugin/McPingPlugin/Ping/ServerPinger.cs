using System.Net;

namespace McPingPlugin.Ping;

/// <summary>
/// 查询时的开关，插件从配置里拼出来
/// </summary>
public sealed record PingSettings
{
    /// <summary>
    /// 单次连接超时（毫秒）
    /// </summary>
    public int TimeoutMs { get; init; } = 5000;

    /// <summary>
    /// 是否查 _minecraft._tcp 的 SRV 记录
    /// </summary>
    public bool EnableSrv { get; init; } = true;

    /// <summary>
    /// 是否在 Java 版失败后试基岩版
    /// </summary>
    public bool EnableBedrock { get; init; } = true;

    /// <summary>
    /// 是否在 Java 版失败后试 1.6 的旧版查询
    /// </summary>
    public bool EnableLegacy { get; init; } = true;
}

/// <summary>
/// 查询入口：地址解析、SRV、Java 现代 / 旧版、基岩版按顺序试，全失败才报错
/// </summary>
public sealed class ServerPinger
{
    /// <summary>
    /// 兜底尝试的最长超时（毫秒）
    /// </summary>
    private const int MaxFallbackTimeoutMs = 3000;

    /// <summary>
    /// 查一个服务器
    /// </summary>
    /// <param name="input">用户输入，比如 mc.example.com、mc.example.com:25566</param>
    /// <param name="settings">查询开关</param>
    /// <param name="token">取消令牌</param>
    /// <returns>查询结果</returns>
    public async Task<PingResult> PingAsync(string input, PingSettings? settings = null, CancellationToken token = default)
    {
        if (!ServerAddress.TryParse(input, out var address))
        {
            throw new PingException(PingFailureReason.InvalidAddress, $"地址 {input} 不合法");
        }

        settings ??= new PingSettings();

        var query = input.Trim();
        var connectHost = address.Host;
        var port = address.JavaPort;
        var errors = new List<string>();
        PingFailureReason? firstReason = null;

        // 没写端口、也不是 IP 的时候才查 SRV，和客户端行为一致
        if (settings.EnableSrv && address.Port is null && !IPAddress.TryParse(address.Host, out _))
        {
            try
            {
                var record = await SrvResolver.ResolveAsync(address.Host, settings.TimeoutMs, token)
                    .ConfigureAwait(false);

                if (record is not null)
                {
                    connectHost = record.Target;
                    port = record.Port;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                errors.Add($"SRV：{e.Message}");
            }
        }

        // Java 版，1.7 及以后
        try
        {
            return await JavaPinger
                .PingAsync(connectHost, port, address.Host, query, settings.TimeoutMs, token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            errors.Add($"Java：{e.Message}");
            firstReason = (e as PingException)?.Reason;
        }

        // Java 版，1.6 及以前。只有现代查询是「连上了但看不懂」时才试，
        // 连不上 / 超时的直接跳过，免得每个失败查询都多等一个超时
        if (settings.EnableLegacy && firstReason is PingFailureReason.Protocol)
        {
            try
            {
                return await JavaPinger
                    .PingLegacyAsync(connectHost, port, query, settings.TimeoutMs, token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                errors.Add($"旧版：{e.Message}");
            }
        }

        // 基岩版
        if (settings.EnableBedrock)
        {
            foreach (var bedrockPort in GetBedrockPorts(address.Port))
            {
                try
                {
                    // 兜底尝试不用等满，基岩版服务器要回早就回了
                    var timeout = Math.Min(settings.TimeoutMs, MaxFallbackTimeoutMs);

                    return await BedrockPinger
                        .PingAsync(connectHost, bedrockPort, query, timeout, token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    errors.Add($"基岩版 {bedrockPort}：{e.Message}");
                }
            }
        }

        throw new PingException(firstReason ?? PingFailureReason.Unreachable,
            string.Join("；", errors.Distinct()));
    }

    /// <summary>
    /// 基岩版要试的端口：用户写了端口就先试那个，再补默认的 19132
    /// </summary>
    private static IEnumerable<int> GetBedrockPorts(int? declaredPort)
    {
        if (declaredPort is { } port)
        {
            yield return port;

            if (port != MinecraftProtocol.BedrockDefaultPort)
            {
                yield return MinecraftProtocol.BedrockDefaultPort;
            }

            yield break;
        }

        yield return MinecraftProtocol.BedrockDefaultPort;
    }
}