using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace GitHubCardPlugin;

/// <summary>
/// GitHub 仓库卡片插件：/gh owner/repo，拉仓库信息，拼 HTML 卡片，用 WebView2 截图发出去
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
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
    private readonly ConcurrentDictionary<string, int> _users = new(StringComparer.Ordinal);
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
    private StateValueHandle? _lastUserState;
    private StateKvHandle? _repoState;
    private StateKvHandle? _userState;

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

        if (data.TryGetValue("Help", out var help) && help is ConfigStringMap helpMap)
        {
            config.Help = helpMap.Value;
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

        if (data.TryGetValue("QQUrlButton", out var qqButton) && qqButton is ConfigBoolMap qqButtonMap)
        {
            config.QQUrlButton = qqButtonMap.Value;
        }

        if (data.TryGetValue("ShowProgress", out var progress) && progress is ConfigBoolMap progressMap)
        {
            config.ShowProgress = progressMap.Value;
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
        _lastUserState = register.RegisterState("last_user", "最近用户", "最近一次查询的 GitHub 用户名");
        _repoState = register.RegisterKvState("repos", "仓库次数", "各仓库被查询的次数");
        _userState = register.RegisterKvState("users", "用户次数", "各用户被查询的次数");
    }

    /// <summary>
    /// 自定义面板：勾选卡片上要显示的字段，并预览
    /// </summary>
    public List<PanelView> GetPanelView()
    {
        return [GitHubCardPanels.FieldsView()];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        return GitHubCardPanels.Invoke(this, key, argument);
    }

    /// <summary>
    /// 清理图片缓存：内存里的条目和 images 目录的 PNG
    /// </summary>
    /// <returns>删掉的文件数和释放的字节数</returns>
    internal (int Count, long Bytes) ClearImageCache()
    {
        _imageCache.Clear();

        var count = 0;
        long bytes = 0;

        try
        {
            if (Directory.Exists(ImageFolder))
            {
                foreach (var file in Directory.GetFiles(ImageFolder, "*.png"))
                {
                    try
                    {
                        bytes += new FileInfo(file).Length;
                        File.Delete(file);
                        count++;
                    }
                    catch
                    {
                        // 删不掉就跳过，不影响结果
                    }
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn(e, "清理图片缓存失败");
        }

        return (count, bytes);
    }

    /// <summary>
    /// 保存面板勾选的字段
    /// </summary>
    internal (bool Ok, string Message) SaveFields(IReadOnlyList<string> repoFields, IReadOnlyList<string> userFields)
    {
        _config.RepoFields = GitHubCardFields.Clean(repoFields, GitHubCardFields.Repo, false);
        _config.UserFields = GitHubCardFields.Clean(userFields, GitHubCardFields.User, false);
        _config.Normalize();
        SaveConfig();
        _imageCache.Clear();

        return (true, "渲染内容已保存");
    }

    /// <summary>
    /// 面板预览：用当前配置渲染一张示例卡片
    /// </summary>
    internal async Task<byte[]> RenderPreviewAsync(string html, GitHubCardConfig config)
    {
        var (png, error) = await RenderWithRetryAsync(html, "面板预览", config);

        if (png is null)
        {
            throw error is HtmlRenderException render
                ? render
                : new HtmlRenderException("预览渲染失败", error);
        }

        return png;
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
        var command = GitHubCardCommandParser.Parse(text, config.Heads, config.ResolveHelp());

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

        if (command.Kind == GitHubCardCommandKind.User)
        {
            if (command.User is null)
            {
                await reply(new TextMessage("用户名不合法"));

                return;
            }

            await HandleUserAsync(message, command.User, command.Theme ?? config.Theme, config, reply);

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

            var cachedUrl = readme
                ? $"https://github.com/{repo.FullName}#readme"
                : $"https://github.com/{repo.FullName}";

            await reply(BuildImageReply(cached.Path, message, config,
                readme ? repo.FullName + " · README" : repo.FullName,
                cachedUrl,
                readme ? "查看 README" : "打开仓库"));

            return;
        }

        if (config.ShowProgress)
        {
            await reply(new TextMessage("正在查询中…"));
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
        var (png, renderError) = await RenderWithRetryAsync(html, repo.FullName, config);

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

        var path = SaveImage(readme ? "readme" : "card", repo.Owner, repo.Name, png);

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

        await reply(BuildImageReply(path, message, config,
            readme ? info.FullName + " · README" : info.FullName,
            readme ? info.HtmlUrl + "#readme" : info.HtmlUrl,
            readme ? "查看 README" : "打开仓库"));
    }

    /// <summary>
    /// 处理用户卡片
    /// </summary>
    private async Task HandleUserAsync(ProxyMessage message, GitHubUserRef user, string theme,
        GitHubCardConfig config, Func<BaseMessage, Task> reply)
    {
        if (IsCoolingDown(message, out var remaining))
        {
            await reply(new TextMessage($"查询太频繁了，{remaining} 秒后再试"));

            return;
        }

        var cacheKey = BuildUserCacheKey(user, config, theme);

        if (config.CacheSeconds > 0
            && _imageCache.TryGetValue(cacheKey, out var cached)
            && (DateTime.UtcNow - cached.At).TotalSeconds < config.CacheSeconds
            && File.Exists(cached.Path))
        {
            _cacheState?.Set(Interlocked.Increment(ref _cacheHits));
            _queryState?.Set(Interlocked.Increment(ref _queries));
            _lastUserState?.Set(user.Login);
            _userState?.Set(user.Login, _users.AddOrUpdate(user.Login, 1, (_, count) => count + 1));

            await reply(BuildImageReply(cached.Path, message, config, "@" + user.Login,
                $"https://github.com/{user.Login}", "打开主页"));

            return;
        }

        if (config.ShowProgress)
        {
            await reply(new TextMessage("正在查询中…"));
        }

        GitHubUserInfo info;

        try
        {
            var client = ClientOverride ?? _client;

            info = await client.GetUserAsync(config.Token, user, config.ShowAvatar, config.TimeoutMs);
        }
        catch (GitHubApiException e)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Warn(e, "获取 GitHub 用户失败：" + user.Login);

            await reply(new TextMessage("获取用户失败：" + e.Message));

            return;
        }
        catch (Exception e)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Error(e, "获取 GitHub 用户异常：" + user.Login);

            await reply(new TextMessage("获取用户失败：网络或接口异常"));

            return;
        }

        var html = GitHubCardHtml.BuildUser(info, config, theme);
        var (png, renderError) = await RenderWithRetryAsync(html, "@" + user.Login, config);

        if (png is null)
        {
            _failureState?.Set(Interlocked.Increment(ref _failures));
            Log.Error(renderError, "渲染 GitHub 用户失败：" + user.Login);

            var reason = renderError switch
            {
                HtmlRenderException render => render.Message,
                TimeoutException => "渲染超时",
                _ => "图片渲染异常"
            };

            await reply(new TextMessage("图片渲染失败：" + reason + "\n" + info.HtmlUrl));

            return;
        }

        var path = SaveImage("user", user.Login, user.Login, png);

        if (config.CacheSeconds > 0)
        {
            _imageCache[cacheKey] = new ImageCacheEntry(path, DateTime.UtcNow);
        }

        CleanupImages();

        _renderState?.Set(Interlocked.Increment(ref _renders));
        _queryState?.Set(Interlocked.Increment(ref _queries));
        _lastUserState?.Set(info.Login);
        _userState?.Set(info.Login, _users.AddOrUpdate(info.Login, 1, (_, count) => count + 1));

        Log.Debug($"GitHub 用户：{info.Login} {png.Length} 字节");

        await reply(BuildImageReply(path, message, config, "@" + info.Login, info.HtmlUrl, "打开主页"));
    }

    /// <summary>
    /// 图片回复；qqproxy 群聊 / 单聊时再附一条带网址按钮的 markdown
    /// </summary>
    private static BaseMessage BuildImageReply(string path, ProxyMessage message, GitHubCardConfig config,
        string caption, string url, string label)
    {
        var image = new ImageFileMessage(path, ImageType.Png);

        if (!config.QQUrlButton
            || !string.Equals(message.Id, "qqproxy", StringComparison.OrdinalIgnoreCase)
            || message.SenderType is not (MessageSenderType.User or MessageSenderType.Group))
        {
            return image;
        }

        var button = new ButtonObj
        {
            Id = "1",
            RenderData = new RenderDataObj
            {
                Label = label,
                VisitedLabel = label,
                Style = RenderDataStyle.BlueBorder
            },
            Action = new ActionObj
            {
                Type = ActionType.JumpHttp,
                Permission = new PermissionObj
                {
                    Type = PermissionType.All,
                    SpecifyUserIds = [],
                    SpecifyRoleIds = []
                },
                Data = url,
                UnsupportTips = "请升级客户端"
            }
        };

        var obj = new SendGroupMessageObj
        {
            MsgType = 2,
            Markdown = new MessageMarkdownObj { Content = caption },
            Keyboard = new KeyboardObj
            {
                Content = new KeyboardContentObj
                {
                    Rows = [new RowObj { Buttons = [button] }]
                }
            }
        };

        var payload = JsonSerializer.SerializeToNode(obj, QQJsonContext.Default.SendGroupMessageObj)!;

        return new ListMessage(image, new RawMessage(QQMessage.SendName, payload));
    }

    /// <summary>
    /// 渲染图片，WebView2 偶尔会在截图时卡住，重建渲染器再试一次
    /// </summary>
    private async Task<(byte[]? Png, Exception? Error)> RenderWithRetryAsync(string html, string label,
        GitHubCardConfig config)
    {
        byte[]? png = null;
        Exception? error = null;

        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                png = await GetRenderer().RenderPngAsync(html, config.Width, config.MaxHeight,
                    config.RenderTimeoutMs);
                error = null;

                break;
            }
            catch (Exception e)
            {
                error = e;
                DisposeRenderer();

                Log.Warn(e, $"渲染 GitHub 图片失败（第 {attempt + 1} 次）：{label}");

                if (attempt == 0)
                {
                    await Task.Delay(300);
                }
            }
        }

        return (png, error);
    }

    /// <summary>
    /// 帮助文本
    /// </summary>
    private static string BuildHelp(GitHubCardConfig config)
    {
        return config.ResolveHelp();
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
            config.MaxDescriptionLength,
            readme ? "" : config.RepoFieldsKey);
    }

    /// <summary>
    /// 用户图片缓存键：用户 + 主题 + 宽度 + 头像 + 简介长度
    /// </summary>
    private static string BuildUserCacheKey(GitHubUserRef user, GitHubCardConfig config, string theme)
    {
        return string.Join('|',
            "user",
            user.Login.ToLowerInvariant(),
            theme,
            config.Width,
            config.ShowAvatar,
            config.MaxDescriptionLength,
            config.UserFieldsKey);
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
    private string SaveImage(string prefix, string owner, string name, byte[] png)
    {
        var folder = ImageFolder;

        Directory.CreateDirectory(folder);

        var file = $"{prefix}-{Safe(owner)}-{Safe(name)}-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid():N}.png";
        var path = Path.Combine(folder, file);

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
