using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace PlugBotSharp.GitHubLib;

/// <summary>
/// GitHub 接口
/// </summary>
public static class GitHubApi
{
    /// <summary>
    /// 接口域名
    /// </summary>
    public const string Url = "https://api.github.com";

    private static readonly HttpClient _httpClient = new();

    /// <summary>
    /// 获取仓库信息
    /// </summary>
    /// <param name="token">访问令牌</param>
    /// <param name="fullName">owner/repo</param>
    public static Task<GitHubRepositoryObj?> GetRepositoryAsync(string token, string fullName)
    {
        return Get(token, $"/repos/{fullName}", GitHubJsonContext.Default.GitHubRepositoryObj);
    }

    /// <summary>
    /// 在 issue / pull request 下发评论
    /// </summary>
    /// <param name="token">访问令牌</param>
    /// <param name="fullName">owner/repo</param>
    /// <param name="number">issue 或 pull request 编号</param>
    /// <param name="body">评论内容</param>
    public static async Task<GitHubCommentObj?> CreateIssueCommentAsync(string token, string fullName, int number, string body)
    {
        return await Post(token, $"/repos/{fullName}/issues/{number}/comments", new { body },
            GitHubJsonContext.Default.GitHubCommentObj);
    }

    /// <summary>
    /// 通用 get
    /// </summary>
    private static async Task<T?> Get<T>(string token, string path, JsonTypeInfo<T> info)
    {
        using var req = BuildRequest(token, path);
        req.Method = HttpMethod.Get;

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"请求失败 {(int)res.StatusCode} {path} {await res.Content.ReadAsStringAsync()}");

            return default;
        }

        return await res.Content.ReadFromJsonAsync(info);
    }

    /// <summary>
    /// 通用 post
    /// </summary>
    private static async Task<T?> Post<T>(string token, string path, object obj, JsonTypeInfo<T> info)
    {
        using var req = BuildRequest(token, path);
        req.Content = JsonContent.Create(obj, obj.GetType(), options: null);

        using var res = await _httpClient.SendAsync(req);

        if (!res.IsSuccessStatusCode)
        {
            LibMain.Logger?.Warn($"请求失败 {(int)res.StatusCode} {path} {await res.Content.ReadAsStringAsync()}");

            return default;
        }

        return await res.Content.ReadFromJsonAsync(info);
    }

    /// <summary>
    /// 组请求，带上 User-Agent
    /// </summary>
    private static HttpRequestMessage BuildRequest(string token, string path)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Url + path);

        req.Headers.Add("Accept", "application/vnd.github+json");
        req.Headers.UserAgent.ParseAdd("PlugBotSharp");

        if (!string.IsNullOrEmpty(token))
        {
            req.Headers.Add("Authorization", $"Bearer {token}");
        }

        return req;
    }
}
