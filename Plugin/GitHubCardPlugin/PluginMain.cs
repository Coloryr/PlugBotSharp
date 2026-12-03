using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;

namespace GitHubCardPlugin;

/// <summary>
/// GitHub 仓库卡片插件：/gh owner/repo，拉仓库信息，拼 HTML 卡片，用 WebView2 截图发出去
/// </summary>
public class PluginMain : IBasePlugin
{
    private static readonly Logger Log = LogManager.GetLogger("GitHubCard");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly GitHubRepoClient _client = new();
    private readonly Dictionary<string, long> _cooldowns = new(StringComparer.Ordinal);
    private readonly object _cooldownLock = new();
    private readonly object _rendererLock = new();
    private readonly ConcurrentDictionary<string, ImageCacheEntry> _imageCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _repos = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, GitHubRepoRef> _lastRepos = new(StringComparer.Ordinal);

    private string _path = "";
    private GitHubCardConfig _config = new();
    private volatile bool _enabled;
    private int _queries;
    private int _renders;
    private int _cacheHits;
    private int _failures;

    private IHtmlRenderer? _renderer;

    private StateValueHandle? _queryState;
    private StateValueHandle? _renderState;
    private StateValueHandle? _cacheState;
    private StateValueHandle? _failureState;
    private StateValueHandle? _lastRepoState;
    private StateKvHandle? _repoState;

    /// <summary>
    /// 测试里换成假的 GitHub 客户端
    /// </summary>
    internal IGitHubRepoClient? ClientOverride { get; set; }

    /// <summary>
    /// 测试里换成假的渲染器
    /// </summary>
    internal IHtmlRenderer? RendererOverride { get; set; }

