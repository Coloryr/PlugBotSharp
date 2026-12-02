using System.Text;

namespace McPingPlugin.Ping;

/// <summary>
/// 查询失败的原因
/// </summary>
public enum PingFailureReason
{
    /// <summary>
    /// 地址不合法
    /// </summary>
    InvalidAddress,
    /// <summary>
    /// 域名解析不出来
    /// </summary>
    Resolve,
    /// <summary>
    /// 连接被拒绝
    /// </summary>
    Refused,
    /// <summary>
    /// 连接超时
    /// </summary>
    Timeout,
    /// <summary>
    /// 协议对不上 / 响应看不懂
    /// </summary>
    Protocol,
    /// <summary>
    /// Java 和基岩版都没问到
    /// </summary>
    Unreachable
}

/// <summary>
/// 查询失败的异常，Reason 用来给用户不一样的提示
/// </summary>
public sealed class PingException : Exception
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="reason">失败原因</param>
    /// <param name="message">给人看的说明</param>
    public PingException(PingFailureReason reason, string message) : base(message)
    {
        Reason = reason;
    }

    /// <summary>
    /// 失败原因
    /// </summary>
    public PingFailureReason Reason { get; }
}

/// <summary>
/// 服务器版本
/// </summary>
public enum PingEdition
{
    /// <summary>
    /// Java 版
    /// </summary>
    Java,
    /// <summary>
    /// 基岩版
    /// </summary>
    Bedrock
}

/// <summary>
/// 一次查询的结果，图片渲染和文本摘要都从这里取
/// </summary>
public sealed class PingResult
{
    /// <summary>
    /// 用户输入的地址（SRV 解析前的原始地址）
    /// </summary>
    public required string Query { get; init; }

    /// <summary>
    /// 实际连上的主机，SRV 解析后可能和 Query 不一样
    /// </summary>
    public required string Host { get; init; }

    /// <summary>
    /// 实际连上的端口
    /// </summary>
    public required int Port { get; init; }

    /// <summary>
    /// 是 Java 版还是基岩版
    /// </summary>
    public PingEdition Edition { get; init; }

    /// <summary>
    /// 版本名
    /// </summary>
    public string? VersionName { get; init; }

    /// <summary>
    /// 协议号
    /// </summary>
    public int Protocol { get; init; }

    /// <summary>
    /// 在线人数
    /// </summary>
    public int Online { get; init; }

    /// <summary>
    /// 最大人数
    /// </summary>
    public int Max { get; init; }

    /// <summary>
    /// 基岩版的游戏模式
    /// </summary>
    public string? GameMode { get; init; }

    /// <summary>
    /// 模组数量，Java 版才有
    /// </summary>
    public int ModCount { get; init; }

    /// <summary>
    /// 在线玩家名，服务端返回才有
    /// </summary>
    public IReadOnlyList<string> PlayerNames { get; init; } = [];

    /// <summary>
    /// MOTD
    /// </summary>
    public required MotdChat Description { get; init; }

    /// <summary>
    /// 服务端图标（PNG 原始字节），没有就是 null
    /// </summary>
    public byte[]? Favicon { get; init; }

    /// <summary>
    /// 握手耗时（毫秒）
    /// </summary>
    public int PingMs { get; init; }

    /// <summary>
    /// 展示用的地址：SRV 换过目标时把原始地址也带上
    /// </summary>
    public string DisplayAddress => Query.Trim();

    /// <summary>
    /// 纯文本摘要，图片生成失败或者开了纯文本模式时用
    /// </summary>
    /// <returns>多行文本</returns>
    public string ToTextSummary()
    {
        var builder = new StringBuilder();

        builder.Append("服务器 ").Append(DisplayAddress);

        // SRV 把请求转到了别的目标，把实际连的地址也写出来
        if (!string.Equals(DisplayAddress, $"{Host}:{Port}", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(DisplayAddress, Host, StringComparison.OrdinalIgnoreCase))
        {
            builder.Append("（").Append(Host).Append(':').Append(Port).Append('）');
        }

        var edition = Edition == PingEdition.Java ? "Java 版" : "基岩版";

        builder.AppendLine().Append("类型：").Append(edition).Append("，耗时 ").Append(PingMs).Append("ms");

        var motd = MotdText.ToPlain(Description);

        if (motd.Length > 0)
        {
            builder.AppendLine().Append("MOTD：").Append(motd.Replace("\n", " / "));
        }

        builder.AppendLine().Append("在线：").Append(Online).Append('/').Append(Max);

        if (!string.IsNullOrWhiteSpace(VersionName))
        {
            builder.AppendLine().Append("版本：").Append(VersionName);

            if (Protocol > 0)
            {
                builder.Append("（协议 ").Append(Protocol).Append('）');
            }
        }

        if (!string.IsNullOrWhiteSpace(GameMode))
        {
            builder.AppendLine().Append("模式：").Append(GameMode);
        }

        if (ModCount > 0)
        {
            builder.AppendLine().Append("模组：").Append(ModCount).Append(" 个");
        }

        if (PlayerNames.Count > 0)
        {
            builder.AppendLine().Append("玩家：").Append(string.Join("、", PlayerNames.Take(10)));

            if (PlayerNames.Count > 10)
            {
                builder.Append(" 等 ").Append(PlayerNames.Count).Append(" 人");
            }
        }

        return builder.ToString();
    }
}
