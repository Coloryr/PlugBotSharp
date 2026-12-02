using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;

namespace PlugBotSharp.GitHubProxy;

/// <summary>
/// GitHub Webhook 代理组件：接收 webhook，转成事件交给插件
/// </summary>
public class ProxyMain : IBaseProxy
{
    private const string ConfigFile = "Config.json";

    private Logger _logger;
    private string _path = "";
    private ProxyConfigObj _config = new();

    /// <summary>
    /// 是否记录原始报文
    /// </summary>
    internal static bool LogEvent { get; private set; }

    /// <inheritdoc/>
    public bool Init(string path)
    {
        _logger = LogManager.GetLogger("GitHub");
        _logger.Info("GitHub 代理初始化");

        _path = path;
        ReadConfig();

        return true;
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
    }

    /// <inheritdoc/>
    public IProxyInstasnce CreateInstance()
    {
        return new GitHubInstance(Meta.Info.Id);
    }

    /// <inheritdoc/>
    public void Reload()
    {
        _logger.Info("重载配置");

        ReadConfig();
    }

    /// <inheritdoc/>
    public void Reload(IProxyInstasnce instasnce)
    {
    }

    /// <inheritdoc/>
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return new()
        {
            ["LogEvent"] = new ConfigBoolMap
            {
                Key = "LogEvent",
                Value = _config.LogEvent,
                Default = false,
                Description = "打开后会把收到的 webhook 原始报文写进调试日志"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("LogEvent", out var item) && item is ConfigBoolMap map)
        {
            _config.LogEvent = map.Value;
        }

        LogEvent = _config.LogEvent;
        SaveConfig();
    }

    /// <inheritdoc/>
    public bool Load()
    {
        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        return true;
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        return true;
    }

    /// <summary>
    /// 读取组件配置
    /// </summary>
    private void ReadConfig()
    {
        try
        {
            var file = Path.Combine(_path, ConfigFile);

            if (File.Exists(file))
            {
                var obj = JsonUtils.ToObj(File.ReadAllText(file), SourceGenerationContext.Default.ProxyConfigObj);

                if (obj is not null)
                {
                    _config = obj;
                }
            }
        }
        catch (Exception e)
        {
            _logger?.Error(e, "组件配置读取失败");
        }

        LogEvent = _config.LogEvent;
    }

    /// <summary>
    /// 写组件配置
    /// </summary>
    private void SaveConfig()
    {
        try
        {
            File.WriteAllText(Path.Combine(_path, ConfigFile),
                JsonUtils.ToString(_config, SourceGenerationContext.Default.ProxyConfigObj));
        }
        catch (Exception e)
        {
            _logger?.Error(e, "组件配置保存失败");
        }
    }
}