    /// <summary>
    /// 当前配置，测试用
    /// </summary>
    internal GitHubCardConfig Config => _config;

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 渲染出来的图片目录
    /// </summary>
    public string ImageFolder => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "images");

    /// <inheritdoc/>
    public bool Init(string path)
    {
        _path = path;

        try
        {
            if (!string.IsNullOrEmpty(path))
            {
                Directory.CreateDirectory(path);
                Directory.CreateDirectory(Path.Combine(path, "images"));
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "创建插件配置目录失败");

            return false;
        }

        ReadConfig();
        CleanupImages();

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
        _imageCache.Clear();
        DisposeRenderer();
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
        DisposeRenderer();

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _enabled = false;
        DisposeRenderer();
        _client.Dispose();

        lock (_cooldownLock)
        {
            _cooldowns.Clear();
        }

        _imageCache.Clear();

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

        if (data.TryGetValue("Token", out var token) && token is ConfigStringMap tokenMap)
        {
            config.Token = tokenMap.Value;
        }

        if (data.TryGetValue("Width", out var width) && width is ConfigIntMap widthMap)
        {
            config.Width = widthMap.Value;
        }

        if (data.TryGetValue("Theme", out var theme) && theme is ConfigEnumMap themeMap)
        {
            config.Theme = themeMap.Value;
        }

        if (data.TryGetValue("ShowAvatar", out var avatar) && avatar is ConfigBoolMap avatarMap)
        {
            config.ShowAvatar = avatarMap.Value;
        }

        if (data.TryGetValue("ShowTopics", out var topics) && topics is ConfigBoolMap topicsMap)
        {
            config.ShowTopics = topicsMap.Value;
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

        if (data.TryGetValue("RenderTimeoutMs", out var render) && render is ConfigIntMap renderMap)
        {
            config.RenderTimeoutMs = renderMap.Value;
        }

        if (data.TryGetValue("MaxHeight", out var height) && height is ConfigIntMap heightMap)
        {
            config.MaxHeight = heightMap.Value;
        }

        if (data.TryGetValue("ReadmeMaxHeight", out var readmeHeight)
            && readmeHeight is ConfigIntMap readmeHeightMap)
        {
            config.ReadmeMaxHeight = readmeHeightMap.Value;
        }

        if (data.TryGetValue("MaxDescriptionLength", out var description)
            && description is ConfigIntMap descriptionMap)
        {
            config.MaxDescriptionLength = descriptionMap.Value;
        }

        config.Normalize();
        SaveConfig();
        _imageCache.Clear();
        DisposeRenderer();
        CleanupImages();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(async e => await HandleAsync(e.Message, e.Reply));

        _queryState = register.RegisterState("queries", "查询次数", "累计回复的仓库卡片次数");
        _renderState = register.RegisterState("renders", "渲染次数", "实际用 WebView2 渲染图片的次数");
        _cacheState = register.RegisterState("cache_hits", "缓存命中", "直接复用已有图片的次数");
        _failureState = register.RegisterState("failures", "失败次数", "GitHub 接口或渲染失败的次数");
        _lastRepoState = register.RegisterState("last_repo", "最近仓库", "最近一次查询的 owner/repo");
        _repoState = register.RegisterKvState("repos", "仓库次数", "各仓库被查询的次数");
    }

    /// <summary>
    /// 处理一条消息；测试里直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <param name="reply">回复回调</param>
    internal async Task HandleAsync(ProxyMessage message, Func<BaseMessage, Task> reply)
    {
        if (!_enabled || message is null || reply is null)
        {
            return;
        }

        var text = GitHubCardText.Extract(message.Message).Trim();

        if (text.Length == 0)
        {
            return;
        }

        var config = _config;
        var command = GitHubCardCommandParser.Parse(text, config.Heads);

        if (!command.IsCommand)
        {
            return;
        }

        if (command.Kind == GitHubCardCommandKind.Help)
        {
            await reply(new TextMessage(BuildHelp(config)));

            return;
        }

        if (command.Kind == GitHubCardCommandKind.Invalid)
        {
            await reply(new TextMessage(command.Message));

            return;
        }

        GitHubRepoRef repo;

        if (command.Repo is not null)
        {
            repo = command.Repo;
        }
        else if (command.Kind == GitHubCardCommandKind.Readme && TryGetLastRepo(message, out var lastRepo))
        {
            repo = lastRepo;
        }
        else
        {
            var head = config.Heads.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim() ?? "/gh";

            await reply(new TextMessage($"还没有查过仓库，请带上 owner/repo，例如：{head} readme owner/repo"));

            return;
        }

        if (IsCoolingDown(message, out var remaining))
        {
            await reply(new TextMessage($"查询太频繁了，{remaining} 秒后再试"));

            return;
        }

        var readme = command.Kind == GitHubCardCommandKind.Readme;
        var theme = command.Theme ?? config.Theme;
        var cacheKey = BuildCacheKey(repo, config, readme, theme);

        RememberRepo(message, repo);

        if (config.CacheSeconds > 0
            && _imageCache.TryGetValue(cacheKey, out var cached)
            && (DateTime.UtcNow - cached.At).TotalSeconds < config.CacheSeconds
            && File.Exists(cached.Path))
        {
            _cacheState?.Set(Interlocked.Increment(ref _cacheHits));
            _queryState?.Set(Interlocked.Increment(ref _queries));
            _lastRepoState?.Set(repo.FullName);
            _repoState?.Set(repo.FullName, _repos.AddOrUpdate(repo.FullName, 1, (_, count) => count + 1));

            await reply(new ImageFileMessage(cached.Path, ImageType.Png));

            return;
        }

        GitHubRepoInfo info;

        try
        {
            var client = ClientOverride ?? _client;

            info = await client.GetAsync(config.Token, repo, !readme && config.ShowAvatar, readme,
                config.TimeoutMs);
        }
        catch (GitHubApiException e)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Warn(e, "获取 GitHub 仓库失败：" + repo.FullName);

            await reply(new TextMessage("获取仓库失败：" + e.Message));

            return;
        }
        catch (Exception e)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Error(e, "获取 GitHub 仓库异常：" + repo.FullName);

            await reply(new TextMessage("获取仓库失败：网络或接口异常"));

            return;
        }

        if (readme && info.ReadmeHtml.Length == 0)
        {
            _queryState?.Set(Interlocked.Increment(ref _queries));
            _lastRepoState?.Set(repo.FullName);

            await reply(new TextMessage("这个仓库没有 README"));

            return;
        }

        var html = readme
            ? GitHubCardHtml.BuildReadme(info, config, theme)
            : GitHubCardHtml.Build(info, config, DateTimeOffset.UtcNow, theme);
        byte[]? png = null;
        Exception? renderError = null;

        // WebView2 偶尔会在第一次截图时卡住，重建渲染器再试一次
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                png = await GetRenderer().RenderPngAsync(html, config.Width, config.MaxHeight,
                    config.RenderTimeoutMs);
                renderError = null;

                break;
            }
            catch (Exception e)
            {
                renderError = e;
                DisposeRenderer();

                Log.Warn(e, $"渲染 GitHub 图片失败（第 {attempt + 1} 次）：{repo.FullName}");

                if (attempt == 0)
                {
                    await Task.Delay(300);
                }
            }
        }

        if (png is null)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Error(renderError, "渲染 GitHub 图片失败：" + repo.FullName);

            var reason = renderError switch
            {
                HtmlRenderException render => render.Message,
                TimeoutException => "渲染超时",
                _ => "图片渲染异常"
            };

            await reply(new TextMessage("图片渲染失败：" + reason + "\n" + info.HtmlUrl));

            return;
        }

        var path = SaveImage(repo, png, readme);

        if (config.CacheSeconds > 0)
        {
            _imageCache[cacheKey] = new ImageCacheEntry(path, DateTime.UtcNow);
        }

        CleanupImages();

        _renderState?.Set(Interlocked.Increment(ref _renders));
        _queryState?.Set(Interlocked.Increment(ref _queries));
        _lastRepoState?.Set(repo.FullName);
        _repoState?.Set(repo.FullName, _repos.AddOrUpdate(repo.FullName, 1, (_, count) => count + 1));

        Log.Debug($"GitHub {(readme ? "README" : "卡片")}：{repo.FullName} {png.Length} 字节");

        await reply(new ImageFileMessage(path, ImageType.Png));
    }

    /// <summary>
    /// 帮助文本
    /// </summary>
    private static string BuildHelp(GitHubCardConfig config)
    {
        var head = config.Heads.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim() ?? "/gh";
        var theme = config.IsDark ? "深色" : "浅色";

        return GitHubCardCommandParser.Usage(head) +
               $"\n默认主题：{theme}（命令里写 dark / light 可覆盖） · 宽度 {config.Width}px";
    }

    /// <summary>
    /// 图片缓存键：仓库 + 主题 + 宽度 + 头像 / topics 开关 + 描述长度
    /// </summary>
    private static string BuildCacheKey(GitHubRepoRef repo, GitHubCardConfig config, bool readme, string theme)
    {
        return string.Join('|',
            repo.FullName.ToLowerInvariant(),
            readme ? "readme" : "card",
            theme,
            config.Width,
            config.ShowAvatar,
            config.ShowTopics,
            readme ? config.ReadmeMaxHeight : 0,
            config.MaxDescriptionLength);
    }

    /// <summary>
    /// 拿渲染器，第一次用时创建
    /// </summary>
    private IHtmlRenderer GetRenderer()
    {
        if (RendererOverride is not null)
        {
            return RendererOverride;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new HtmlRenderException("图片渲染只支持 Windows（WebView2）");
        }

        lock (_rendererLock)
        {
            return _renderer ??= new WebView2HtmlRenderer(Path.Combine(_path, "webview2"));
        }
    }

    /// <summary>
    /// 关掉渲染器，下次重新建
    /// </summary>
    private void DisposeRenderer()
    {
        lock (_rendererLock)
        {
            try
            {
                _renderer?.Dispose();
            }
            catch (Exception e)
            {
                Log.Warn(e, "关闭 WebView2 渲染器失败");
            }

            _renderer = null;
        }
    }

    /// <summary>
    /// 把 PNG 写到 images 目录
    /// </summary>
    private string SaveImage(GitHubRepoRef repo, byte[] png, bool readme)
    {
        var folder = ImageFolder;

        Directory.CreateDirectory(folder);

        var kind = readme ? "readme" : "card";
        var name = $"{kind}-{Safe(repo.Owner)}-{Safe(repo.Name)}-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid():N}.png";
        var path = Path.Combine(folder, name);

        File.WriteAllBytes(path, png);

        return path;
    }

    /// <summary>
    /// 删掉一小时前的图，太多时只留最新的 100 张
    /// </summary>
    private void CleanupImages()
    {
        var folder = ImageFolder;

        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return;
        }

        try
        {
            var cutoff = DateTime.UtcNow.AddHours(-1);

            foreach (var file in Directory.EnumerateFiles(folder, "*.png"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                    {
                        File.Delete(file);
                    }
                }
                catch
                {
                    // 删不掉就留着
                }
            }

            var files = Directory.EnumerateFiles(folder, "*.png")
                .Select(file => new FileInfo(file))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Skip(100)
                .ToList();

            foreach (var file in files)
            {
                try
                {
                    file.Delete();
                }
                catch
                {
                    // 删不掉就留着
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn(e, "清理 GitHub 卡片图片失败");
        }
    }

    /// <summary>
    /// 文件名里只留安全字符
    /// </summary>
    private static string Safe(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);

        foreach (var ch in value)
        {
            builder.Append(char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_');
        }

        return builder.ToString();
    }

    /// <summary>
    /// 记住这个人最近查的仓库，方便下一条 /gh readme 不带仓库
    /// </summary>
    private void RememberRepo(ProxyMessage message, GitHubRepoRef repo)
    {
        if (_lastRepos.Count > 1024)
        {
            _lastRepos.Clear();
        }

        _lastRepos[$"{message.Id}|{message.Uuid}|{message.Target}|{message.Sender}"] = repo;
    }

    /// <summary>
    /// 取这个人最近查的仓库
    /// </summary>
    private bool TryGetLastRepo(ProxyMessage message, out GitHubRepoRef repo)
    {
        if (_lastRepos.TryGetValue($"{message.Id}|{message.Uuid}|{message.Target}|{message.Sender}", out var value))
        {
            repo = value;

            return true;
        }

        repo = null!;

        return false;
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
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new GitHubCardConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<GitHubCardConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new GitHubCardConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new GitHubCardConfig();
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
    /// 图片缓存项
    /// </summary>
    private sealed record ImageCacheEntry(string Path, DateTime At);
}
