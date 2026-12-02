using PlugBotSharp.Api.Messages;

namespace SystemInfoPlugin;

/// <summary>
/// 解析出来的主题
/// </summary>
public enum SysInfoTopic
{
    /// <summary>
    /// 不是本插件的命令
    /// </summary>
    None,
    /// <summary>
    /// 完整报告
    /// </summary>
    Full,
    /// <summary>
    /// CPU
    /// </summary>
    Cpu,
    /// <summary>
    /// 内存
    /// </summary>
    Memory,
    /// <summary>
    /// 磁盘
    /// </summary>
    Disk,
    /// <summary>
    /// 网络
    /// </summary>
    Network,
    /// <summary>
    /// 操作系统
    /// </summary>
    Os,
    /// <summary>
    /// 进程 / 宿主
    /// </summary>
    Bot,
    /// <summary>
    /// 帮助
    /// </summary>
    Help,
    /// <summary>
    /// 参数不对
    /// </summary>
    Invalid
}

/// <summary>
/// 解析出来的命令
/// </summary>
/// <param name="Topic">主题</param>
/// <param name="Message">参数不对时要回的内容</param>
public readonly record struct SysInfoCommand(SysInfoTopic Topic, string Message = "")
{
    /// <summary>
    /// 是不是本插件的命令
    /// </summary>
    public bool IsCommand => Topic != SysInfoTopic.None;
}

/// <summary>
/// 把一条消息解析成命令：命令头 + 主题
/// </summary>
public static class SysInfoCommandParser
{
    private static readonly Dictionary<string, SysInfoTopic> Topics = new(StringComparer.OrdinalIgnoreCase)
    {
        ["all"] = SysInfoTopic.Full,
        ["full"] = SysInfoTopic.Full,
        ["info"] = SysInfoTopic.Full,
        ["status"] = SysInfoTopic.Full,
        ["全部"] = SysInfoTopic.Full,
        ["状态"] = SysInfoTopic.Full,
        ["信息"] = SysInfoTopic.Full,
        ["概要"] = SysInfoTopic.Full,

        ["cpu"] = SysInfoTopic.Cpu,
        ["processor"] = SysInfoTopic.Cpu,
        ["处理器"] = SysInfoTopic.Cpu,
        ["性能"] = SysInfoTopic.Cpu,

        ["mem"] = SysInfoTopic.Memory,
        ["memory"] = SysInfoTopic.Memory,
        ["ram"] = SysInfoTopic.Memory,
        ["内存"] = SysInfoTopic.Memory,

        ["disk"] = SysInfoTopic.Disk,
        ["disks"] = SysInfoTopic.Disk,
        ["storage"] = SysInfoTopic.Disk,
        ["磁盘"] = SysInfoTopic.Disk,
        ["硬盘"] = SysInfoTopic.Disk,
        ["空间"] = SysInfoTopic.Disk,

        ["net"] = SysInfoTopic.Network,
        ["network"] = SysInfoTopic.Network,
        ["网络"] = SysInfoTopic.Network,
        ["网卡"] = SysInfoTopic.Network,

        ["os"] = SysInfoTopic.Os,
        ["system"] = SysInfoTopic.Os,
        ["系统"] = SysInfoTopic.Os,

        ["bot"] = SysInfoTopic.Bot,
        ["proc"] = SysInfoTopic.Bot,
        ["process"] = SysInfoTopic.Bot,
        ["runtime"] = SysInfoTopic.Bot,
        ["进程"] = SysInfoTopic.Bot,
        ["运行"] = SysInfoTopic.Bot,
        ["宿主"] = SysInfoTopic.Bot,

        ["help"] = SysInfoTopic.Help,
        ["?"] = SysInfoTopic.Help,
        ["？"] = SysInfoTopic.Help,
        ["帮助"] = SysInfoTopic.Help,
        ["用法"] = SysInfoTopic.Help
    };

    /// <summary>
    /// 解析命令
    /// </summary>
    /// <param name="text">消息文本</param>
    /// <param name="heads">命令头，可以是多个</param>
    /// <returns>解析结果</returns>
    public static SysInfoCommand Parse(string? text, IReadOnlyList<string>? heads)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        var content = text.Trim();
        var head = MatchHead(content, heads);

        if (head is null)
        {
            return default;
        }

        var rest = content[head.Length..].Trim();

        if (rest.Length == 0)
        {
            return new SysInfoCommand(SysInfoTopic.Full);
        }

        var tokens = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (tokens.Length > 1)
        {
            return new SysInfoCommand(SysInfoTopic.Invalid, $"参数太多了\n{Usage(head)}");
        }

        var token = tokens[0];

        if (!Topics.TryGetValue(token, out var topic) && token.Length > 1 && token[^1] is '?' or '？')
        {
            Topics.TryGetValue(token[..^1], out topic);
        }

        if (topic == SysInfoTopic.None)
        {
            return new SysInfoCommand(SysInfoTopic.Invalid, $"不认识主题「{token}」\n{Usage(head)}");
        }

        return new SysInfoCommand(topic);
    }

    /// <summary>
    /// 用法说明
    /// </summary>
    /// <param name="head">命令头</param>
    /// <returns>说明文本</returns>
    public static string Usage(string head)
    {
        return $"""
            用法：{head} [主题]
            主题：all 全部 / cpu 处理器 / mem 内存 / disk 磁盘 / net 网络 / os 系统 / bot 进程 / help 帮助
            例：{head} cpu
            """;
    }

    /// <summary>
    /// 找匹配的命令头；有包含关系时取最长的那个，/sysinfo2 这种不算
    /// </summary>
    private static string? MatchHead(string text, IReadOnlyList<string>? heads)
    {
        string? best = null;

        foreach (var raw in heads ?? [])
        {
            var head = raw?.Trim();

            if (string.IsNullOrEmpty(head) || !text.StartsWith(head, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (text.Length > head.Length && !char.IsWhiteSpace(text[head.Length]))
            {
                continue;
            }

            if (best is null || head.Length > best.Length)
            {
                best = head;
            }
        }

        return best;
    }
}

/// <summary>
/// 消息文本处理
/// </summary>
public static class SysInfoText
{
    /// <summary>
    /// 把一条消息摊成文本：@ 和图片不算内容，列表递归拼起来
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>纯文本</returns>
    public static string Extract(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(Extract)),
            _ => ""
        };
    }
}
