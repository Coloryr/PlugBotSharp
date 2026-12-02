using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQ 机器人接口
/// </summary>
public static partial class QQApi
{
    public const string Url = "https://api.bot.qq.com/";

    /// <summary>
    /// 取凭证走另外的域名，和业务接口不是同一个
    /// </summary>
    public const string TokenUrl = "https://bots.qq.com/app/getAppAccessToken";

    /// <summary>
    /// Http客户端
    /// </summary>
    private readonly static HttpClient _httpClient = new();

    /// <summary>
    /// 通用 get，失败只记日志返回 null
    /// </summary>
    private static async Task<T?> Get<T>(string token, string path, JsonTypeInfo<T> info)
    {
        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.GetInfoError, path, (int)res.StatusCode, body));

            return default;
        }

        return await res.Content.ReadFromJsonAsync(info);
    }

    /// <summary>
    /// 通用 post，序列化和反序列化都走源生成
    /// </summary>
    private static async Task<(TRes? Data, long Code)> Post<TReq, TRes>(string token, string url, TReq obj,
        JsonTypeInfo<TReq> reqInfo, JsonTypeInfo<TRes> resInfo)
    {
        using var req = BuildRequest(token, url);
        req.Content = JsonContent.Create(obj, reqInfo);

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();

            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.ApiError, url, (int)res.StatusCode, body));

            return (default, ParseCode(body));
        }

        return (await res.Content.ReadFromJsonAsync(resInfo), 0);
    }

    /// <summary>
    /// 从错误响应里取平台错误码
    /// </summary>
    private static long ParseCode(string body)
    {
        try
        {
            return JsonNode.Parse(body)?["code"]?.GetValue<long>() ?? 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>
    /// 通用 put，失败只记日志
    /// </summary>
    private static Task<bool> Put<TReq>(string token, string path, TReq obj, JsonTypeInfo<TReq> info)
    {
        return SendBoolean(token, HttpMethod.Put, path, JsonContent.Create(obj, info));
    }

    /// <summary>
    /// 不带请求体的 put
    /// </summary>
    private static Task<bool> Put(string token, string path)
    {
        return SendBoolean(token, HttpMethod.Put, path, null);
    }

    /// <summary>
    /// 通用 patch，失败只记日志
    /// </summary>
    private static Task<bool> Patch<TReq>(string token, string path, TReq obj, JsonTypeInfo<TReq> info)
    {
        return SendBoolean(token, HttpMethod.Patch, path, JsonContent.Create(obj, info));
    }

    /// <summary>
    /// 只关心成功与否的 post
    /// </summary>
    private static Task<bool> PostVoid<TReq>(string token, string path, TReq obj, JsonTypeInfo<TReq> info)
    {
        return SendBoolean(token, HttpMethod.Post, path, JsonContent.Create(obj, info));
    }

    /// <summary>
    /// 发一个不关心响应体的请求，只看状态码
    /// </summary>
    private static async Task<bool> SendBoolean(string token, HttpMethod method, string path, HttpContent? content)
    {
        using var req = BuildRequest(token, path);
        req.Method = method;
        req.Content = content;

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
    /// 组请求，带上 QQBot 凭证
    /// </summary>
    private static HttpRequestMessage BuildRequest(string token, string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Url + url);

        req.Headers.Add("Authorization", $"QQBot {token}");

        return req;
    }
}
