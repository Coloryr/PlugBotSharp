using System.Text.Json;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取网关地址，WebSocket 模式用它连
    /// </summary>
    /// <param name="token">访问凭证</param>
    public static Task<GatewayResObj?> GetGatewayAsync(string token)
    {
        return Get(token, "gateway", QQJsonContext.Default.GatewayResObj);
    }

    /// <summary>
    /// 获取机器人详情
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <returns>机器人的 id、用户名、头像、分享链接等</returns>
    public static Task<BotInfoObj?> GetBotInfoAsync(string token)
    {
        return Get(token, "users/@me", QQJsonContext.Default.BotInfoObj);
    }

    /// <summary>
    /// 获取机器人加入的频道列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="before">读取这个频道 id 之前的数据，设置后先反序再分页</param>
    /// <param name="after">读取这个频道 id 之后的数据，和 before 同时设置时无效</param>
    /// <param name="limit">每次拉多少条，默认 100，最大 100</param>
    /// <returns>频道列表，机器人没加入频道时是空列表</returns>
    public static async Task<GuildListObj?> GetBotGuildsAsync(string token, string? before = null, string? after = null, int limit = 100)
    {
        var query = new List<string> { "limit=" + Math.Clamp(limit, 1, 100) };

        if (!string.IsNullOrEmpty(before))
        {
            query.Add("before=" + Uri.EscapeDataString(before));
        }

        if (!string.IsNullOrEmpty(after))
        {
            query.Add("after=" + Uri.EscapeDataString(after));
        }

        var path = "users/@me/guilds?" + string.Join("&", query);

        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, path, (int)res.StatusCode, body));

            return null;
        }

        // 文档的响应体写的是 { guilds: [] }，示例给的是裸数组，两种都认
        var json = await res.Content.ReadAsStringAsync();

        return json.TrimStart().StartsWith('[')
            ? new GuildListObj { Guilds = JsonSerializer.Deserialize(json, QQJsonContext.Default.ListGuildInfoObj) }
            : JsonSerializer.Deserialize(json, QQJsonContext.Default.GuildListObj);
    }

    /// <summary>
    /// 获取用户基本信息
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="openId">用户 openid</param>
    /// <returns>用户名、头像、是否接收主动推送，没有好友关系时返回 null</returns>
    public static Task<UserInfoObj?> GetUserInfoAsync(string token, string openId)
    {
        return Get(token, $"v2/users/{openId}/info", QQJsonContext.Default.UserInfoObj);
    }

    /// <summary>
    /// 生成机器人分享链接，用户通过链接加好友时 callback_data 会透传到好友添加事件
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="callbackData">回传给机器人后台的数据，最长 32 字符</param>
    /// <returns>接口原样返回的结果</returns>
    public static async Task<GenerateUrlLinkResObj?> GenerateUrlLinkAsync(string token, string callbackData = "")
    {
        var obj = new GenerateUrlLinkObj { CallbackData = callbackData };

        var (res, _) = await Post(token, "v2/generate_url_link", obj,
            QQJsonContext.Default.GenerateUrlLinkObj, QQJsonContext.Default.GenerateUrlLinkResObj);

        return res;
    }

    /// <summary>
    /// 生成机器人分享链接，只要链接本身
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="callbackData">回传给机器人后台的数据，最长 32 字符</param>
    /// <returns>分享链接，失败返回 null</returns>
    public static async Task<string?> GenerateShareUrlAsync(string token, string callbackData = "")
    {
        var res = await GenerateUrlLinkAsync(token, callbackData);

        return res?.Data?.Url;
    }
}
