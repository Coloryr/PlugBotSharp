using System.Net.Http.Json;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 发送消息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="target">群openid或用户openid</param>
    /// <param name="scene">会话类型</param>
    /// <param name="message">通用消息</param>
    /// <param name="replyId">被动回复的消息 id，主动发送传 null</param>
    /// <param name="sequence">回复序号</param>
    /// <param name="replyEventId">被动回复的事件 id，回复进群这类事件时填，和 replyId 二选一</param>
    public static Task<SendResult> Send(string token, string target, MessageScene scene,
        BaseMessage message, string? replyId, int sequence, string? replyEventId = null)
    {
        return SendItem(token, target, scene, message, replyId, sequence, QQMessage.FindReplyId(message),
            replyEventId);
    }

    /// <summary>
    /// 发一条消息，图片先上传再按file_info发
    /// </summary>
    private static async Task<SendResult> SendItem(string token, string target, MessageScene scene,
        BaseMessage message, string? replyId, int sequence, string? quoted, string? replyEventId)
    {
        SendGroupMessageObj? obj;

        if (message is ImageMessage or ImageUrlMessage or ImageFileMessage)
        {
            var fileInfo = await UploadImage(token, target, scene, message);

            LibMain.Logger.Debug($"上传 {message.Type} 结果: {(string.IsNullOrEmpty(fileInfo) ? "失败" : "ok")}");

            if (string.IsNullOrEmpty(fileInfo))
            {
                return new SendResult(null, 0);
            }

            obj = new SendGroupMessageObj
            {
                MsgType = 7,
                Content = "",
                Media = new MediaInfoObj { FileInfo = fileInfo }
            };
        }
        else
        {
            obj = QQMessage.From(message, replyId, replyEventId, sequence);
        }

        if (obj is null)
        {
            throw new NotSupportedException(message.Type.ToString());
        }

        obj.MsgId = replyId;
        // 回复事件时用 event_id，平台按它认被动回复
        obj.EventId = replyEventId;
        obj.MsgSeq = sequence;

        if (!string.IsNullOrEmpty(quoted))
        {
            obj.MessageReference = new MessageReferenceObj { MessageId = quoted };
        }

        var (res, code) = await SendPayload(token, target, scene, obj);

        return new SendResult(res, code);
    }


    /// <summary>
    /// 按群聊 / 单聊发出去，带出错误码
    /// </summary>
    private static Task<(SendGroupMessageResObj? Data, long Code)> SendPayload(string token, string target,
        MessageScene scene, SendGroupMessageObj obj)
    {
        return scene == MessageScene.Group
            ? Post(token, $"v2/groups/{target}/messages", obj, QQJsonContext.Default.SendGroupMessageObj,
                QQJsonContext.Default.SendGroupMessageResObj)
            : Post(token, $"v2/users/{target}/messages", obj, QQJsonContext.Default.SendGroupMessageObj,
                QQJsonContext.Default.SendGroupMessageResObj);
    }

    /// <summary>
    /// 上传图片，返回发消息要用的file_info
    /// </summary>
    private static async Task<string?> UploadImage(string token, string target, MessageScene scene, BaseMessage message)
    {
        var obj = new QQFileUploadObj { FileType = 1, SrvSendMsg = false };

        switch (message)
        {
            case ImageMessage image:
                obj.FileData = Convert.ToBase64String(image.Image.ToArray());
                break;
            case ImageUrlMessage image:
                obj.Url = image.Url;
                break;
            case ImageFileMessage image:
                if (File.Exists(image.File))
                {
                    obj.FileData = Convert.ToBase64String(await File.ReadAllBytesAsync(image.File));
                }
                else if (image.File.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    obj.Url = image.File;
                }

                break;
        }

        if (string.IsNullOrEmpty(obj.FileData) && string.IsNullOrEmpty(obj.Url))
        {
            LibMain.Logger.Debug($"上传 {message.Type} 跳过: 没有内容");

            return null;
        }

        var path = scene == MessageScene.Group ? $"v2/groups/{target}/files" : $"v2/users/{target}/files";
        var (res, _) = await Post(token, path, obj, QQJsonContext.Default.QQFileUploadObj,
            QQJsonContext.Default.QQFileUploadResObj);

        return res?.FileInfo;
    }

    /// <summary>
    /// 发送单聊消息
    /// </summary>
    public static async Task<SendGroupMessageResObj?> SendC2CMessage(string token, string openid, SendGroupMessageObj obj)
    {
        var (res, _) = await Post(token, $"v2/users/{openid}/messages", obj,
            QQJsonContext.Default.SendGroupMessageObj, QQJsonContext.Default.SendGroupMessageResObj);

        return res;
    }

    /// <summary>
    /// 发送群消息
    /// </summary>
    public static async Task<SendGroupMessageResObj?> SendGroupMessage(string token, string group, SendGroupMessageObj obj)
    {
        var (res, _) = await Post(token, $"v2/groups/{group}/messages", obj,
            QQJsonContext.Default.SendGroupMessageObj, QQJsonContext.Default.SendGroupMessageResObj);

        return res;
    }

    /// <summary>
    /// 被动回复超次数 / 超时的错误码
    /// </summary>
    public const long PassiveLimitCode = 40034128;
}
