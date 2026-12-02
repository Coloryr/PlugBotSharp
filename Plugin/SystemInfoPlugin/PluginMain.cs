using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;

namespace SystemInfoPlugin;

/// <summary>
/// 系统信息插件：/sysinfo 回完整报告，/sysinfo cpu|mem|disk|net|os|bot 回单块，
/// 回复内容全部来自可配置的模板，模板里用 {变量} 取值
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
{
    private static readonly Logger Log = LogManager.GetLogger("SysInfo");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly SysInfoSampler _sampler = new();
    private readonly SysInfoCollector _collector;
    private readonly Dictionary<string, long> _cooldowns = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _topics = new(StringComparer.Ordinal);
    private readonly object _cooldownLock = new();

    private string _path = "";
    private SysInfoConfig _config = new();
    private DateTime _startedAt = DateTime.Now;
    private System.Threading.Timer? _timer;
    private volatile bool _enabled;
    private int _queries;

    private Dictionary<string, object>? _cachedValues;
    private DateTime _cachedAt;

    private StateValueHandle? _queryState;
    private StateValueHandle? _cpuState;
    private StateValueHandle? _memoryState;
    private StateValueHandle? _diskState;
    private StateKvHandle? _topicState;

    /// <summary>
    /// 建一个插件
    /// </summary>
    public PluginMain()
    {
        _collector = new SysInfoCollector(_sampler);
    }

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 当前配置，面板用
    /// </summary>
    internal SysInfoConfig Config => _config;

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
        _startedAt = DateTime.Now;

        return true;
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadConfig();
        ResetCache();
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        _enabled = true;
        StartSampling();

        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        _enabled = false;
        StopSampling();

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _enabled = false;
        StopSampling();

        lock (_cooldownLock)
        {
            _cooldowns.Clear();
        }

        ResetCache();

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

        if (data.TryGetValue("UseMarkdown", out var markdown) && markdown is ConfigBoolMap markdownMap)
        {
            config.UseMarkdown = markdownMap.Value;
        }

        if (data.TryGetValue("CooldownSeconds", out var cooldown) && cooldown is ConfigIntMap cooldownMap)
        {
            config.CooldownSeconds = cooldownMap.Value;
        }

        if (data.TryGetValue("CacheSeconds", out var cache) && cache is ConfigIntMap cacheMap)
        {
            config.CacheSeconds = cacheMap.Value;
        }

        if (data.TryGetValue("TopCount", out var top) && top is ConfigIntMap topMap)
        {
            config.TopCount = topMap.Value;
        }

        if (data.TryGetValue("Variables", out var variables) && variables is ConfigKvMap variablesMap)
        {
            config.Variables = variablesMap.Value is null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(variablesMap.Value, StringComparer.Ordinal);
        }

        if (data.TryGetValue("Template", out var template) && template is ConfigStringMap templateMap)
        {
            config.Template = templateMap.Value;
        }

        if (data.TryGetValue("CpuTemplate", out var cpu) && cpu is ConfigStringMap cpuMap)
        {
            config.CpuTemplate = cpuMap.Value;
        }

        if (data.TryGetValue("MemTemplate", out var memory) && memory is ConfigStringMap memoryMap)
        {
            config.MemTemplate = memoryMap.Value;
        }

        if (data.TryGetValue("DiskTemplate", out var disk) && disk is ConfigStringMap diskMap)
        {
            config.DiskTemplate = diskMap.Value;
        }

        if (data.TryGetValue("NetTemplate", out var network) && network is ConfigStringMap networkMap)
        {
            config.NetTemplate = networkMap.Value;
        }

        if (data.TryGetValue("OsTemplate", out var os) && os is ConfigStringMap osMap)
        {
            config.OsTemplate = osMap.Value;
        }

        if (data.TryGetValue("BotTemplate", out var bot) && bot is ConfigStringMap botMap)
        {
            config.BotTemplate = botMap.Value;
        }

        config.Normalize();
        SaveConfig();
        ResetCache();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(Handle);

        _queryState = register.RegisterState("queries", "查询次数", "累计回复的系统信息查询次数");
        _cpuState = register.RegisterState("cpu", "CPU 使用率", "最近一次采集的 CPU 使用率（%）");
        _memoryState = register.RegisterState("memory", "内存使用率", "最近一次采集的物理内存使用率（%）");
        _diskState = register.RegisterState("disk", "磁盘使用率", "最近一次采集的磁盘使用率（%）");
        _topicState = register.RegisterKvState("topics", "主题次数", "各主题被查询的次数");
    }

    /// <summary>
    /// 两个自定义面板：回复模板用多行文本框编辑，子命令权限按主题配置
    /// </summary>
    /// <returns>面板视图</returns>
    public List<PanelView> GetPanelView()
    {
        return [SysInfoPanels.TemplatesView(), SysInfoPanels.AccessView()];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        return SysInfoPanels.Invoke(this, key, argument);
    }

    /// <summary>
    /// 处理一条消息，返回要回复的消息；测试里直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>要回复的消息，空列表表示不回</returns>
    public List<BaseMessage> Handle(ProxyMessage message)
    {
        if (!_enabled || message is null)
        {
            return [];
        }

        var text = SysInfoText.Extract(message.Message).Trim();

        if (text.Length == 0)
        {
            return [];
        }

        var command = SysInfoCommandParser.Parse(text, _config.Heads);

        if (!command.IsCommand)
        {
            return [];
        }

        if (command.Topic == SysInfoTopic.Invalid)
        {
            return [BuildText(command.Message)];
        }

        if (command.Topic == SysInfoTopic.Help)
        {
            return [BuildText(SysInfoHelp.Build(_config.Heads, _config.Variables, message.Sender))];
        }

        if (IsCoolingDown(message, out var remaining))
        {
            return [BuildText($"查询太频繁了，{remaining} 秒后再试")];
        }

        var denied = CheckAccess(command.Topic, message);

        if (denied is not null)
        {
            Log.Debug($"用户 {message.Sender} 被拒绝访问主题 {TopicName(command.Topic)}：{denied}");

            return [BuildText(denied)];
        }

        var values = GetValues();
        var reply = SysInfoTemplate.Render(TemplateFor(command.Topic), values);
        var topic = TopicName(command.Topic);

        _topicState?.Set(topic, _topics.AddOrUpdate(topic, 1, (_, count) => count + 1));
        _queryState?.Set(Interlocked.Increment(ref _queries));

        Log.Debug($"系统信息查询：{topic}");

        return [BuildText(reply)];
    }

    /// <summary>
    /// 保存模板面板提交的内容，空模板回退默认值
    /// </summary>
    internal (bool Ok, string Message) SaveTemplates(IReadOnlyDictionary<string, string> templates)
    {
        foreach (var (key, _) in SysInfoTopics.List)
        {
            if (!templates.TryGetValue(key, out var text))
            {
                continue;
            }

            _config.SetTemplate(key, string.IsNullOrWhiteSpace(text) ? _config.DefaultTemplateOf(key) : text);
        }

        _config.Normalize();
        SaveConfig();
        ResetCache();

        return (true, "模板已保存");
    }

    /// <summary>
    /// 保存权限面板提交的内容
    /// </summary>
    internal (bool Ok, string Message) SaveAccess(IReadOnlyList<string> admins,
        IReadOnlyDictionary<string, SysInfoAccess> access)
    {
        var next = new Dictionary<string, SysInfoAccess>(_config.Access, StringComparer.Ordinal);

        foreach (var (key, item) in access)
        {
            if (!SysInfoTopics.IsTopic(key))
            {
                continue;
            }

            var permission = (item.Permission ?? "").Trim().ToLowerInvariant();

            if (!SysInfoPermissions.IsValid(permission))
            {
                return (false, $"「{SysInfoTopics.LabelOf(key)}」的权限值不对：{item.Permission}");
            }

            var users = (item.Users ?? [])
                .Select(user => (user ?? "").Trim())
                .Where(user => user.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (permission == SysInfoPermissions.Users && users.Count == 0)
            {
                return (false, $"「{SysInfoTopics.LabelOf(key)}」选了指定用户，但没有填用户 id");
            }

            next[key] = new SysInfoAccess { Permission = permission, Users = users };
        }

        _config.Access = next;
        _config.Admins = (admins ?? [])
            .Select(id => (id ?? "").Trim())
            .Where(id => id.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        _config.Normalize();
        SaveConfig();

        var hasAdminOnly = _config.Access.Values.Any(item => item.Permission == SysInfoPermissions.Admin);

        return (true, hasAdminOnly && _config.Admins.Count == 0
            ? "权限已保存；管理员列表为空，「管理员」权限的主题目前没有人能用"
            : "权限已保存");
    }

    /// <summary>
    /// 检查主题权限，返回 null 表示通过，否则是要回的提示
    /// </summary>
    private string? CheckAccess(SysInfoTopic topic, ProxyMessage message)
    {
        var key = SysInfoTopics.KeyOf(topic);

        _config.Access.TryGetValue(key, out var access);

        var permission = access?.Permission ?? SysInfoPermissions.All;

        return permission switch
        {
            SysInfoPermissions.Off => "这个主题已关闭",
            SysInfoPermissions.Admin => IsListed(_config.Admins, message.Sender) ? null : "没有权限使用这个主题",
            SysInfoPermissions.Users => IsListed(access?.Users, message.Sender) ? null : "没有权限使用这个主题",
            _ => null
        };
    }

    /// <summary>
    /// 发送者 id 在不在名单里
    /// </summary>
    private static bool IsListed(IReadOnlyList<string>? ids, string sender)
    {
        return ids is not null && ids.Contains(sender, StringComparer.Ordinal);
    }

    /// <summary>
    /// 主题对应的模板
    /// </summary>
    private string TemplateFor(SysInfoTopic topic)
    {
        return topic switch
        {
            SysInfoTopic.Cpu => _config.CpuTemplate,
            SysInfoTopic.Memory => _config.MemTemplate,
            SysInfoTopic.Disk => _config.DiskTemplate,
            SysInfoTopic.Network => _config.NetTemplate,
            SysInfoTopic.Os => _config.OsTemplate,
            SysInfoTopic.Bot => _config.BotTemplate,
            _ => _config.Template
        };
    }

    /// <summary>
    /// 主题在统计里的名字
    /// </summary>
    private static string TopicName(SysInfoTopic topic)
    {
        return topic switch
        {
            SysInfoTopic.Cpu => "cpu",
            SysInfoTopic.Memory => "memory",
            SysInfoTopic.Disk => "disk",
            SysInfoTopic.Network => "network",
            SysInfoTopic.Os => "os",
            SysInfoTopic.Bot => "bot",
            _ => "full"
        };
    }

    /// <summary>
    /// 取变量表，命中缓存就直接用；自定义变量在这里覆盖同名内置变量
    /// </summary>
    private Dictionary<string, object> GetValues()
    {
        var now = DateTime.UtcNow;

        if (_cachedValues is not null
            && _config.CacheSeconds > 0
            && (now - _cachedAt).TotalSeconds < _config.CacheSeconds)
        {
            return _cachedValues;
        }

        var values = _collector.Collect(_config.TopCount, _startedAt);

        foreach (var (key, value) in _config.Variables)
        {
            values[key] = value;
        }

        _cachedValues = values;
        _cachedAt = now;

        UpdateMetrics(values);

        return values;
    }

    /// <summary>
    /// 把最新数值同步到面板状态
    /// </summary>
    private void UpdateMetrics(Dictionary<string, object> values)
    {
        _cpuState?.Set(values["cpu_usage"] is double cpu ? cpu : 0);
        _memoryState?.Set(values["mem_percent"] is double memory ? memory : 0);
        _diskState?.Set(values["disk_percent"] is double disk ? disk : 0);
    }

    /// <summary>
    /// 回复文本或 markdown
    /// </summary>
    private BaseMessage BuildText(string text)
    {
        return _config.UseMarkdown ? new MarkdownMessage(text) : new TextMessage(text);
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
    /// 开始后台采样，先采一次基线
    /// </summary>
    private void StartSampling()
    {
        StopSampling();
        SampleOnce();

        // 2 秒一次，CPU 使用率和网速都靠两次采样的差值
        _timer = new System.Threading.Timer(_ => SampleOnce(), null, TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// 停掉后台采样
    /// </summary>
    private void StopSampling()
    {
        var timer = _timer;

        _timer = null;

        timer?.Dispose();
    }

    /// <summary>
    /// 采一次，异常只记日志，不影响消息处理
    /// </summary>
    private void SampleOnce()
    {
        try
        {
            _sampler.Sample();
        }
        catch (Exception e)
        {
            Log.Debug(e, "采样系统状态失败");
        }
    }

    /// <summary>
    /// 清掉采集缓存
    /// </summary>
    private void ResetCache()
    {
        _cachedValues = null;
        _cachedAt = default;
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new SysInfoConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<SysInfoConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new SysInfoConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new SysInfoConfig();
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
}
