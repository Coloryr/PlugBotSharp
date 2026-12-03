using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GitHubCardPlugin;

/// <summary>
/// 仓库信息，渲染卡片用
/// </summary>
/// <param name="Owner">拥有者</param>
/// <param name="Name">仓库名</param>
/// <param name="FullName">owner/repo</param>
/// <param name="Description">描述</param>
/// <param name="HtmlUrl">GitHub 页面</param>
/// <param name="AvatarUrl">头像地址</param>
/// <param name="AvatarDataUri">头像 data URI，拉不到就是空</param>
/// <param name="Stars">Star 数</param>
/// <param name="Forks">Fork 数</param>
/// <param name="Watchers">Watcher 数</param>
/// <param name="OpenIssues">Open issue 数</param>
/// <param name="Language">主语言</param>
/// <param name="License">协议</param>
/// <param name="Topics">topics</param>
/// <param name="Archived">是否归档</param>
/// <param name="Private">是否私有</param>
/// <param name="DefaultBranch">默认分支</param>
/// <param name="Homepage">主页</param>
/// <param name="CreatedAt">创建时间</param>
/// <param name="UpdatedAt">更新时间</param>
/// <param name="PushedAt">最近推送时间</param>
/// <param name="SizeKb">仓库大小（KB）</param>
/// <param name="ReadmeHtml">GitHub 渲染好的 README HTML，没有就是空</param>
public sealed record GitHubRepoInfo(
    string Owner,
    string Name,
    string FullName,
    string Description,
    string HtmlUrl,
    string AvatarUrl,
    string AvatarDataUri,
    int Stars,
    int Forks,
    int Watchers,
    int OpenIssues,
    string Language,
    string License,
    IReadOnlyList<string> Topics,
    bool Archived,
    bool Private,
    string DefaultBranch,
    string Homepage,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? PushedAt,
    long SizeKb,
    string ReadmeHtml);

/// <summary>
/// GitHub 用户信息
/// </summary>
/// <param name="Login">登录名</param>
/// <param name="Name">显示名</param>
/// <param name="HtmlUrl">GitHub 页面</param>
/// <param name="AvatarUrl">头像地址</param>
/// <param name="AvatarDataUri">头像 data URI</param>
/// <param name="Bio">简介</param>
/// <param name="Company">公司</param>
/// <param name="Blog">主页</param>
/// <param name="Location">位置</param>
/// <param name="Twitter">Twitter 用户名</param>
/// <param name="Type">User / Organization</param>
/// <param name="Followers">关注者</param>
/// <param name="Following">正在关注</param>
/// <param name="PublicRepos">公开仓库</param>
/// <param name="PublicGists">公开 Gist</param>
/// <param name="CreatedAt">加入时间</param>
/// <param name="UpdatedAt">资料更新时间</param>
/// <param name="Hireable">是否接受工作邀请</param>
public sealed record GitHubUserInfo(
    string Login,
    string Name,
    string HtmlUrl,
    string AvatarUrl,
    string AvatarDataUri,
    string Bio,
    string Company,
    string Blog,
    string Location,
    string Twitter,
    string Type,
    int Followers,
    int Following,
    int PublicRepos,
    int PublicGists,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    bool Hireable);

/// <summary>
/// GitHub 接口出错，消息可以直接给用户看
/// </summary>
public sealed class GitHubApiException : Exception
{
    /// <summary>
    /// 建一个接口异常
    /// </summary>
    /// <param name="message">给用户看的消息</param>
    /// <param name="inner">底层异常</param>
    public GitHubApiException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>
/// 拉仓库信息的接口，测试里可以换成假实现
/// </summary>
public interface IGitHubRepoClient
{
    /// <summary>
    /// 拉一个仓库
    /// </summary>
    /// <param name="accessToken">GitHub Token，可空</param>
    /// <param name="repo">仓库</param>
    /// <param name="fetchAvatar">是否把头像也拉下来嵌成 data URI</param>
    /// <param name="timeoutMs">超时（毫秒）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>仓库信息</returns>
    Task<GitHubRepoInfo> GetAsync(string accessToken, GitHubRepoRef repo, bool fetchAvatar, bool includeReadme,
        int timeoutMs, CancellationToken cancellationToken = default);

