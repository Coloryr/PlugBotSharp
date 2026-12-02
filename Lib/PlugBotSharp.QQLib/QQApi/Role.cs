using System.Net.Http.Json;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取频道身份组列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    public static Task<GuildRolesResObj?> GetGuildRolesAsync(string token, string guildId)
    {
        return Get(token, $"guilds/{guildId}/roles", QQJsonContext.Default.GuildRolesResObj);
    }

    /// <summary>
    /// 创建频道身份组
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">名称 / 颜色 / 是否单独展示</param>
    public static async Task<CreateRoleResObj?> CreateGuildRoleAsync(string token, string guildId, RoleEditObj obj)
    {
        var (res, _) = await Post(token, $"guilds/{guildId}/roles", obj,
            QQJsonContext.Default.RoleEditObj, QQJsonContext.Default.CreateRoleResObj);

        return res;
    }

    /// <summary>
    /// 修改频道身份组
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="roleId">身份组 id</param>
    /// <param name="obj">要改的字段</param>
    public static Task<UpdateRoleResObj?> UpdateGuildRoleAsync(string token, string guildId, string roleId, RoleEditObj obj)
    {
        return Patch(token, $"guilds/{guildId}/roles/{roleId}", obj,
            QQJsonContext.Default.RoleEditObj, QQJsonContext.Default.UpdateRoleResObj);
    }

    /// <summary>
    /// 删除频道身份组
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="roleId">身份组 id</param>
    public static Task<bool> DeleteGuildRoleAsync(string token, string guildId, string roleId)
    {
        return Delete(token, $"guilds/{guildId}/roles/{roleId}");
    }

    /// <summary>
    /// 给成员添加身份组
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="userId">用户 id</param>
    /// <param name="roleId">身份组 id</param>
    /// <param name="channelId">子频道 id，身份组限定子频道时才需要</param>
    public static Task<bool> AddGuildMemberRoleAsync(string token, string guildId, string userId, string roleId, string? channelId = null)
    {
        var obj = new RoleChannelObj
        {
            Channel = channelId is null ? null : new ChannelIdObj { Id = channelId }
        };

        return Put(token, $"guilds/{guildId}/members/{userId}/roles/{roleId}", obj,
            QQJsonContext.Default.RoleChannelObj);
    }

    /// <summary>
    /// 删除成员的身份组
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="userId">用户 id</param>
    /// <param name="roleId">身份组 id</param>
    /// <param name="channelId">子频道 id，身份组限定子频道时才需要</param>
    public static Task<bool> RemoveGuildMemberRoleAsync(string token, string guildId, string userId, string roleId, string? channelId = null)
    {
        var obj = new RoleChannelObj
        {
            Channel = channelId is null ? null : new ChannelIdObj { Id = channelId }
        };

        return Delete(token, $"guilds/{guildId}/members/{userId}/roles/{roleId}", obj,
            QQJsonContext.Default.RoleChannelObj);
    }

    /// <summary>
    /// 获取子频道在线人数
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    public static Task<OnlineNumsObj?> GetChannelOnlineNumsAsync(string token, string channelId)
    {
        return Get(token, $"channels/{channelId}/online_nums", QQJsonContext.Default.OnlineNumsObj);
    }
}
