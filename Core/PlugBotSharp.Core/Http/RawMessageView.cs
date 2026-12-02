using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core.Components;

namespace PlugBotSharp.Core.Http;

/// <summary>
/// 找代理把 RawMessage 渲染成 HTML：优先生成这条消息的实例，再找代理，最后按名字问所有代理
/// </summary>
internal static class RawMessageView
{
    private static readonly Logger Log = LogManager.GetLogger(nameof(RawMessageView));

    /// <summary>
    /// 渲染一条消息，不是 RawMessage 或者代理不认的时候返回 null
    /// </summary>
    /// <param name="message">消息</param>
    /// <param name="uuid">实例 uuid，调试注入时是假的</param>
    /// <param name="proxyId">代理组件 id</param>
    public static string? Render(BaseMessage message, Guid uuid = default, string? proxyId = null)
    {
        if (message is not RawMessage raw)
        {
            return null;
        }

        if (uuid != Guid.Empty
            && InstanceManager.TryGetObject(uuid, out var instance)
            && instance is IRawMessageView instanceView
            && TryRender(instanceView, raw, uuid.ToString()) is { } instanceHtml)
        {
            return instanceHtml;
        }

        if (!string.IsNullOrEmpty(proxyId)
            && ComponentManager.FindObject(proxyId) is IRawMessageView proxyView
            && TryRender(proxyView, raw, proxyId) is { } proxyHtml)
        {
            return proxyHtml;
        }

        // 调试注入的 RawMessage 没有真实代理，按 RawMessage.Name 挨个问
        foreach (var pair in ComponentManager.Proxys)
        {
            if (pair.Value.Proxy is IRawMessageView view && TryRender(view, raw, pair.Key) is { } html)
            {
                return html;
            }
        }

        return null;
    }

    /// <summary>
    /// 调组件的渲染方法，组件抛异常只记日志，不影响调试面板
    /// </summary>
    private static string? TryRender(IRawMessageView view, RawMessage message, string owner)
    {
        try
        {
            var html = view.Render(message);

            return string.IsNullOrWhiteSpace(html) ? null : html;
        }
        catch (Exception e)
        {
            Log.Warn(e, "RawMessage 渲染失败：" + owner);

            return null;
        }
    }
}
