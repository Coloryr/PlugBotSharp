using System.Net.Http.Json;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 获取访问凭证
    /// </summary>
    public static async Task<AppAccessTokenResObj?> GetToken(AppAccessTokenObj obj)
    {
        var res = await _httpClient.PostAsJsonAsync(TokenUrl, obj, QQJsonContext.Default.AppAccessTokenObj);

        return await res.Content.ReadFromJsonAsync(QQJsonContext.Default.AppAccessTokenResObj);
    }
}
