using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;

namespace McmodPlugin;

/// <summary>
/// MC百科模组搜索插件：/mcmod 关键词 [页码]，调 api.coloryr.com/findmod，
/// 把结果整理成「名称 + mcmod.cn 链接」发回去
/// </summary>
public class PluginMain : IBasePlugin
{
    private static readonly Logger Log = LogManager.GetLogger("Mcmod");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly McmodClient _client = new();
    private readonly Dictionary<string, long> _cooldowns = new(StringComparer.Ordinal);
    private readonly object _cooldownLock = new();
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _keywords = new(StringComparer.Ordinal);

    private string _path = "";
    private McmodConfig _config = new();
    private volatile bool _enabled;
    private int _queries;
    private int _failures;

    private StateValueHandle? _queryState;
    private StateValueHandle? _failureState;
    private StateValueHandle? _lastKeywordState;
    private StateValueHandle? _lastCountState;
    private StateKvHandle? _keywordState;

    /// <summary>
    /// 测试里换成假搜索器；为空时用真实接口
    /// </summary>
    internal IMcmodSearcher? SearcherOverride { get; set; }

    /// <summary>
    /// 当前配置，测试用
    /// </summary>
    internal McmodConfig Config => _config;

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <inheritdoc/>
    public bool Init(string path)
    {
        _path = path;

        try
        {
            if (!string.IsNullOrEmpty(path))
            {
                Directory.CreateDirectory(path);
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "创建插件配置目录失败");

            return false;
        }

        ReadConfig();

        return true;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        ReadConfig();

        return true;
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadConfig();
        _cache.Clear();
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        _enabled = true;

        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        _enabled = false;

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _enabled = false;

        lock (_cooldownLock)
        {
            _cooldowns.Clear();
        }

        _cache.Clear();
        _client.Dispose();

        return true;
    }

