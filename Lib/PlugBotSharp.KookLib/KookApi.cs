using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace PlugBotSharp.KookLib;

/// <summary>
/// KOOK 开放接口
/// </summary>
public static class KookApi
{
    /// <summary>
    /// 接口域名
    /// </summary>
    public const string Url = "https://www.kookapp.cn";

    private static readonly HttpClient _httpClient = new();

    /// <summary>
    /// 获取网关地址
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <param name="compress">下发的数据是否 zlib 压缩，默认不压缩</param>
    /// <returns>websocket 地址</returns>
    public static async Task<string?> GetGatewayAsync(string token, bool compress = false)
    {
        var url = $"{Url}/api/v3/gateway/index?compress={(compress ? 1 : 0)}";

        using var req = BuildRequest(token, url);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"获取网关失败 {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");

            return null;
        }

        var obj = await res.Content.ReadFromJsonAsync(KookJsonContext.Default.KookGatewayResObj);

        if (obj?.Code != 0 || string.IsNullOrEmpty(obj.Data?.Url))
        {
            LibMain.Logger?.Warn($"获取网关失败 {obj?.Code} {obj?.Message}");

            return null;
        }

        return obj.Data.Url;
    }

    /// <summary>
    /// 发消息，频道和私聊走不同的接口
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <param name="obj">消息体</param>
    /// <param name="direct">是不是私聊</param>
    public static async Task<KookSendResObj?> SendMessageAsync(string token, KookSendObj obj, bool direct = false)
    {
        var path = direct ? "/api/v3/direct-message/create" : "/api/v3/message/create";

        using var req = BuildRequest(token, Url + path);
        req.Content = JsonContent.Create(obj, KookJsonContext.Default.KookSendObj);

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"发送失败 {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");

            return null;
        }

        var result = await res.Content.ReadFromJsonAsync(KookJsonContext.Default.KookSendResObj);

        if (result?.Code != 0)
        {
            LibMain.Logger?.Warn($"发送失败 {result?.Code} {result?.Message}");
        }

        return result;
    }

    /// <summary>
    /// 组请求，带上 Bot 凭证
    /// </summary>
    private static HttpRequestMessage BuildRequest(string token, string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url);

        req.Headers.Add("Authorization", $"Bot {token}");

        return req;
    }
}
