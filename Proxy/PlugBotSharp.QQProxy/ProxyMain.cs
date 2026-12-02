using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.QQProxy;

public class ProxyMain : IBaseProxy, IPanelView, IRawMessageView
{
    /// <summary>
    /// 组件配置文件，放在 Configs/qq 下
    /// </summary>
    private const string ConfigFile = "Config.json";

    private Logger _logger;

    /// <summary>
    /// 组件配置目录
    /// </summary>
    private string _path;

    /// <summary>
    /// 组件配置
    /// </summary>
    private ProxyConfigObj _config = new();

    /// <summary>
    /// 是否记录回调原始报文
    /// </summary>
    public static bool LogPayload { get; private set; }

    /// <summary>
    /// 提前多少秒刷新凭证
    /// </summary>
    public static int TokenRefreshAhead { get; private set; } = 30;

    /// <inheritdoc/>
    public bool Init(string path)
    {
        _logger = LogManager.GetLogger($"QQBot");
        _logger.Info(ProxyLang.GetLang(ProxyLangKey.Init));

        _path = path;
        LoadConfig();

        return true;
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
    }

    /// <inheritdoc/>
    public IProxyInstasnce CreateInstance()
    {
        return new ProxyInstance(Meta.Info.Id);
    }

    /// <inheritdoc/>
    public void Reload()
    {
        _logger.Info(ProxyLang.GetLang(ProxyLangKey.Reload));

        LoadConfig();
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
            ["LogPayload"] = new ConfigBoolMap
            {
                Key = "LogPayload",
                Value = _config.LogPayload,
                Default = false,
                Description = "打开后会把平台回调的原始报文写进调试日志，排查问题时用"
            },
            ["TokenRefreshAhead"] = new ConfigIntMap
            {
                Key = "TokenRefreshAhead",
                Value = TokenRefreshAhead,
                Min = 5,
                Max = 600,
                Default = 30,
                Description = "access_token 剩余多少秒时提前刷新，所有实例共用",
                Placeholder = "30"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("LogPayload", out var log) && log is ConfigBoolMap logMap)
        {
            _config.LogPayload = logMap.Value;
        }

        if (data.TryGetValue("TokenRefreshAhead", out var refresh) && refresh is ConfigIntMap refreshMap)
        {
            _config.TokenRefreshAhead = Math.Clamp(refreshMap.Value, 5, 600);
        }

        ApplyConfig();
        SaveConfig();

        _logger?.Info(ProxyLang.GetLang(ProxyLangKey.ConfigSave));
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        return true;
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        return true;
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
    public string? Render(RawMessage message)
    {
        return QQMessageView.Render(message);
    }

    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return
        [
            new PanelView
            {
                Kind = "generic",
                Title = "组件操作",
                Description = "组件级操作，具体实例的设置在实例设置页里",
                Buttons =
            [
                new PanelButton
                {
                    Key = "info",
                    Name = "组件信息",
                    Description = "显示 QQ 代理的版本、配置和实例数量"
                },
                new PanelButton
                {
                    Key = "reload-instances",
                    Name = "重连全部",
                    Description = "重新加载这个代理下的所有实例，正在进行的消息会中断",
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
        switch (key)
        {
            case "info":
                return Task.FromResult(Info());
            case "reload-instances":
                return Task.FromResult(ReloadInstances());
            default:
                return Task.FromResult(PanelResult.Fail("未知按钮：" + key));
        }
    }

    /// <summary>
    /// 组件信息和实例数量
    /// </summary>
    private PanelResult Info()
    {
        var instances = ComponentApi.GetInstances().Where(x => x.Proxy == Meta.Info.Id).ToList();
        var enabled = instances.Count(x => x.Enabled);

        return PanelResult.Success(
            $"QQ 代理 {Meta.Info.Version}，实例 {instances.Count} 个（运行中 {enabled}），" +
            $"凭证提前 {TokenRefreshAhead} 秒刷新，回调报文记录{(LogPayload ? "已开启" : "已关闭")}");
    }

    /// <summary>
    /// 重连这个代理下的所有实例
    /// </summary>
    private PanelResult ReloadInstances()
    {
        var instances = ComponentApi.GetInstances()
            .Where(x => x.Proxy == Meta.Info.Id && x.Enabled)
            .ToList();

        if (instances.Count == 0)
        {
            return PanelResult.Fail("没有运行中的实例");
        }

        var ok = instances.Count(x => ComponentApi.ReloadInstance(x.Uuid));

        return ok == instances.Count
            ? PanelResult.Success($"已重连 {ok} 个实例")
            : PanelResult.Fail($"重连 {ok}/{instances.Count} 个实例，其余失败，看日志");
    }

    /// <summary>
    /// 读取组件配置
    /// </summary>
    private void LoadConfig()
    {
        try
        {
            var file = Path.Combine(_path, ConfigFile);

            if (File.Exists(file))
            {
                var obj = JsonUtils.ToObj(File.ReadAllText(file), JsonContext.Default.ProxyConfigObj);

                if (obj != null)
                {
                    _config = obj;
                    _logger?.Info(ProxyLang.GetLang(ProxyLangKey.ConfigRead));
                }
            }
        }
        catch (Exception e)
        {
            _logger?.Error(e, ProxyLang.GetLang(ProxyLangKey.ConfigReadError));
        }

        ApplyConfig();
    }

    /// <summary>
    /// 保存组件配置
    /// </summary>
    private void SaveConfig()
    {
        try
        {
            File.WriteAllText(Path.Combine(_path, ConfigFile),
                JsonUtils.ToString(_config, JsonContext.Default.ProxyConfigObj));
        }
        catch (Exception e)
        {
            _logger?.Error(e, ProxyLang.GetLang(ProxyLangKey.ConfigSaveError));
        }
    }

    /// <summary>
    /// 把配置同步给用到的静态字段
    /// </summary>
    private void ApplyConfig()
    {
        _config.TokenRefreshAhead = Math.Clamp(_config.TokenRefreshAhead, 5, 600);

        LogPayload = _config.LogPayload;
        TokenRefreshAhead = _config.TokenRefreshAhead;
    }
}