    /// <inheritdoc/>
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return _config.ToConfigMap();
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data is null)
        {
            return;
        }

        var config = _config;

        if (data.TryGetValue("Heads", out var heads) && heads is ConfigListMap headsMap)
        {
            config.Heads = headsMap.Value?.ToList() ?? [];
        }

        if (data.TryGetValue("Help", out var help) && help is ConfigStringMap helpMap)
        {
            config.Help = helpMap.Value;
        }

        if (data.TryGetValue("UseMarkdown", out var markdown) && markdown is ConfigBoolMap markdownMap)
        {
            config.UseMarkdown = markdownMap.Value;
        }

        if (data.TryGetValue("MaxResults", out var max) && max is ConfigIntMap maxMap)
        {
            config.MaxResults = maxMap.Value;
        }

        if (data.TryGetValue("GameVersion", out var version) && version is ConfigStringMap versionMap)
        {
            config.GameVersion = versionMap.Value;
        }

        if (data.TryGetValue("Loader", out var loader) && loader is ConfigEnumMap loaderMap)
        {
            config.Loader = loaderMap.Value;
        }

        if (data.TryGetValue("IncludeModPacks", out var packs) && packs is ConfigBoolMap packsMap)
        {
            config.IncludeModPacks = packsMap.Value;
        }

        if (data.TryGetValue("ShowAuthor", out var author) && author is ConfigBoolMap authorMap)
        {
            config.ShowAuthor = authorMap.Value;
        }

        if (data.TryGetValue("CooldownSeconds", out var cooldown) && cooldown is ConfigIntMap cooldownMap)
        {
            config.CooldownSeconds = cooldownMap.Value;
        }

        if (data.TryGetValue("CacheSeconds", out var cache) && cache is ConfigIntMap cacheMap)
        {
            config.CacheSeconds = cacheMap.Value;
        }

        if (data.TryGetValue("TimeoutMs", out var timeout) && timeout is ConfigIntMap timeoutMap)
        {
            config.TimeoutMs = timeoutMap.Value;
        }

        if (data.TryGetValue("ApiUrl", out var api) && api is ConfigStringMap apiMap)
        {
            config.ApiUrl = apiMap.Value;
        }

        config.Normalize();
        SaveConfig();
        _cache.Clear();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(async e => await HandleAsync(e.Message, e.Reply));

        _queryState = register.RegisterState("queries", "搜索次数", "累计回复的模组搜索次数");
        _failureState = register.RegisterState("failures", "失败次数", "接口请求失败的次数");
        _lastKeywordState = register.RegisterState("last_keyword", "最近关键词", "最近一次搜索的关键词");
        _lastCountState = register.RegisterState("last_count", "最近结果数", "最近一次搜索命中的总数");
        _keywordState = register.RegisterKvState("keywords", "关键词次数", "各关键词被搜索的次数");
    }

    /// <summary>
    /// 处理一条消息；测试里直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <param name="reply">回复回调，可以调多次</param>
    internal async Task HandleAsync(ProxyMessage message, Func<BaseMessage, Task> reply)
    {
        if (!_enabled || message is null || reply is null)
        {
            return;
        }

        var text = McmodText.Extract(message.Message).Trim();

        if (text.Length == 0)
        {
            return;
        }

        var config = _config;
        var command = McmodCommandParser.Parse(text, config.Heads, config.ResolveHelp());

        if (!command.IsCommand)
        {
            return;
        }

        if (command.Kind == McmodCommandKind.Help)
        {
            await reply(BuildText(McmodFormatter.Help(config), config.UseMarkdown));

            return;
        }

        if (command.Kind == McmodCommandKind.Invalid)
        {
            await reply(BuildText(command.Message, config.UseMarkdown));

            return;
        }

        if (IsCoolingDown(message, out var remaining))
        {
            await reply(BuildText($"搜索太频繁了，{remaining} 秒后再试", config.UseMarkdown));

            return;
        }

        var (page, error) = await GetPageAsync(command, config);

        if (page is null)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));

            await reply(BuildText("搜索失败：" + error + "\n稍后再试", config.UseMarkdown));

            return;
        }

        var head = config.Heads.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim() ?? "/mcmod";

        await reply(BuildText(McmodFormatter.Build(page, command.Keyword, config.MaxResults, head,
            config.UseMarkdown, config.ShowAuthor), config.UseMarkdown));

        _queryState?.Set(Interlocked.Increment(ref _queries));
        _lastKeywordState?.Set(command.Keyword);
        _lastCountState?.Set((int)Math.Min(page.Total, int.MaxValue));
        _keywordState?.Set(command.Keyword, _keywords.AddOrUpdate(command.Keyword, 1, (_, count) => count + 1));

        Log.Debug($"MC百科搜索：{command.Keyword} 第 {command.Page} 页，{page.Entries.Count} 条");
    }

    /// <summary>
    /// 取一页结果，先看缓存
    /// </summary>
    private async Task<(McmodSearchPage? Page, string? Error)> GetPageAsync(McmodCommand command, McmodConfig config)
    {
        var cacheKey = BuildCacheKey(command, config);

        if (config.CacheSeconds > 0
            && _cache.TryGetValue(cacheKey, out var cached)
            && (DateTime.UtcNow - cached.At).TotalSeconds < config.CacheSeconds)
        {
            return (cached.Page, null);
        }

        try
        {
            var query = new McmodQuery(command.Keyword, command.Page - 1, config.GameVersion,
                config.LoaderId, config.IncludeModPacks);

            var searcher = SearcherOverride ?? _client;
            var page = await searcher.SearchAsync(config.ApiUrl, query, config.TimeoutMs);

            if (config.CacheSeconds > 0)
            {
                _cache[cacheKey] = new CacheEntry(DateTime.UtcNow, page);
                TrimCache(config.CacheSeconds);
            }

            return (page, null);
        }
        catch (McmodException e)
        {
            Log.Warn(e, "MC百科搜索失败");

            return (null, e.Message);
        }
        catch (Exception e)
        {
            Log.Error(e, "MC百科搜索异常");

            return (null, "网络或接口异常");
        }
    }

    /// <summary>
    /// 缓存键：关键词 + 页码 + 版本 + 加载器 + 是否含整合包
    /// </summary>
    private static string BuildCacheKey(McmodCommand command, McmodConfig config)
    {
        return $"{command.Keyword.ToLowerInvariant()}|{command.Page}|{config.GameVersion}|{config.Loader}|{config.IncludeModPacks}";
    }

    /// <summary>
    /// 缓存太多时清掉过期的，还多就整个清空
    /// </summary>
    private void TrimCache(int cacheSeconds)
    {
        if (_cache.Count <= 256)
        {
            return;
        }

        var expire = DateTime.UtcNow.AddSeconds(-Math.Max(cacheSeconds, 1));

        foreach (var item in _cache)
        {
            if (item.Value.At < expire)
            {
                _cache.TryRemove(item.Key, out _);
            }
        }

        if (_cache.Count > 256)
        {
            _cache.Clear();
        }
    }

    /// <summary>
    /// 同一个人的冷却
    /// </summary>
    private bool IsCoolingDown(ProxyMessage message, out int remaining)
    {
        remaining = 0;

        if (_config.CooldownSeconds <= 0)
        {
            return false;
        }

        var key = $"{message.Id}|{message.Uuid}|{message.Sender}";
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        lock (_cooldownLock)
        {
            if (_cooldowns.TryGetValue(key, out var last))
            {
                var elapsed = now - last;

                if (elapsed < _config.CooldownSeconds)
                {
                    remaining = (int)(_config.CooldownSeconds - elapsed);

                    return true;
                }
            }

            if (_cooldowns.Count > 2048)
            {
                var expire = now - _config.CooldownSeconds * 2L;

                foreach (var item in _cooldowns)
                {
                    if (item.Value < expire)
                    {
                        _cooldowns.Remove(item.Key);
                    }
                }
            }

            _cooldowns[key] = now;

            return false;
        }
    }

    /// <summary>
    /// 按配置发文本或 markdown
    /// </summary>
    private static BaseMessage BuildText(string text, bool markdown)
    {
        return markdown ? new MarkdownMessage(text) : new TextMessage(text);
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new McmodConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<McmodConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new McmodConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new McmodConfig();
            }
        }

        config.Normalize();
        _config = config;
    }

    /// <summary>
    /// 写配置
    /// </summary>
    private void SaveConfig()
    {
        var file = ConfigFile;

        if (string.IsNullOrEmpty(file))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_path);
            File.WriteAllText(file, JsonSerializer.Serialize(_config, JsonOptions));
        }
        catch (Exception e)
        {
            Log.Error(e, "保存配置失败");
        }
    }

    /// <summary>
    /// 缓存项
    /// </summary>
    private sealed record CacheEntry(DateTime At, McmodSearchPage Page);
}
