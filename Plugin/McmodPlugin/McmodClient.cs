using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace McmodPlugin;

/// <summary>
/// 搜索接口的参数
/// </summary>
/// <param name="Keyword">关键词</param>
/// <param name="Page">页码，从 0 开始</param>
/// <param name="Version">游戏版本，空表示不限</param>
/// <param name="LoaderId">加载器编号：0 任意 / 1 Forge / 2 Fabric / 3 Quilt / 4 NeoForge</param>
/// <param name="IncludeModPacks">是否包含整合包</param>
public sealed record McmodQuery(string Keyword, int Page, string Version, int LoaderId, bool IncludeModPacks);

/// <summary>
/// 一条 MC百科条目
/// </summary>
/// <param name="Id">百科条目 ID</param>
/// <param name="Name">名称</param>
/// <param name="Type">0 模组 / 1 整合包</param>
/// <param name="Author">作者，接口没给就是空</param>
/// <param name="Url">mcmod.cn 条目地址</param>
public sealed record McmodEntry(long Id, string Name, int Type, string Author, string Url)
{
    /// <summary>
    /// 是不是整合包
    /// </summary>
    public bool IsModPack => Type == 1;
}

/// <summary>
/// 一页搜索结果
/// </summary>
/// <param name="Total">命中总数</param>
/// <param name="Page">页码，从 0 开始</param>
/// <param name="RawCount">接口这一页返回的条目数，过滤前</param>
/// <param name="Entries">过滤后的条目</param>
public sealed record McmodSearchPage(long Total, int Page, int RawCount, IReadOnlyList<McmodEntry> Entries);

/// <summary>
/// 搜索接口出错，消息可以直接给用户看
/// </summary>
public sealed class McmodException : Exception
{
    /// <summary>
    /// 建一个接口异常
    /// </summary>
    /// <param name="message">给用户看的消息</param>
    /// <param name="inner">底层异常</param>
    public McmodException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>
/// 搜索接口，插件只依赖这个接口，测试里可以换成假实现
/// </summary>
public interface IMcmodSearcher
{
    /// <summary>
    /// 搜一页
    /// </summary>
    /// <param name="apiUrl">接口地址</param>
    /// <param name="query">搜索参数</param>
    /// <param name="timeoutMs">超时（毫秒）</param>
    /// <param name="token">取消令牌</param>
    /// <returns>一页结果</returns>
    Task<McmodSearchPage> SearchAsync(string apiUrl, McmodQuery query, int timeoutMs,
        CancellationToken token = default);
}

/// <summary>
/// 调用 api.coloryr.com 的 findmod 接口：
/// POST { "type": 2, "ids": [关键词, 页码(从 0 开始), "", 游戏版本, 加载器编号] }
/// </summary>
public sealed class McmodClient : IMcmodSearcher, IDisposable
{
    /// <summary>
    /// 接口一页返回多少条
    /// </summary>
    public const int PageSize = 20;

    private readonly HttpClient _http;

    /// <summary>
    /// 建一个客户端
    /// </summary>
    /// <param name="handler">测试用的消息处理器，为空时用默认的</param>
    public McmodClient(HttpMessageHandler? handler = null)
    {
        _http = handler is null
            ? new HttpClient()
            : new HttpClient(handler, false);

        _http.Timeout = Timeout.InfiniteTimeSpan;
    }

    /// <inheritdoc/>
    public async Task<McmodSearchPage> SearchAsync(string apiUrl, McmodQuery query, int timeoutMs,
        CancellationToken token = default)
    {
        if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new McmodException("接口地址不合法");
        }

        if (timeoutMs <= 0)
        {
            timeoutMs = 10_000;
        }

        var body = JsonSerializer.Serialize(new
        {
            type = 2,
            ids = new[]
            {
                query.Keyword,
                query.Page.ToString(CultureInfo.InvariantCulture),
                "",
                query.Version,
                query.LoaderId.ToString(CultureInfo.InvariantCulture)
            }
        });

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);

        timeout.CancelAfter(timeoutMs);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };

            request.Headers.TryAddWithoutValidation("User-Agent", "PlugBotSharp-Mcmod/1.0");
            request.Headers.TryAddWithoutValidation("Accept", "application/json");

            using var response = await _http.SendAsync(request, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                throw new McmodException($"接口返回 HTTP {(int)response.StatusCode}");
            }

            var json = await response.Content.ReadAsStringAsync(timeout.Token);

            return Parse(json, query);
        }
        catch (OperationCanceledException e) when (!token.IsCancellationRequested)
        {
            throw new McmodException("请求超时", e);
        }
        catch (HttpRequestException e)
        {
            throw new McmodException("网络请求失败：" + e.Message, e);
        }
        catch (JsonException e)
        {
            throw new McmodException("接口返回的数据不是 JSON", e);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
    }

    /// <summary>
    /// 解析接口返回
    /// </summary>
    private static McmodSearchPage Parse(string json, McmodQuery query)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new McmodException("接口返回的数据格式不对");
        }

        var res = ReadInt(root, "res", -1);

        if (res != 100)
        {
            throw new McmodException($"接口返回 res={res}");
        }

        var count = ReadLong(root, "count");
        var entries = new List<McmodEntry>();
        var rawCount = 0;

        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in data.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                rawCount++;

                var item = property.Value;
                var id = ReadLong(item, "mcmod_id");
                var name = ReadString(item, "mcmod_name");

                if (id <= 0 || name.Length == 0)
                {
                    continue;
                }

                var type = ReadInt(item, "mcmod_type");

                if (type != 0 && !query.IncludeModPacks)
                {
                    continue;
                }

                entries.Add(new McmodEntry(id, name, type, ReadString(item, "mcmod_author"),
                    $"https://www.mcmod.cn/class/{id}.html"));
            }
        }

        var total = count > 0 ? count : query.Page * PageSize + rawCount;

        return new McmodSearchPage(total, query.Page, rawCount, entries);
    }

    /// <summary>
    /// 读字符串字段，去掉前后空白
    /// </summary>
    private static string ReadString(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() ?? ""
            : "";
    }

    /// <summary>
    /// 读整数字段，数字和数字字符串都认
    /// </summary>
    private static long ReadLong(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return 0;
    }

    /// <summary>
    /// 读 int 字段，超出范围就截断
    /// </summary>
    private static int ReadInt(JsonElement item, string name, int fallback = 0)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return fallback;
    }
}