    /// <summary>
    /// 拉一个用户
    /// </summary>
    /// <param name="accessToken">GitHub Token，可空</param>
    /// <param name="user">用户</param>
    /// <param name="fetchAvatar">是否把头像也拉下来嵌成 data URI</param>
    /// <param name="timeoutMs">超时（毫秒）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>用户信息</returns>
    Task<GitHubUserInfo> GetUserAsync(string accessToken, GitHubUserRef user, bool fetchAvatar, int timeoutMs,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// GitHub REST 客户端：GET /repos/{owner}/{repo}
/// </summary>
public sealed class GitHubRepoClient : IGitHubRepoClient, IDisposable
{
    private const string Api = "https://api.github.com";

    /// <summary>
    /// 头像最大多少字节，太大就不嵌进 HTML 了
    /// </summary>
    private const int MaxAvatarBytes = 512 * 1024;

    /// <summary>
    /// README HTML 最大多少字节，太大就只渲染卡片
    /// </summary>
    private const int MaxReadmeBytes = 800 * 1024;

    /// <summary>
    /// README 里最多内嵌几张图，太多就不折腾了
    /// </summary>
    private const int MaxInlineImages = 12;

    /// <summary>
    /// 单张图最大字节数
    /// </summary>
    private const int MaxInlineBytes = 1_500_000;

    /// <summary>
    /// 内嵌图片 base64 的总预算，别把 NavigateToString 撑爆
    /// </summary>
    private const int MaxInlineTotal = 1_100_000;

    private readonly HttpClient _http;

    /// <summary>
    /// 建一个客户端
    /// </summary>
    /// <param name="handler">测试用的消息处理器，为空时用默认的</param>
    public GitHubRepoClient(HttpMessageHandler? handler = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler, false);
        _http.Timeout = Timeout.InfiniteTimeSpan;
    }

    /// <inheritdoc/>
    public async Task<GitHubRepoInfo> GetAsync(string accessToken, GitHubRepoRef repo, bool fetchAvatar,
        bool includeReadme, int timeoutMs, CancellationToken cancellationToken = default)
    {
        if (timeoutMs <= 0)
        {
            timeoutMs = 10_000;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(timeoutMs);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Api}/repos/{repo.Owner}/{repo.Name}");

            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-GitHubCard/1.0");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken.Trim());
            }

            using var response = await _http.SendAsync(request, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                throw CreateStatusError(response, "仓库不存在，或者没有访问权限");
            }

            var json = await response.Content.ReadAsStringAsync(timeout.Token);
            var info = Parse(json, repo);

            if (includeReadme)
            {
                var readme = await FetchReadmeAsync(accessToken, repo, timeoutMs, cancellationToken);

                if (readme.Length > 0)
                {
                    info = info with
                    {
                        ReadmeHtml = await InlineImagesAsync(readme, repo, info.DefaultBranch, accessToken)
                    };
                }
            }

            if (fetchAvatar && info.AvatarDataUri.Length == 0 && info.AvatarUrl.Length > 0)
            {
                var avatar = await FetchAvatarAsync(info.AvatarUrl, timeoutMs, cancellationToken);

                if (avatar.Length > 0)
                {
                    info = info with { AvatarDataUri = avatar };
                }
            }

            return info;
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new GitHubApiException("请求超时", e);
        }
        catch (HttpRequestException e)
        {
            throw new GitHubApiException("网络请求失败：" + e.Message, e);
        }
        catch (JsonException e)
        {
            throw new GitHubApiException("GitHub 接口返回的数据格式不对", e);
        }
    }

    /// <inheritdoc/>
    public async Task<GitHubUserInfo> GetUserAsync(string accessToken, GitHubUserRef user, bool fetchAvatar,
        int timeoutMs, CancellationToken cancellationToken = default)
    {
        if (timeoutMs <= 0)
        {
            timeoutMs = 10_000;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(timeoutMs);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"{Api}/users/{Uri.EscapeDataString(user.Login)}");

            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-GitHubCard/1.0");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken.Trim());
            }

