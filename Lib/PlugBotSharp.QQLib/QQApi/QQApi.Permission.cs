namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取子频道用户权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="userId">用户 id</param>
    public static Task<ChannelPermissionsObj?> GetChannelPermissionsAsync(string token, string channelId, string userId)
    {
        return Get(token, $"channels/{channelId}/permissions/{userId}", QQJsonContext.Default.ChannelPermissionsObj);
    }

    /// <summary>
    /// 修改子频道用户权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="userId">用户 id</param>
    /// <param name="add">要赋予的权限位图</param>
    /// <param name="remove">要删除的权限位图</param>
    public static Task<bool> UpdateChannelPermissionsAsync(string token, string channelId, string userId,
        string add, string remove)
    {
        var obj = new ChannelPermissionEditObj { Add = add, Remove = remove };

        return Put(token, $"channels/{channelId}/permissions/{userId}", obj,
            QQJsonContext.Default.ChannelPermissionEditObj);
    }

    /// <summary>
    /// 获取子频道身份组权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="roleId">身份组 id</param>
    public static Task<ChannelPermissionsObj?> GetChannelRolePermissionsAsync(string token, string channelId, string roleId)
    {
        return Get(token, $"channels/{channelId}/roles/{roleId}/permissions", QQJsonContext.Default.ChannelPermissionsObj);
    }

    /// <summary>
    /// 修改子频道身份组权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="roleId">身份组 id</param>
    /// <param name="add">要赋予的权限位图</param>
    /// <param name="remove">要删除的权限位图</param>
    public static Task<bool> UpdateChannelRolePermissionsAsync(string token, string channelId, string roleId,
        string add, string remove)
    {
        var obj = new ChannelPermissionEditObj { Add = add, Remove = remove };

        return Put(token, $"channels/{channelId}/roles/{roleId}/permissions", obj,
            QQJsonContext.Default.ChannelPermissionEditObj);
    }

    /// <summary>
    /// 获取机器人可用的接口权限
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    public static Task<ApiPermissionListObj?> GetGuildApiPermissionsAsync(string token, string guildId)
    {
        return Get(token, $"guilds/{guildId}/api_permission", QQJsonContext.Default.ApiPermissionListObj);
    }

    /// <summary>
    /// 申请接口权限，会在频道里发一条授权链接
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="guildId">频道 id</param>
    /// <param name="obj">子频道、接口标识和申请理由</param>
    public static Task<bool> DemandGuildApiPermissionAsync(string token, string guildId, ApiPermissionDemandObj obj)
    {
        return PostVoid(token, $"guilds/{guildId}/api_permission/demand", obj,
            QQJsonContext.Default.ApiPermissionDemandObj);
    }
}
