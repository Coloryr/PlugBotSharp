using System.Net.Http.Json;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取群信息
    /// </summary>
    /// <param name="token"></param>
    /// <param name="openid"></param>
    /// <returns></returns>
    public static async Task<GroupInfoObj?> GetGroupInfoAsync(string token, string openid)
    {
        var url = $"v2/groups/{openid}/info";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.GroupInfoObj);
    }

    /// <summary>
    /// 获取机器人群内状态
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openid">群openid</param>
    /// <returns></returns>
    public static async Task<GroupBotInfoObj?> GetGroupBotInfoAsync(string token, string openid)
    {
        var url = $"v2/groups/{openid}/bot_state";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.GroupBotInfoObj);
    }

    /// <summary>
    /// 入群申请列表拉取
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openid">群openid</param>
    /// <returns></returns>
    public static async Task<GroupJoinRequestListObj?> GetGroupJoinRequestListAsync(string token, string openid)
    {
        var url = $"v2/groups/{openid}/join_request_list";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.GroupJoinRequestListObj);
    }

    /// <summary>
    /// 入群申请审批
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openid">群openid</param>
    /// <param name="member">成员OpenID</param>
    /// <param name="approval">审批动作</param>
    /// <param name="reqid">申请ID</param>
    /// <param name="reason">拒绝理由</param>
    /// <param name="blacklist">是否同时加入群黑名单</param>
    /// <returns></returns>
    public static async Task<bool> ApprovalJoinRequestAsync(string token, string openid, string member, ApprovalType approval,
        string? reqid = null, string? reason = null, bool blacklist = false)
    {
        var url = $"v2/groups/{openid}/approval_join_request/{member}";
        using var req = BuildRequest(token, url);
        var obj = new ApprovalJoinRequestObj
        {
            Op = approval == ApprovalType.Approve ? "approve" : "decline",
            JoinRequestId = reqid,
            RejectReason = reason,
            AddToMemberBlacklist = blacklist
        };
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.ApprovalJoinRequestObj);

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
    /// 查询群禁言状态
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openid">群openid</param>
    /// <returns></returns>
    public static async Task<GroupRestrictChatSettingObj?> GetGroupRestrictChatSettingAsync(string token, string openid)
    {
        var url = $"v2/groups/{openid}/restrict_chat_setting";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return null;
        }

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.GroupRestrictChatSettingObj);
    }

    /// <summary>
    /// 设置群禁言
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openid">群openid</param>
    /// <param name="list">设置列表</param>
    /// <returns></returns>
    public static async Task<bool> GroupRestrictChatSetting(string token, string openid, List<RestrictGoing> list)
    {
        var url = $"v2/groups/{openid}/restrict_chat_setting";
        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Post;

        var list1 = new List<SetMemberMuteStateObj>();
        foreach (var item in list)
        {
            var obj1 = new SetMemberMuteStateObj
            {
                MemberOpenid = item.Openid,
                MuteExpireAt = item.Time == TimeSpan.Zero ? "" : (DateTime.UtcNow + item.Time).ToRFC3339()
            };
            switch (item.Type)
            {
                case RestrictType.Add:
                    obj1.Op = "add";
                    break;
                case RestrictType.Update:
                    obj1.Op = "update";
                    break;
                case RestrictType.Del:
                    obj1.Op = "del";
                    break;
            }

            list1.Add(obj1);
        }

        var obj = new SendGroupRestrictChatSettingObj
        {
            Members = list1
        };
        req.Content = JsonContent.Create(obj, QQJsonContext.Default.SendGroupRestrictChatSettingObj);

        using var res = await _httpClient.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, url, (int)res.StatusCode, body));

            return false;
        }

        return true;
    }
}
