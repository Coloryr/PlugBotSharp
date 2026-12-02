namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 频道全员禁言，两个字段都传时以 mute_end_timestamp 为准，都为空就是解除
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">禁言时长或到期时间</param>
    public static Task<bool> MuteGuildAsync(string token, string guildId, GuildMuteObj obj)
    {
        return Patch(token, $"guilds/{guildId}/mute", obj, QQJsonContext.Default.GuildMuteObj);
    }

    /// <summary>
    /// 禁言单个成员
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="userId">用户 id</param>
    /// <param name="obj">禁言时长或到期时间</param>
    public static Task<bool> MuteGuildMemberAsync(string token, string guildId, string userId, GuildMuteObj obj)
    {
        return Patch(token, $"guilds/{guildId}/members/{userId}/mute", obj, QQJsonContext.Default.GuildMuteObj);
    }

    /// <summary>
    /// 批量禁言成员
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">禁言时长和成员 id 列表</param>
    public static Task<bool> MuteGuildMembersAsync(string token, string guildId, GuildMultiMuteObj obj)
    {
        return Patch(token, $"guilds/{guildId}/mute", obj, QQJsonContext.Default.GuildMultiMuteObj);
    }

    /// <summary>
    /// 获取频道消息设置
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    public static Task<MessageSettingObj?> GetMessageSettingAsync(string token, string guildId)
    {
        return Get(token, $"guilds/{guildId}/message/setting", QQJsonContext.Default.MessageSettingObj);
    }
}
