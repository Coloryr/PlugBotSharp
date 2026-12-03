using McPingPlugin.Ping;
using PlugBotSharp.Api.Messages;

namespace McPingPlugin;

/// <summary>
/// 一条命令要干什么
/// </summary>
public enum McPingCommandKind
{
    /// <summary>
    /// 不是本插件的命令
    /// </summary>
    None,
    /// <summary>
    /// 只回用法
    /// </summary>
    Help,
    /// <summary>
    /// 查一个服务器
    /// </summary>
    Query,
    /// <summary>
    /// 参数不对
    /// </summary>
    Invalid
}

/// <summary>
/// 解析出来的命令
/// </summary>
public readonly record struct McPingCommand(McPingCommandKind Kind, string Address = "", string Message = "")
{
    /// <summary>
    /// 是不是本插件的命令
    /// </summary>
    public bool IsCommand => Kind != McPingCommandKind.None;
}

/// <summary>
/// 把一条消息解析成命令
/// </summary>
public static class McPingCommandParser
{
    /// <summary>
    /// 解析命令
    /// </summary>
    /// <param name="text">消息文本</param>
    /// <param name="head">命令头，比如 /mc</param>
    /// <param name="defaultServer">默认服务器</param>
    /// <param name="help">自定义帮助信息，空就用内置</param>
    /// <returns>解析结果</returns>
    public static McPingCommand Parse(string? text, string? head, string? defaultServer, string? help = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new McPingCommand(McPingCommandKind.None);
        }

        var prefix = string.IsNullOrWhiteSpace(head) ? "/mc" : head.Trim();
        var content = text.Trim();

        if (!content.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return new McPingCommand(McPingCommandKind.None);
        }

        var rest = content[prefix.Length..];

        // /mcping 不能当成 /mc 的命令
        if (rest.Length > 0 && !char.IsWhiteSpace(rest[0]))
        {
            return new McPingCommand(McPingCommandKind.None);
        }

        var args = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (args.Length == 0)
        {
            return string.IsNullOrWhiteSpace(defaultServer)
                ? Help(prefix, help)
                : Query(defaultServer.Trim());
        }

        if (args.Length == 1)
        {
            // 借解析结果把全角冒号 / 全角数字换成半角，顺手补上 IPv6 的方括号
            if (!ServerAddress.TryParse(args[0], out var single))
            {
                return Invalid($"地址 {args[0]} 不合法", prefix, help);
            }

            return Query(single.Display);
        }

        if (args.Length == 2)
        {
            // 第二个参数是端口，IPv6 要补方括号；「地址： 端口」结尾那个冒号先去掉
            var host = args[0];

            if (host.EndsWith('：') || (host.EndsWith(':') && host.IndexOf(':') == host.Length - 1))
            {
                host = host[..^1];
            }

            if (host.Length == 0)
            {
                return Invalid($"地址 {args[0]} 不合法", prefix, help);
            }

            var address = $"{(host.Contains(':') ? $"[{host}]" : host)}:{args[1]}";

            // 借解析结果把全角冒号 / 全角数字换成半角，回出去的地址才是干净的
            if (!ServerAddress.TryParse(address, out var parsed))
            {
                return Invalid($"地址 {address} 不合法", prefix, help);
            }

            return Query(parsed.Display);
        }

        return Invalid("参数太多", prefix, help);
    }

    /// <summary>
    /// 把一条消息摊成文本，@、图片这些不算内容，列表就递归拼起来
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>纯文本</returns>
    public static string ExtractText(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(ExtractText)),
            _ => ""
        };
    }

    /// <summary>
    /// 用法说明
    /// </summary>
    /// <param name="prefix">命令头</param>
    /// <param name="defaultServer">默认服务器</param>
    /// <returns>说明文本</returns>
    public static string HelpText(string prefix, string? defaultServer, string? help = null)
    {
        if (!string.IsNullOrWhiteSpace(help))
        {
            return help;
        }

        var text = $"""
            用法：{prefix} <地址>[:端口]
            例：{prefix} mc.example.com
            例：{prefix} play.example.com:25566
            支持 Java 版和基岩版，Java 版会自动查 SRV 记录
            冒号写中文「：」也认，也可以空格分开写成 {prefix} 地址 端口
            """;

        if (!string.IsNullOrWhiteSpace(defaultServer))
        {
            text += $"\n只发 {prefix} 时查询默认服务器：{defaultServer.Trim()}";
        }

        return text;
    }

    /// <summary>
    /// 拼一个用法命令
    /// </summary>
    private static McPingCommand Help(string prefix, string? help)
    {
        return new McPingCommand(McPingCommandKind.Help, Message: HelpText(prefix, null, help));
    }

    /// <summary>
    /// 拼一个查询命令
    /// </summary>
    private static McPingCommand Query(string address)
    {
        return new McPingCommand(McPingCommandKind.Query, address);
    }

    /// <summary>
    /// 拼一个参数错误
    /// </summary>
    private static McPingCommand Invalid(string message, string prefix, string? help)
    {
        return new McPingCommand(McPingCommandKind.Invalid, Message: $"{message}\n{HelpText(prefix, null, help)}");
    }
}