            using var response = await _http.SendAsync(request, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                throw CreateStatusError(response, "用户不存在，或者没有访问权限");
            }

            var json = await response.Content.ReadAsStringAsync(timeout.Token);
            var info = ParseUser(json, user);

            if (fetchAvatar && info.AvatarDataUri.Length == 0 && info.AvatarUrl.Length > 0)
            {
                var avatar = await FetchAvatarAsync(info.AvatarUrl, timeoutMs, cancellationToken);

                if (avatar.Length > 0)
                {
                    info = info with { AvatarDataUri = avatar };
                }
            }

            return info;
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new GitHubApiException("请求超时", e);
        }
        catch (HttpRequestException e)
        {
            throw new GitHubApiException("网络请求失败：" + e.Message, e);
        }
        catch (JsonException e)
        {
            throw new GitHubApiException("GitHub 接口返回的数据格式不对", e);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
    }

    /// <summary>
    /// 拉仓库 README，让 GitHub 直接渲染成 HTML；没有 README 时返回空
    /// </summary>
    private async Task<string> FetchReadmeAsync(string accessToken, GitHubRepoRef repo, int timeoutMs,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(timeoutMs);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"{Api}/repos/{repo.Owner}/{repo.Name}/readme");

            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github.html+json");
            request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-GitHubCard/1.0");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken.Trim());
            }

            using var response = await _http.SendAsync(request, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                return "";
            }

            var html = await response.Content.ReadAsStringAsync(timeout.Token);

            return html.Length <= MaxReadmeBytes ? html : "";
        }
        catch
        {
            // README 拉不到就只渲染仓库卡片，不影响主流程
            return "";
        }
    }

    /// <summary>
    /// README 里的图片先下下来转成 data URI：WebView2 直接加载远端图又慢又容易裂
    /// </summary>
    private async Task<string> InlineImagesAsync(string html, GitHubRepoRef repo, string branch,
        string? accessToken)
    {
        if (!html.Contains("<img", StringComparison.OrdinalIgnoreCase))
        {
            return html;
        }

        // srcset 里的地址浏览器会优先用，统一删掉走 src
        html = Regex.Replace(html, @"\s+srcset\s*=\s*""[^""]*""", "", RegexOptions.IgnoreCase);

        var pattern = @"<img\b[^>]*?\bsrc\s*=\s*""([^""]+)""";

        var srcs = Regex.Matches(html, pattern, RegexOptions.IgnoreCase)
            .Select(match => match.Groups[1].Value)
            .Where(src => !src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Take(MaxInlineImages)
            .ToList();

        if (srcs.Count == 0)
        {
            return html;
        }

        var rawBase = $"https://raw.githubusercontent.com/{repo.Owner}/{repo.Name}/{branch}/";
        var githubBase = $"https://github.com/{repo.Owner}/{repo.Name}/raw/{branch}/";

        var budget = MaxInlineTotal;
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var gate = new SemaphoreSlim(6);

        var downloads = await Task.WhenAll(srcs.Select(async src =>
        {
            try
            {
                await gate.WaitAsync(lifetime.Token);
            }
            catch
            {
                return (Src: src, Data: ((byte[] Data, string Type)?)null);
            }

            try
            {
                var urls = ResolveImageUrls(src, rawBase, githubBase);

                return (Src: src, Data: await DownloadImageAsync(urls, accessToken, lifetime.Token));
            }
            finally
            {
                gate.Release();
            }
        }));

        foreach (var (src, data) in downloads)
        {
            if (data is null)
            {
                continue;
            }

            var encoded = Convert.ToBase64String(data.Value.Data);

            if (encoded.Length > budget)
            {
                continue;
            }

            budget -= encoded.Length;
            map[src] = "data:" + data.Value.Type + ";base64," + encoded;
        }

        if (map.Count == 0)
        {
            return html;
        }

        return Regex.Replace(html, pattern, match =>
        {
            var src = match.Groups[1].Value;

            return map.TryGetValue(src, out var dataUri) ? match.Value.Replace(src, dataUri) : match.Value;
        }, RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// 图片地址换成可下载的绝对地址：相对路径先试 github.com 的 raw，再试 raw.githubusercontent.com
    /// </summary>
    private static List<string> ResolveImageUrls(string src, string rawBase, string githubBase)
    {
        var urls = new List<string>();

        if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            urls.Add(src.Replace("&amp;", "&"));

            return urls;
        }

        if (src.StartsWith("//", StringComparison.Ordinal))
        {
            urls.Add("https:" + src);

            return urls;
        }

        var path = src.Replace("&amp;", "&").TrimStart('/');

        if (path.StartsWith("./", StringComparison.Ordinal))
        {
            path = path[2..];
        }

        urls.Add(githubBase + path);
        urls.Add(rawBase + path);

        return urls;
    }

    /// <summary>
    /// 下载一张图，地址挨个试，失败换下一个
    /// </summary>
    private async Task<(byte[] Data, string Type)?> DownloadImageAsync(List<string> urls, string? accessToken,
        CancellationToken cancellationToken)
    {
        foreach (var url in urls)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);

                request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-GitHubCard/1.0");
                request.Headers.TryAddWithoutValidation("Accept", "image/*");

                if (!string.IsNullOrWhiteSpace(accessToken))
                {
                    request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken.Trim());
                }

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                timeout.CancelAfter(TimeSpan.FromSeconds(8));

                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                var type = response.Content.Headers.ContentType?.MediaType ?? "";

                if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var data = await response.Content.ReadAsByteArrayAsync(timeout.Token);

                if (data.Length is 0 or > MaxInlineBytes)
                {
                    continue;
                }

                return (data, type);
            }
            catch
            {
                // 换下一个地址再试
            }
        }

        return null;
    }

    /// <summary>
    /// 拉 avatars.githubusercontent.com 的图，转成 data URI
    /// </summary>
    private async Task<string> FetchAvatarAsync(string url, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var avatarUri)
            || avatarUri.Scheme != Uri.UriSchemeHttps
            || !avatarUri.Host.EndsWith("githubusercontent.com", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(timeoutMs);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            request.Headers.TryAddWithoutValidation("Accept", "image/avif,image/webp,image/png,image/*");
            request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-GitHubCard/1.0");

            using var response = await _http.SendAsync(request, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                return "";
            }

            var type = response.Content.Headers.ContentType?.MediaType ?? "image/png";

            if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token);

            if (bytes.Length == 0 || bytes.Length > MaxAvatarBytes)
            {
                return "";
            }

            return "data:" + type + ";base64," + Convert.ToBase64String(bytes);
        }
        catch
        {
            // 头像拉不到就用首字母，别影响整张图
            return "";
        }
    }

    /// <summary>
    /// 把非 2xx 的状态转成用户能看懂的异常
    /// </summary>
    private static GitHubApiException CreateStatusError(HttpResponseMessage response, string notFound)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new GitHubApiException(notFound);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return new GitHubApiException("GitHub Token 无效");
        }

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            var remaining = response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
                ? values.FirstOrDefault()?.Trim()
                : null;

            return remaining == "0"
                ? new GitHubApiException("GitHub 接口限流，配置 Token 或稍后再试")
                : new GitHubApiException("GitHub 拒绝访问（403）");
        }

        return new GitHubApiException($"GitHub 接口返回 HTTP {(int)response.StatusCode}");
    }

    /// <summary>
    /// 解析用户 JSON
    /// </summary>
    private static GitHubUserInfo ParseUser(string json, GitHubUserRef user)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new GitHubApiException("GitHub 接口返回的数据格式不对");
        }

        var login = ReadString(root, "login");

        if (login.Length == 0)
        {
            login = user.Login;
        }

        var htmlUrl = ReadString(root, "html_url");

        if (htmlUrl.Length == 0)
        {
            htmlUrl = $"https://github.com/{login}";
        }

        var type = ReadString(root, "type");

        if (type.Length == 0)
        {
            type = "User";
        }

        return new GitHubUserInfo(
            login,
            ReadString(root, "name"),
            htmlUrl,
            ReadString(root, "avatar_url"),
            "",
            ReadString(root, "bio"),
            ReadString(root, "company"),
            ReadString(root, "blog"),
            ReadString(root, "location"),
            ReadString(root, "twitter_username"),
            type,
            ReadInt(root, "followers"),
            ReadInt(root, "following"),
            ReadInt(root, "public_repos"),
            ReadInt(root, "public_gists"),
            ReadDate(root, "created_at"),
            ReadDate(root, "updated_at"),
            ReadBool(root, "hireable"));
    }

    /// <summary>
    /// 解析仓库 JSON
    /// </summary>
    private static GitHubRepoInfo Parse(string json, GitHubRepoRef repo)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new GitHubApiException("GitHub 接口返回的数据格式不对");
        }

        var owner = root.TryGetProperty("owner", out var ownerNode) && ownerNode.ValueKind == JsonValueKind.Object
            ? ReadString(ownerNode, "login")
            : repo.Owner;

        var name = ReadString(root, "name");

        if (name.Length == 0)
        {
            name = repo.Name;
        }

        if (owner.Length == 0)
        {
            owner = repo.Owner;
        }

        var fullName = ReadString(root, "full_name");

        if (fullName.Length == 0)
        {
            fullName = owner + "/" + name;
        }

        var htmlUrl = ReadString(root, "html_url");

        if (htmlUrl.Length == 0)
        {
            htmlUrl = $"https://github.com/{owner}/{name}";
        }

        var avatarUrl = root.TryGetProperty("owner", out var avatarNode)
                        && avatarNode.ValueKind == JsonValueKind.Object
            ? ReadString(avatarNode, "avatar_url")
            : "";

        var topics = new List<string>();

        if (root.TryGetProperty("topics", out var topicNode) && topicNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in topicNode.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                {
                    topics.Add(item.GetString()!.Trim());
                }
            }
        }

        var license = "";

        if (root.TryGetProperty("license", out var licenseNode) && licenseNode.ValueKind == JsonValueKind.Object)
        {
            license = ReadString(licenseNode, "spdx_id");

            if (license is "" or "NOASSERTION")
            {
                license = ReadString(licenseNode, "name");
            }
        }

        if (license is "NOASSERTION" or "Other")
        {
            license = "";
        }

        return new GitHubRepoInfo(
            owner,
            name,
            fullName,
            ReadString(root, "description"),
            htmlUrl,
            avatarUrl,
            "",
            ReadInt(root, "stargazers_count"),
            ReadInt(root, "forks_count"),
            ReadInt(root, "subscribers_count"),
            ReadInt(root, "open_issues_count"),
            ReadString(root, "language"),
            license,
            topics,
            ReadBool(root, "archived"),
            ReadBool(root, "private"),
            ReadString(root, "default_branch"),
            ReadString(root, "homepage"),
            ReadDate(root, "created_at"),
            ReadDate(root, "updated_at"),
            ReadDate(root, "pushed_at"),
            ReadLong(root, "size"),
            "");
    }

    /// <summary>
    /// 读字符串字段
    /// </summary>
    private static string ReadString(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() ?? ""
            : "";
    }

    /// <summary>
    /// 读整数字段
    /// </summary>
    private static int ReadInt(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return (int)Math.Clamp(number, 0, int.MaxValue);
        }

        if (value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            return (int)Math.Clamp(number, 0, int.MaxValue);
        }

        return 0;
    }

    /// <summary>
    /// 读 long 字段
    /// </summary>
    private static long ReadLong(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return Math.Max(0, number);
        }

        if (value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            return Math.Max(0, number);
        }

        return 0;
    }

    /// <summary>
    /// 读布尔字段
    /// </summary>
    private static bool ReadBool(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    }

    /// <summary>
    /// 读 ISO 时间
    /// </summary>
    private static DateTimeOffset? ReadDate(JsonElement item, string name)
    {
        var text = ReadString(item, name);

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
            ? value
            : null;
    }
}
