using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;

namespace QuotaPlugin;

/// <summary>
/// 查本群今天的主动消息额度：群里发一条命令，读 QQ 代理记在实例目录里的 quota.json 再回过去
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
{
    private static readonly Logger Log = LogManager.GetLogger("Quota");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private string _path = "";
    private QuotaConfig _config = new();
    private volatile bool _enabled;

    /// <summary>
    /// 按实例 uuid 找实例目录，测试里替换掉，生产走 ComponentApi
    /// </summary>
    internal Func<Guid, string?>? FolderLookup { get; set; }

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 当前回复模板
    /// </summary>
    public string Template => _config.Template;

    /// <summary>
    /// 当前配置，面板用
    /// </summary>
    internal QuotaConfig Config => _config;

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

        if (data.TryGetValue("Command", out var command) && command is ConfigStringMap commandMap)
        {
            config.Command = commandMap.Value;
        }

        if (data.TryGetValue("Limit", out var limit) && limit is ConfigIntMap limitMap)
        {
            config.Limit = limitMap.Value;
        }

        if (data.TryGetValue("Template", out var template) && template is ConfigStringMap templateMap)
        {
            config.Template = templateMap.Value;
        }

        config.Normalize();

        SaveConfig();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(Handle);
    }

    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return [QuotaPanel.BuildView()];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        return QuotaPanel.Invoke(this, key, argument);
    }

    /// <summary>
    /// 处理一条消息：群里发配置的命令就回额度
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>要回复的消息</returns>
    public List<BaseMessage> Handle(ProxyMessage message)
    {
        if (!_enabled || message is null)
        {
            return [];
        }

        var text = ExtractText(message.Message).Trim();

        if (!text.Equals(_config.Command, StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        if (message.SenderType != MessageSenderType.Group)
        {
            return [new TextMessage("这个命令只能在群里用")];
        }

        var group = string.IsNullOrEmpty(message.Target) ? message.Sender : message.Target;
        var folder = FolderLookup?.Invoke(message.Uuid) ?? FindInstanceFolder(message.Uuid);

        if (folder is null)
        {
            return [new TextMessage("查不到当前机器人实例，可能还没加载")];
        }

        var snapshot = QuotaFile.Read(folder, group, _config.Limit);

        return [new TextMessage(Format(snapshot, group))];
    }

    /// <summary>
    /// 按模板拼回复
    /// </summary>
    /// <param name="snapshot">额度快照</param>
    /// <param name="group">群 openid</param>
    /// <returns>回复文本</returns>
    public string Format(QuotaSnapshot snapshot, string group)
    {
        return FormatText(_config.Template, snapshot, group);
    }

    /// <summary>
    /// 用指定模板拼文本，面板预览也走这一套
    /// </summary>
    /// <param name="template">模板，\\n 换行</param>
    /// <param name="snapshot">额度快照</param>
    /// <param name="group">群 openid</param>
    /// <returns>结果文本</returns>
    internal static string FormatText(string? template, QuotaSnapshot snapshot, string group)
    {
        var percent = snapshot.Limit <= 0
            ? 0
            : (int)Math.Round(snapshot.Used * 100.0 / snapshot.Limit);

        return (template ?? "")
            .Replace("\\n", "\n")
            .Replace("{used}", snapshot.Used.ToString())
            .Replace("{left}", snapshot.Left.ToString())
            .Replace("{limit}", snapshot.Limit.ToString())
            .Replace("{percent}", percent.ToString())
            .Replace("{date}", snapshot.Date)
            .Replace("{group}", group ?? "")
            .Trim();
    }

    /// <summary>
    /// 面板保存模板
    /// </summary>
    /// <param name="template">新模板</param>
    internal void SetTemplate(string? template)
    {
        _config.Template = template ?? "";
        _config.Normalize();
        SaveConfig();
    }

    /// <summary>
    /// 面板恢复默认模板
    /// </summary>
    internal void ResetTemplate()
    {
        _config.Template = new QuotaConfig().Template;
        _config.Normalize();
        SaveConfig();
    }

    /// <summary>
    /// 面板预览：用一组示例数字套模板
    /// </summary>
    /// <param name="template">模板</param>
    /// <returns>预览文本</returns>
    internal string Preview(string? template)
    {
        var limit = _config.Limit;
        var used = Math.Min(12, limit);
        var snapshot = new QuotaSnapshot(DateTime.Now.ToString("yyyy-MM-dd"), used, limit, limit - used);

        return FormatText(template, snapshot, "示例群");
    }

    /// <summary>
    /// 从宿主拿实例目录
    /// </summary>
    private static string? FindInstanceFolder(Guid uuid)
    {
        try
        {
            return ComponentApi.GetInstances()
                .FirstOrDefault(item => item.Uuid == uuid)?.Folder;
        }
        catch (Exception e)
        {
            Log.Warn(e, "读取实例列表失败");

            return null;
        }
    }

    /// <summary>
    /// 把消息摊成文本，@ 和图片不算内容
    /// </summary>
    private static string ExtractText(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(ExtractText)),
            _ => ""
        };
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new QuotaConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<QuotaConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new QuotaConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new QuotaConfig();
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