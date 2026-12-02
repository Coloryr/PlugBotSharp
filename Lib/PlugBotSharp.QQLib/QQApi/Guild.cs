using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取频道信息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    public static Task<GuildInfoObj?> GetGuildInfoAsync(string token, string guildId)
    {
        return Get(token, $"guilds/{guildId}", QQJsonContext.Default.GuildInfoObj);
    }

    /// <summary>
    /// 获取频道下的子频道列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    public static Task<List<ChannelInfoObj>?> GetGuildChannelsAsync(string token, string guildId)
    {
        return Get(token, $"guilds/{guildId}/channels", QQJsonContext.Default.ListChannelInfoObj);
    }

    /// <summary>
    /// 获取子频道信息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    public static Task<ChannelInfoObj?> GetChannelInfoAsync(string token, string channelId)
    {
        return Get(token, $"channels/{channelId}", QQJsonContext.Default.ChannelInfoObj);
    }

    /// <summary>
    /// 获取频道成员列表，按 user id 翻页
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="after">上一页最后一个成员的 user id，第一次填 0</param>
    /// <param name="limit">分页大小，1-400，默认 1</param>
    /// <returns>成员列表，空了说明翻完了</returns>
    public static Task<List<GuildMemberObj>?> GetGuildMembersAsync(string token, string guildId, string after = "0", int limit = 1)
    {
        var path = $"guilds/{guildId}/members?after={Uri.EscapeDataString(after)}&limit={Math.Clamp(limit, 1, 400)}";

        return Get(token, path, QQJsonContext.Default.ListGuildMemberObj);
    }

    /// <summary>
    /// 获取单个频道成员
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="userId">用户 id</param>
    public static Task<GuildMemberObj?> GetGuildMemberAsync(string token, string guildId, string userId)
    {
        return Get(token, $"guilds/{guildId}/members/{userId}", QQJsonContext.Default.GuildMemberObj);
    }

    /// <summary>
    /// 创建子频道，要管理员权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">子频道信息，只传要设置的字段</param>
    public static async Task<ChannelInfoObj?> CreateGuildChannelAsync(string token, string guildId, CreateChannelObj obj)
    {
        var (res, _) = await Post(token, $"guilds/{guildId}/channels", obj,
            QQJsonContext.Default.CreateChannelObj, QQJsonContext.Default.ChannelInfoObj);

        return res;
    }

    /// <summary>
    /// 修改子频道，要管理员权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="obj">要改的字段</param>
    public static async Task<ChannelInfoObj?> UpdateGuildChannelAsync(string token, string channelId, UpdateChannelObj obj)
    {
        return await Patch(token, $"channels/{channelId}", obj,
            QQJsonContext.Default.UpdateChannelObj, QQJsonContext.Default.ChannelInfoObj);
    }

    /// <summary>
    /// 删除子频道，要管理员权限，删掉就恢复不了
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <returns>是否成功</returns>
    public static Task<bool> DeleteGuildChannelAsync(string token, string channelId)
    {
        return Delete(token, $"channels/{channelId}");
    }

    /// <summary>
    /// 删除频道成员，要管理员身份
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="userId">用户 id</param>
    /// <param name="addBlacklist">删除的同时加入黑名单</param>
    /// <param name="deleteHistoryDays">删除的同时撤回该成员的消息，0 不撤回，-1 撤回全部，其余只支持 3 / 7 / 15 / 30</param>
    /// <returns>是否成功</returns>
    public static async Task<bool> DeleteGuildMemberAsync(string token, string guildId, string userId,
        bool addBlacklist = false, int deleteHistoryDays = 0)
    {
        var obj = new DeleteGuildMemberObj
        {
            AddBlacklist = addBlacklist,
            DeleteHistoryMsgDays = deleteHistoryDays
        };

        return await Delete(token, $"guilds/{guildId}/members/{userId}", obj,
            QQJsonContext.Default.DeleteGuildMemberObj);
    }

    /// <summary>
    /// 发送子频道消息，带 msg_id / event_id 就是被动回复
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="obj">消息内容</param>
    public static async Task<SendGuildMessageResObj?> SendGuildMessageAsync(string token, string channelId, SendGuildMessageObj obj)
    {
        var (res, _) = await Post(token, $"channels/{channelId}/messages", obj,
            QQJsonContext.Default.SendGuildMessageObj, QQJsonContext.Default.SendGuildMessageResObj);

        return res;
    }

    /// <summary>
    /// 撤回子频道消息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="messageId">消息 id</param>
    /// <param name="hideTip">是否隐藏撤回的小灰条</param>
    /// <returns>是否成功</returns>
    public static Task<bool> RecallGuildMessageAsync(string token, string channelId, string messageId, bool hideTip = false)
    {
        var path = $"channels/{channelId}/messages/{messageId}?hidetip={hideTip.ToString().ToLowerInvariant()}";

        return Delete(token, path);
    }

    /// <summary>
    /// 通用 patch，失败只记日志返回 null
    /// </summary>
    private static async Task<TRes?> Patch<TReq, TRes>(string token, string path, TReq obj,
        JsonTypeInfo<TReq> reqInfo, JsonTypeInfo<TRes> resInfo)
    {
        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Patch;
        req.Content = JsonContent.Create(obj, reqInfo);

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, path, (int)res.StatusCode, body));

            return default;
        }

        return await res.Content.ReadFromJsonAsync(resInfo);
    }

    /// <summary>
    /// 通用 delete，失败只记日志
    /// </summary>
    private static async Task<bool> Delete(string token, string path)
    {
        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Delete;

        using var res = await _httpClient.SendAsync(req);

        if (res.IsSuccessStatusCode)
        {
            return true;
        }

        var body = await res.Content.ReadAsStringAsync();

        LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, path, (int)res.StatusCode, body));

        return false;
    }

    /// <summary>
    /// 带请求体的 delete
    /// </summary>
    private static async Task<bool> Delete<TReq>(string token, string path, TReq obj, JsonTypeInfo<TReq> info)
    {
        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Delete;
        req.Content = JsonContent.Create(obj, info);

        using var res = await _httpClient.SendAsync(req);

        if (res.IsSuccessStatusCode)
        {
            return true;
        }

        var body = await res.Content.ReadAsStringAsync();

        LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, path, (int)res.StatusCode, body));

        return false;
    }
}
