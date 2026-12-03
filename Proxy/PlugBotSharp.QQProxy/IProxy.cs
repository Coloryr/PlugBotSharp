using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.QQProxy;

public interface IProxy
{
    /// <summary>
    /// 设置访问凭证
    /// </summary>
    public void SetToken(string? token);

    /// <summary>
    /// 停止代理
    /// </summary>
    public void Stop();

    /// <summary>
    /// 发送消息
    /// </summary>
    /// <param name="target">群 openid 或用户 openid</param>
    /// <param name="scene">会话类型</param>
    /// <param name="message">消息</param>
    /// <param name="replyId">被动回复的消息 id，主动发送传 null</param>
    /// <param name="sequence">回复序号</param>
    /// <param name="replyEventId">被动回复的事件 id，回复进群这类事件时填</param>
    public Task<SendResult> Send(string target, MessageScene scene, BaseMessage message, string? replyId,
        int sequence, string? replyEventId = null);
}
