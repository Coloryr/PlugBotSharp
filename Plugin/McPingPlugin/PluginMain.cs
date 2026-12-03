using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using McPingPlugin.Ping;
using McPingPlugin.Render;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Events;
using PlugBotSharp.Api.Messages;

namespace McPingPlugin;

/// <summary>
/// Minecraft 服务器查询插件：收到命令去 ping，把结果画成图片回过去
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
{
    /// <summary>
    /// 图片保留多久，过期的会在下一次生成图片时删掉
    /// </summary>
    private static readonly TimeSpan ImageLifetime = TimeSpan.FromMinutes(30);

    /// <summary>
    /// 图片目录最多留几个文件
    /// </summary>
    private const int MaxImageFiles = 200;

    private static readonly Logger Log = LogManager.GetLogger("McPing");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly ServerPinger _pinger = new();
    private readonly ConcurrentDictionary<string, long> _cooldowns = new();
    private readonly ConcurrentDictionary<string, CachedResult> _cache = new();
    private readonly object _rendererLock = new();

    private string _path = "";
    private McPingConfig _config = new();
    private MotdImageRenderer? _renderer;
    private CancellationTokenSource _lifetime = new();
    private volatile bool _enabled;

    private int _queries;
    private int _failures;

    private StateValueHandle? _queriesState;
    private StateValueHandle? _failuresState;
    private StateValueHandle? _lastState;
    private StateKvHandle? _recentState;

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 图片目录
    /// </summary>
    public string ImageDirectory => string.IsNullOrEmpty(_path)
        ? Path.Combine(Path.GetTempPath(), "mcping")
        : Path.Combine(_path, "Images");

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
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        _lifetime.Dispose();
        _lifetime = new CancellationTokenSource();
        _enabled = true;

        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        _enabled = false;

        try
        {
            _lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 已经放过，忽略
        }

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        Disable();
        ResetRenderer();
        _cache.Clear();
        _cooldowns.Clear();

        return true;
    }

    /// <inheritdoc/>
    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return
        [
            new PanelView
            {
                Kind = "generic",
                Title = "缓存",
                Description = "清理查询结果缓存和已经生成的图片",
                Buttons =
                [
                    new PanelButton
                    {
                        Key = "clear-cache",
                        Name = "清理缓存",
                        Description = "删掉查询结果缓存和 Images 目录里的图片，下次查询重新拉取和渲染",
                        Style = "danger",
                        Confirm = true
                    }
                ]
            }
        ];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        if (key != "clear-cache")
        {
            return Task.FromResult(PanelResult.Fail("未知操作：" + key));
        }

        var results = _cache.Count;

        _cache.Clear();

        var (count, bytes) = ClearImages();

        return Task.FromResult(PanelResult.Success(
            $"已清理 {results} 条结果缓存、{count} 张图片，释放 {FormatSize(bytes)}"));
    }

    /// <summary>
    /// 删掉 Images 目录里的图片
    /// </summary>
    /// <returns>文件数和字节数</returns>
    private (int Count, long Bytes) ClearImages()
    {
        var count = 0;
        long bytes = 0;

        try
        {
            var directory = ImageDirectory;

            if (!Directory.Exists(directory))
            {
                return (0, 0);
            }

            foreach (var file in Directory.GetFiles(directory, "*.png"))
            {
                try
                {
                    bytes += new FileInfo(file).Length;
                    File.Delete(file);
                    count++;
                }
                catch
                {
                    // 删不掉就跳过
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
    /// 把字节数写成 MB / KB
    /// </summary>
    private static string FormatSize(long bytes)
    {
        return bytes switch
        {
            >= 1024 * 1024 => (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB",
            >= 1024 => (bytes / 1024.0).ToString("0.0") + " KB",
            _ => bytes + " B"
        };
    }

    public Dictionary<string, ConfigMap> ConfigMap()
    {
        var config = _config;

        return new Dictionary<string, ConfigMap>
        {
            ["Head"] = new ConfigStringMap
            {
                Key = "Head",
                Value = config.Head,
                Default = "/mc",
                MaxLength = 16,
                Description = "命令头，消息以它开头才会被处理"
            },
            ["DefaultServer"] = new ConfigStringMap
            {
                Key = "DefaultServer",
                Value = config.DefaultServer,
                Default = "",
                MaxLength = 128,
                Description = "只发命令头时查询的服务器，留空则不查"
            },
            ["Help"] = new ConfigStringMap
            {
                Key = "Help",
                Value = config.Help,
                Default = McPingConfig.DefaultHelp,
                MaxLength = 2000,
                Multiline = true,
                Description = "帮助信息：只发 /mc 或参数不对时回这段；{prefix} 命令头、{server} 默认服务器、{default} 配了默认服务器时自动加的那行，留空用内置"
            },
            ["TimeoutMs"] = new ConfigIntMap
            {
                Key = "TimeoutMs",
                Value = config.TimeoutMs,
                Min = 500,
                Max = 60000,
                Default = 5000,
                Description = "单次连接超时（毫秒）"
            },
            ["CooldownSeconds"] = new ConfigIntMap
            {
                Key = "CooldownSeconds",
                Value = config.CooldownSeconds,
                Min = 0,
                Max = 3600,
                Default = 10,
                Description = "同一个人查询的冷却时间（秒），0 表示不限制"
            },
            ["CacheSeconds"] = new ConfigIntMap
            {
                Key = "CacheSeconds",
                Value = config.CacheSeconds,
                Min = 0,
                Max = 86400,
                Default = 0,
                Description = "同一个服务器的结果缓存时间（秒），0 表示不缓存"
            },
            ["EnableSrv"] = new ConfigBoolMap
            {
                Key = "EnableSrv",
                Value = config.EnableSrv,
                Default = true,
                Description = "是否查询 _minecraft._tcp 的 SRV 记录（没写端口时才查）"
            },
            ["EnableBedrock"] = new ConfigBoolMap
            {
                Key = "EnableBedrock",
                Value = config.EnableBedrock,
                Default = true,
                Description = "Java 版查询失败后是否再试基岩版（UDP）"
            },
            ["EnableLegacy"] = new ConfigBoolMap
            {
                Key = "EnableLegacy",
                Value = config.EnableLegacy,
                Default = true,
                Description = "Java 版连上了但响应看不懂时，是否再试 1.6 及以前的旧版查询"
            },
            ["TextOnly"] = new ConfigBoolMap
            {
                Key = "TextOnly",
                Value = config.TextOnly,
                Default = false,
                Description = "只回文本，不生成 MOTD 图片"
            },
            ["ImageWidth"] = new ConfigIntMap
            {
                Key = "ImageWidth",
                Value = config.ImageWidth,
                Min = 400,
                Max = 1600,
                Default = 660,
                Description = "图片宽度（像素）"
            },
            ["FontSize"] = new ConfigIntMap
            {
                Key = "FontSize",
                Value = config.FontSize,
                Min = 10,
                Max = 40,
                Default = 17,
                Description = "图片字号"
            },
            ["MaxMotdLines"] = new ConfigIntMap
            {
                Key = "MaxMotdLines",
                Value = config.MaxMotdLines,
                Min = 1,
                Max = 6,
                Default = 3,
                Description = "MOTD 最多显示几行，超出的截断"
            },
            ["FontNormal"] = new ConfigStringMap
            {
                Key = "FontNormal",
                Value = config.FontNormal,
                Default = "Microsoft YaHei",
                Description = "普通字体，Linux 上可以填 Noto Sans CJK SC"
            },
            ["FontBold"] = new ConfigStringMap
            {
                Key = "FontBold",
                Value = config.FontBold,
                Default = "Microsoft YaHei",
                Description = "加粗字体"
            },
            ["FontItalic"] = new ConfigStringMap
            {
                Key = "FontItalic",
                Value = config.FontItalic,
                Default = "Microsoft YaHei",
                Description = "斜体字体"
            },
            ["FontEmoji"] = new ConfigStringMap
            {
                Key = "FontEmoji",
                Value = config.FontEmoji,
                Default = "Segoe UI Emoji",
                Description = "表情字体"
            },
            ["BackgroundColor"] = new ConfigStringMap
            {
                Key = "BackgroundColor",
                Value = config.BackgroundColor,
                Default = "#1C1C1C",
                Description = "背景色，#RRGGBB"
            },
            ["GoodPingColor"] = new ConfigStringMap
            {
                Key = "GoodPingColor",
                Value = config.GoodPingColor,
                Default = "#7CFC00",
                Description = "延迟低的颜色"
            },
            ["BadPingColor"] = new ConfigStringMap
            {
                Key = "BadPingColor",
                Value = config.BadPingColor,
                Default = "#FF4500",
                Description = "延迟高的颜色"
            },
            ["PlayerColor"] = new ConfigStringMap
            {
                Key = "PlayerColor",
                Value = config.PlayerColor,
                Default = "#A020F0",
                Description = "在线人数的颜色"
            },
            ["VersionColor"] = new ConfigStringMap
            {
                Key = "VersionColor",
                Value = config.VersionColor,
                Default = "#8B795E",
                Description = "服务器版本的颜色"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data is null)
        {
            return;
        }

        var config = _config;

        if (data.TryGetValue("Head", out var head) && head is ConfigStringMap headMap)
        {
            config.Head = headMap.Value;
        }

        if (data.TryGetValue("DefaultServer", out var server) && server is ConfigStringMap serverMap)
        {
            config.DefaultServer = serverMap.Value;
        }

        if (data.TryGetValue("Help", out var help) && help is ConfigStringMap helpMap)
        {
            config.Help = helpMap.Value;
        }

        if (data.TryGetValue("TimeoutMs", out var timeout) && timeout is ConfigIntMap timeoutMap)
        {
            config.TimeoutMs = timeoutMap.Value;
        }

        if (data.TryGetValue("CooldownSeconds", out var cooldown) && cooldown is ConfigIntMap cooldownMap)
        {
            config.CooldownSeconds = cooldownMap.Value;
        }

        if (data.TryGetValue("CacheSeconds", out var cache) && cache is ConfigIntMap cacheMap)
        {
            config.CacheSeconds = cacheMap.Value;
        }

        if (data.TryGetValue("EnableSrv", out var srv) && srv is ConfigBoolMap srvMap)
        {
            config.EnableSrv = srvMap.Value;
        }

        if (data.TryGetValue("EnableBedrock", out var bedrock) && bedrock is ConfigBoolMap bedrockMap)
        {
            config.EnableBedrock = bedrockMap.Value;
        }

        if (data.TryGetValue("EnableLegacy", out var legacy) && legacy is ConfigBoolMap legacyMap)
        {
            config.EnableLegacy = legacyMap.Value;
        }

        if (data.TryGetValue("TextOnly", out var textOnly) && textOnly is ConfigBoolMap textOnlyMap)
        {
            config.TextOnly = textOnlyMap.Value;
        }

        if (data.TryGetValue("ImageWidth", out var width) && width is ConfigIntMap widthMap)
        {
            config.ImageWidth = widthMap.Value;
        }

        if (data.TryGetValue("FontSize", out var fontSize) && fontSize is ConfigIntMap fontSizeMap)
        {
            config.FontSize = fontSizeMap.Value;
        }

        if (data.TryGetValue("MaxMotdLines", out var lines) && lines is ConfigIntMap linesMap)
        {
            config.MaxMotdLines = linesMap.Value;
        }

        ReadString(data, "FontNormal", value => config.FontNormal = value);
        ReadString(data, "FontBold", value => config.FontBold = value);
        ReadString(data, "FontItalic", value => config.FontItalic = value);
        ReadString(data, "FontEmoji", value => config.FontEmoji = value);
        ReadString(data, "BackgroundColor", value => config.BackgroundColor = value);
        ReadString(data, "GoodPingColor", value => config.GoodPingColor = value);
        ReadString(data, "BadPingColor", value => config.BadPingColor = value);
        ReadString(data, "PlayerColor", value => config.PlayerColor = value);
        ReadString(data, "VersionColor", value => config.VersionColor = value);

        config.Normalize();

        SaveConfig();
        ResetRenderer();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(HandleMessageAsync);

        _queriesState = register.RegisterState("queries", "查询次数", "累计处理的查询请求数");
        _failuresState = register.RegisterState("failures", "失败次数", "累计查询失败的次数");
        _lastState = register.RegisterState("last", "最近查询", "最近一次查询的服务器和延迟");
        _recentState = register.RegisterKvState("recent", "最近结果", "最近查过的服务器和结果");

        // 状态是宿主落盘的，重启后接着上次的数
        _queries = ReadCount(_queriesState);
        _failures = ReadCount(_failuresState);

        _queriesState.Set(_queries);
        _failuresState.Set(_failures);
    }

    /// <summary>
    /// 异步消息回调：解析命令、查询、把结果发回去
    /// </summary>
    private Task HandleMessageAsync(MessageEvent message)
    {
        return ExecuteAsync(message.Message, message.Reply);
    }

    /// <summary>
    /// 处理一条消息，测试里也直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <param name="reply">回复的方法</param>
    /// <param name="token">取消令牌</param>
    public async Task ExecuteAsync(ProxyMessage message, Func<BaseMessage, Task> reply,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(reply);

        if (!_enabled)
        {
            return;
        }

        var text = McPingCommandParser.ExtractText(message.Message);

        if (text.Length == 0)
        {
            return;
        }

        var command = McPingCommandParser.Parse(text, _config.Head, _config.DefaultServer, _config.ResolveHelp());

        if (!command.IsCommand)
        {
            return;
        }

        if (command.Kind is McPingCommandKind.Help or McPingCommandKind.Invalid)
        {
            await reply(new TextMessage(command.Message)).ConfigureAwait(false);

            return;
        }

        if (!ServerAddress.TryParse(command.Address, out var parsed))
        {
            await reply(new TextMessage($"地址 {command.Address} 不合法")).ConfigureAwait(false);

            return;
        }

        var key = CooldownKey(message);

        if (RemainingCooldown(key) is { } remaining)
        {
            await reply(new TextMessage($"查询过于频繁，请 {remaining} 秒后再试")).ConfigureAwait(false);

            return;
        }

        MarkCooldown(key);

        var cacheKey = CacheKey(parsed);
        var cached = TryGetCache(cacheKey);

        var queries = Interlocked.Increment(ref _queries);
        _queriesState?.Set(queries);

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);

        if (cached is null)
        {
            await reply(new TextMessage($"正在获取 [{parsed.Display}] ...")).ConfigureAwait(false);
        }

        try
        {
            var result = cached ?? await _pinger
                .PingAsync(command.Address, _config.ToPingSettings(), linked.Token)
                .ConfigureAwait(false);

            if (cached is null)
            {
                StoreCache(cacheKey, result);
            }

            _lastState?.Set($"{result.DisplayAddress} · {result.PingMs}ms");
            _recentState?.Set(result.DisplayAddress,
                $"{(result.Edition == PingEdition.Java ? "Java" : "基岩")} · {result.Online}/{result.Max} · {result.PingMs}ms");

            await reply(BuildReply(result)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            await ReportFailure(reply, parsed.Display, new PingException(PingFailureReason.Timeout, "查询超时"))
                .ConfigureAwait(false);
        }
        catch (Exception e)
        {
            await ReportFailure(reply, parsed.Display, e).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 把结果转成要回的消息：图片，或者纯文本
    /// </summary>
    /// <param name="result">查询结果</param>
    /// <returns>要回的消息</returns>
    private BaseMessage BuildReply(PingResult result)
    {
        if (_config.TextOnly)
        {
            return new TextMessage(result.ToTextSummary());
        }

        try
        {
            var png = GetRenderer().RenderPng(result);
            var file = SaveImage(result, png);

            return new ImageFileMessage(file, ImageType.Png);
        }
        catch (Exception e)
        {
            Log.Error(e, "渲染 MOTD 图片失败");

            return new TextMessage(result.ToTextSummary() + "\n（图片生成失败，以上是文本结果）");
        }
    }

    /// <summary>
    /// 回一条失败信息，同时计数
    /// </summary>
    private async Task ReportFailure(Func<BaseMessage, Task> reply, string display, Exception error)
    {
        var failures = Interlocked.Increment(ref _failures);
        _failuresState?.Set(failures);

        var reason = Describe(error);
        Log.Warn($"获取 {display} 失败：{reason}");

        await reply(new TextMessage($"获取 [{display}] 失败：{reason}")).ConfigureAwait(false);
    }

    /// <summary>
    /// 把异常翻成给人看的话
    /// </summary>
    private static string Describe(Exception error)
    {
        if (error is PingException ping)
        {
            return ping.Reason switch
            {
                PingFailureReason.InvalidAddress => "地址不合法",
                PingFailureReason.Resolve => "无法解析这个地址",
                PingFailureReason.Refused => "服务器拒绝连接，可能没开或者端口不对",
                PingFailureReason.Timeout => "连接超时，服务器没响应",
                PingFailureReason.Protocol => "服务器响应看不懂，可能不是 Minecraft 服务器",
                _ => string.IsNullOrWhiteSpace(ping.Message) ? "连不上服务器" : ping.Message
            };
        }

        return error switch
        {
            OperationCanceledException => "查询超时",
            SocketException => "连不上服务器",
            _ => string.IsNullOrWhiteSpace(error.Message) ? error.GetType().Name : error.Message
        };
    }

    /// <summary>
    /// 生成图片并落盘，返回文件路径
    /// </summary>
    private string SaveImage(PingResult result, byte[] png)
    {
        var directory = ImageDirectory;

        Directory.CreateDirectory(directory);

        var name = $"{Sanitize(result.Host)}_{result.Port}_{DateTime.Now:HHmmssfff}.png";
        var file = Path.Combine(directory, name);

        File.WriteAllBytes(file, png);
        PruneImages(directory);

        return file;
    }

    /// <summary>
    /// 删掉过期图片，顺便控制文件数量
    /// </summary>
    private static void PruneImages(string directory)
    {
        try
        {
            var files = new DirectoryInfo(directory).GetFiles("*.png");
            var expire = DateTime.UtcNow - ImageLifetime;

            foreach (var file in files)
            {
                if (file.LastWriteTimeUtc < expire)
                {
                    file.Delete();
                }
            }

            var alive = files.Where(file => file.Exists).OrderByDescending(file => file.LastWriteTimeUtc).ToArray();

            foreach (var file in alive.Skip(MaxImageFiles))
            {
                file.Delete();
            }
        }
        catch
        {
            // 删不掉就算了，不影响回复
        }
    }

    /// <summary>
    /// 文件名里只能留安全字符
    /// </summary>
    private static string Sanitize(string host)
    {
        var builder = new System.Text.StringBuilder(host.Length);

        foreach (var c in host)
        {
            builder.Append(char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_');
        }

        return builder.ToString();
    }

    /// <summary>
    /// 按用户和实例算冷却键
    /// </summary>
    private static string CooldownKey(ProxyMessage message)
    {
        return $"{message.Id}|{message.Uuid}|{message.Sender}";
    }

    /// <summary>
    /// 还要等几秒，null 表示可以查
    /// </summary>
    private int? RemainingCooldown(string key)
    {
        if (_config.CooldownSeconds <= 0 || !_cooldowns.TryGetValue(key, out var last))
        {
            return null;
        }

        var elapsed = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - last;

        return elapsed >= _config.CooldownSeconds ? null : (int)(_config.CooldownSeconds - elapsed);
    }

    /// <summary>
    /// 记下这次的查询时间
    /// </summary>
    private void MarkCooldown(string key)
    {
        if (_config.CooldownSeconds <= 0)
        {
            return;
        }

        if (_cooldowns.Count > 2048)
        {
            var expire = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - _config.CooldownSeconds * 2L;

            foreach (var item in _cooldowns)
            {
                if (item.Value < expire)
                {
                    _cooldowns.TryRemove(item.Key, out _);
                }
            }
        }

        _cooldowns[key] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    /// <summary>
    /// 结果缓存键
    /// </summary>
    private static string CacheKey(ServerAddress address)
    {
        return $"{address.Host.ToLowerInvariant()}:{address.Port?.ToString() ?? "0"}";
    }

    /// <summary>
    /// 取缓存，过期就不算
    /// </summary>
    private PingResult? TryGetCache(string key)
    {
        if (_config.CacheSeconds <= 0)
        {
            return null;
        }

        if (!_cache.TryGetValue(key, out var cached))
        {
            return null;
        }

        if (DateTimeOffset.UtcNow - cached.Time > TimeSpan.FromSeconds(_config.CacheSeconds))
        {
            _cache.TryRemove(key, out _);

            return null;
        }

        return cached.Result;
    }

    /// <summary>
    /// 存缓存
    /// </summary>
    private void StoreCache(string key, PingResult result)
    {
        if (_config.CacheSeconds <= 0)
        {
            return;
        }

        if (_cache.Count > 256)
        {
            _cache.Clear();
        }

        _cache[key] = new CachedResult(DateTimeOffset.UtcNow, result);
    }

    /// <summary>
    /// 拿渲染器，第一次用的时候创建
    /// </summary>
    private MotdImageRenderer GetRenderer()
    {
        lock (_rendererLock)
        {
            return _renderer ??= new MotdImageRenderer(_config.ToTheme());
        }
    }

    /// <summary>
    /// 丢掉渲染器，配置改了之后下一次重新创建
    /// </summary>
    private void ResetRenderer()
    {
        lock (_rendererLock)
        {
            _renderer?.Dispose();
            _renderer = null;
        }
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new McPingConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<McPingConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new McPingConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new McPingConfig();
            }
        }

        config.Normalize();
        _config = config;

        ResetRenderer();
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
    /// 从字符串配置项里取值
    /// </summary>
    private static void ReadString(Dictionary<string, ConfigMap> data, string key, Action<string> apply)
    {
        if (data.TryGetValue(key, out var item) && item is ConfigStringMap map)
        {
            apply(map.Value ?? "");
        }
    }

    /// <summary>
    /// 读上次落盘的计数
    /// </summary>
    private static int ReadCount(StateValueHandle handle)
    {
        try
        {
            return handle.Get() switch
            {
                long value => (int)value,
                int value => value,
                string value when int.TryParse(value, out var parsed) => parsed,
                _ => 0
            };
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// 缓存项
    /// </summary>
    private sealed record CachedResult(DateTimeOffset Time, PingResult Result);
}