using System.Text.Json.Serialization;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 发布频道公告，传 message_id 就是把某条消息设为公告
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">公告内容</param>
    public static async Task<AnnounceObj?> CreateGuildAnnounceAsync(string token, string guildId, AnnounceCreateObj obj)
    {
        var (res, _) = await Post(token, $"guilds/{guildId}/announces", obj,
            QQJsonContext.Default.AnnounceCreateObj, QQJsonContext.Default.AnnounceObj);

        return res;
    }

    /// <summary>
    /// 删除频道公告
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="messageId">消息 id</param>
    public static Task<bool> DeleteGuildAnnounceAsync(string token, string guildId, string messageId)
    {
        return Delete(token, $"guilds/{guildId}/announces/{messageId}");
    }

    /// <summary>
    /// 发布子频道公告
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="messageId">消息 id</param>
    public static async Task<AnnounceObj?> CreateChannelAnnounceAsync(string token, string channelId, string messageId)
    {
        var obj = new ChannelAnnounceCreateObj { MessageId = messageId };

        var (res, _) = await Post(token, $"channels/{channelId}/announces", obj,
            QQJsonContext.Default.ChannelAnnounceCreateObj, QQJsonContext.Default.AnnounceObj);

        return res;
    }

    /// <summary>
    /// 删除子频道公告
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="messageId">消息 id</param>
    public static Task<bool> DeleteChannelAnnounceAsync(string token, string channelId, string messageId)
    {
        return Delete(token, $"channels/{channelId}/announces/{messageId}");
    }

    /// <summary>
    /// 置顶子频道消息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="messageId">消息 id</param>
    public static Task<bool> AddPinsMessageAsync(string token, string channelId, string messageId)
    {
        return Put(token, $"channels/{channelId}/pins/{messageId}");
    }

    /// <summary>
    /// 取消置顶
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="messageId">消息 id</param>
    public static Task<bool> DeletePinsMessageAsync(string token, string channelId, string messageId)
    {
        return Delete(token, $"channels/{channelId}/pins/{messageId}");
    }

    /// <summary>
    /// 获取子频道精华消息 id 列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    public static Task<PinsMessageObj?> GetPinsMessagesAsync(string token, string channelId)
    {
        return Get(token, $"channels/{channelId}/pins", QQJsonContext.Default.PinsMessageObj);
    }

    /// <summary>
    /// 获取子频道日程列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="since">起始时间戳（毫秒），0 表示不限制</param>
    public static Task<List<ScheduleObj>?> GetSchedulesAsync(string token, string channelId, long since = 0)
    {
        return Get(token, $"channels/{channelId}/schedules?since={since}", QQJsonContext.Default.ListScheduleObj);
    }

    /// <summary>
    /// 获取日程详情
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="scheduleId">日程 id</param>
    public static Task<ScheduleObj?> GetScheduleAsync(string token, string channelId, string scheduleId)
    {
        return Get(token, $"channels/{channelId}/schedules/{scheduleId}", QQJsonContext.Default.ScheduleObj);
    }

    /// <summary>
    /// 创建日程
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="schedule">日程，不需要带 id</param>
    public static async Task<ScheduleObj?> CreateScheduleAsync(string token, string channelId, ScheduleObj schedule)
    {
        var obj = new ScheduleWrapObj { Schedule = schedule };

        var (res, _) = await Post(token, $"channels/{channelId}/schedules", obj,
            QQJsonContext.Default.ScheduleWrapObj, QQJsonContext.Default.ScheduleObj);

        return res;
    }

    /// <summary>
    /// 修改日程
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="scheduleId">日程 id</param>
    /// <param name="schedule">日程，不需要带 id</param>
    public static Task<ScheduleObj?> UpdateScheduleAsync(string token, string channelId, string scheduleId, ScheduleObj schedule)
    {
        var obj = new ScheduleWrapObj { Schedule = schedule };

        return Patch(token, $"channels/{channelId}/schedules/{scheduleId}", obj,
            QQJsonContext.Default.ScheduleWrapObj, QQJsonContext.Default.ScheduleObj);
    }

    /// <summary>
    /// 删除日程
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="scheduleId">日程 id</param>
    public static Task<bool> DeleteScheduleAsync(string token, string channelId, string scheduleId)
    {
        return Delete(token, $"channels/{channelId}/schedules/{scheduleId}");
    }

    /// <summary>
    /// 获取论坛帖子列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">论坛子频道 id</param>
    public static Task<ThreadListObj?> GetThreadsAsync(string token, string channelId)
    {
        return Get(token, $"channels/{channelId}/threads", QQJsonContext.Default.ThreadListObj);
    }

    /// <summary>
    /// 获取帖子详情
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">论坛子频道 id</param>
    /// <param name="threadId">主帖 id</param>
    public static Task<ThreadDetailObj?> GetThreadAsync(string token, string channelId, string threadId)
    {
        return Get(token, $"channels/{channelId}/threads/{threadId}", QQJsonContext.Default.ThreadDetailObj);
    }

    /// <summary>
    /// 发帖
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">论坛子频道 id</param>
    /// <param name="obj">标题、内容和格式</param>
    public static async Task<CreateThreadResObj?> CreateThreadAsync(string token, string channelId, CreateThreadObj obj)
    {
        var (res, _) = await Post(token, $"channels/{channelId}/threads", obj,
            QQJsonContext.Default.CreateThreadObj, QQJsonContext.Default.CreateThreadResObj);

        return res;
    }

    /// <summary>
    /// 删除帖子
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">论坛子频道 id</param>
    /// <param name="threadId">主帖 id</param>
    public static Task<bool> DeleteThreadAsync(string token, string channelId, string threadId)
    {
        return Delete(token, $"channels/{channelId}/threads/{threadId}");
    }

    /// <summary>
    /// 控制子频道音频播放
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="obj">播放状态和音频地址</param>
    public static Task<bool> ControlAudioAsync(string token, string channelId, AudioControlObj obj)
    {
        return PostVoid(token, $"channels/{channelId}/audio", obj, QQJsonContext.Default.AudioControlObj);
    }
}
