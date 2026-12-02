using System.Globalization;
using System.Net.Http.Json;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    private static string ToRFC3339(this DateTime time)
    {
        return time.ToString("yyyy-MM-dd'T'HH:mm:ss.fffK", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 查询入群自动审批策略列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <returns></returns>
    public static async Task<JoinApprovalStrategyListObj?> GetJoinApprovalStrategyListAsync(string token, string cursor = "", int limit = 50)
    {
        var url = $"v2/groups/join_approval_strategy";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        var obj = new JoinApprovalStrategyArg
        {
            Cursor = cursor,
            Limit = limit
        };
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.JoinApprovalStrategyArg);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.JoinApprovalStrategyListObj);
    }

    /// <summary>
    /// 创建入群自动审批策略
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openids">运行群号</param>
    /// <param name="enable">是否启用</param>
    /// <param name="time">过期时间</param>
    /// <param name="remark">策略备注</param>
    /// <returns></returns>
    public static async Task<CreateJoinApprovalStrategyResObj?> CreateJoinApprovalStrategy(string token, List<string> openids, bool enable, TimeSpan time, string remark = "")
    {
        var url = $"v2/groups/join_approval_strategy";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Post;

        var obj = new CreateJoinApprovalStrategyObj
        {
            GroupOpenids = openids,
            IsEnable = enable ? "on" : "off",
            ExpireAt = (DateTime.UtcNow + time).ToRFC3339(),
            Remark = remark
        };
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.JoinApprovalStrategyArg);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.CreateJoinApprovalStrategyResObj);
    }

    /// <summary>
    /// 创建入群自动审批策略
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="strategyId">策略</param>
    /// <param name="openids">关联群openid</param>
    /// <param name="delete">是否为删除，true为添加</param>
    /// <param name="enable">是否启用</param>
    /// <param name="time">过期时间</param>
    /// <param name="remark">策略备注</param>
    /// <returns></returns>
    public static async Task<EditJoinApprovalStrategyResObj?> EditJoinApprovalStrategy(string token, string strategyId,
         List<string>? openids = null, bool? delete = null, bool? enable = null, TimeSpan? time = null, string? remark = null)
    {
        var url = $"v2/groups/join_approval_strategy/{strategyId}";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Patch;

        var obj = new EditJoinApprovalStrategyObj
        {
            Remark = remark
        };
        if (openids is { } ids && delete is { } del)
        {
            obj.GroupAction = new GroupActionObj()
            {
                Op = del ? "del" : "add",
                GroupOpenids = ids
            };
        }
        if (enable is { } ena)
        {
            if (ena)
            {
                obj.IsEnable = "on";
            }
            else
            {
                obj.IsEnable = "off";
            }
        }
        if (time is { } time1)
        {
            obj.ExpireAt = (DateTime.UtcNow + time1).ToRFC3339();
        }
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.EditJoinApprovalStrategyObj);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.EditJoinApprovalStrategyResObj);
    }

    /// <summary>
    /// 删除入群自动审批策略
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="strategyId">策略</param>
    /// <returns></returns>
    public static async Task<bool> DeleteJoinApprovalStrategyAsync(string token, string strategyId)
    {
        var url = $"v2/groups/join_approval_strategy/{strategyId}";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Delete;
        req.Content = JsonContent.Create(new object(), QQJsonContext.Default.Object);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return false;
        }

        return true;
    }

    /// <summary>
    /// 执行入群自动审批策略
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="strategyId">策略</param>
    /// <returns></returns>
    public static async Task<bool> ExecuteJoinApprovalStrategyAsync(string token, string strategyId)
    {
        var url = $"v2/groups/join_approval_strategy/{strategyId}/execute";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Post;
        req.Content = JsonContent.Create(new object(), QQJsonContext.Default.Object);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return false;
        }

        return true;
    }

    /// <summary>
    /// 修改入群自动审批策略的白名单号码
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="strategyId">策略</param>
    /// <param name="delete">是否为删除，true为添加</param>
    /// <param name="users">操作的QQ号码</param>
    /// <returns></returns>
    public static async Task<EditJoinApprovalStrategyWhitelistResObj?> EditJoinApprovalStrategyWhitelistAsync(string token, string strategyId, bool delete, List<string> users)
    {
        var url = $"v2/groups/join_approval_strategy/{strategyId}/whitelist_users";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Post;

        var obj = new EditJoinApprovalStrategyWhitelistObj
        {
            Op = delete ? " del" : "add",
            WhitelistUsers = users
        };
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.JoinApprovalStrategyArg);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.EditJoinApprovalStrategyWhitelistResObj);
    }
}
