using System.Net.Http.Json;

namespace PlugBotSharp.DiscordLib;

/// <summary>
/// Discord 开放接口
/// </summary>
public static class DiscordApi
{
    /// <summary>
    /// 接口域名和版本
    /// </summary>
    public const string Url = "https://discord.com/api/v10";

    private static readonly HttpClient _httpClient = new();

    /// <summary>
    /// 获取网关地址
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <returns>websocket 地址</returns>
    public static async Task<string?> GetGatewayAsync(string token)
    {
        using var req = BuildRequest(token, $"{Url}/gateway/bot");
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"获取网关失败 {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");

            return null;
        }

        var obj = await res.Content.ReadFromJsonAsync(DiscordJsonContext.Default.DiscordGatewayResObj);

        return string.IsNullOrEmpty(obj?.Url) ? null : obj.Url;
    }

    /// <summary>
    /// 发消息，私信和频道都是同一个接口
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <param name="channelId">子频道 id</param>
    /// <param name="obj">消息体</param>
    public static async Task<DiscordSendResObj?> SendMessageAsync(string token, string channelId, DiscordSendObj obj)
    {
        using var req = BuildRequest(token, $"{Url}/channels/{channelId}/messages");
        req.Content = JsonContent.Create(obj, DiscordJsonContext.Default.DiscordSendObj);

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"发送失败 {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");

            return null;
        }

        return await res.Content.ReadFromJsonAsync(DiscordJsonContext.Default.DiscordSendResObj);
    }

    /// <summary>
    /// 组请求，带上 Bot 凭证和 User-Agent
    /// </summary>
    private static HttpRequestMessage BuildRequest(string token, string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url);

        req.Headers.Add("Authorization", $"Bot {token}");
        req.Headers.UserAgent.ParseAdd("DiscordBot (https://github.com/coloryr/PlugBotSharp, 1.0)");

        return req;
    }
}
