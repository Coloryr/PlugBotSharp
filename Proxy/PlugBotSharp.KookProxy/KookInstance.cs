using System.Text.Json;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.KookLib;

namespace PlugBotSharp.KookProxy;

/// <summary>
/// KOOK 实例：连网关收事件，插件回复发回频道
/// </summary>
public class KookInstance : IProxyInstasnce
{
    private static readonly Logger Logger = LogManager.GetLogger("Kook");

    private readonly string _proxyId;

    private string _configFile = "";
    private InstanceDataObj _data = new();
    private Guid _uuid;

    private KookClient? _client;

    /// <summary>
    /// 分发句柄，注册阶段拿到
    /// </summary>
    private ProxyEventHandle? _dispatch;

    /// <summary>
    /// 发送句柄，回复先过拦截器再发出去
    /// </summary>
    private SendHandle? _send;

    private bool _enabled;
    private DateTime _lastTry;

    private long _received;
    private long _sent;

    private StateValueHandle? _connectedState;
    private StateValueHandle? _receiveState;
    private StateValueHandle? _sendState;

    /// <summary>
    /// 创建实例
    /// </summary>
    /// <param name="proxyId">所属代理组件 id</param>
    public KookInstance(string proxyId)
    {
        _proxyId = proxyId;
    }

    /// <summary>
    /// 所属代理组件 id
    /// </summary>
    internal string ProxyId => _proxyId;

    /// <summary>
    /// 实例 uuid
    /// </summary>
    internal Guid Uuid => _uuid;

    /// <inheritdoc/>
    public void Init(string path, Guid uuid)
    {
        _configFile = Path.Combine(path, "config.json");
        _uuid = uuid;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        return ReadConfig();
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadConfig();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        // 收到事件后交给插件
        _dispatch = register.RegisterProxyEvent();

        // 回复走发送句柄，拦截器放行才真正发
        _send = register.RegisterSend();

        // 状态：连接情况和收发条数，重新注册时把落盘的值带回来
        _connectedState = register.RegisterState("connected", "连接状态", "是否连上了 KOOK 网关，断开时自动重连");
        _receiveState = register.RegisterState("recv", "收到条数", "网关推下来的事件条数，重启后接着累计");
        _sendState = register.RegisterState("sent", "发出条数", "发到 KOOK 的消息条数，重启后接着累计");

        _received = ToLong(_receiveState.Get());
        _sent = ToLong(_sendState.Get());

        _receiveState.Set(_received);
        _sendState.Set(_sent);
        _connectedState.Set(_client?.Connected == true);
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        if (string.IsNullOrWhiteSpace(_data.Token))
        {
            Logger.Warn("没有填机器人 token，实例不启用");

            return false;
        }

        _client ??= CreateClient();
        _enabled = true;

        Connect();

        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        _enabled = false;

        try
        {
            _client?.StopAsync().GetAwaiter().GetResult();
        }
        catch
        {
            // 断开失败不影响停用
        }

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _enabled = false;

        _client?.Dispose();
        _client = null;

        return true;
    }

    /// <inheritdoc/>
    public void Tick()
    {
        if (!_enabled || _client is null || _client.Connected)
        {
            return;
        }

        if ((DateTime.Now - _lastTry).TotalSeconds < Math.Max(3, _data.ReconnectSeconds))
        {
            return;
        }

        Connect();
    }

    /// <inheritdoc/>
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return new()
        {
            ["Token"] = new ConfigStringMap
            {
                Key = "Token",
                Secret = true,
                Value = _data.Token,
                Description = "KOOK 开发者后台里机器人的 Token，网关和发消息都用它",
                Placeholder = "机器人 token"
            },
            ["Compress"] = new ConfigBoolMap
            {
                Key = "Compress",
                Value = _data.Compress,
                Default = false,
                Description = "网关下发的数据是否 zlib 压缩，默认不压缩，解压逻辑没实现"
            },
            ["ReconnectSeconds"] = new ConfigIntMap
            {
                Key = "ReconnectSeconds",
                Value = _data.ReconnectSeconds,
                Min = 3,
                Max = 600,
                Default = 5,
                Description = "断线后多少秒重连"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("Token", out var token) && token is ConfigStringMap tokenMap)
        {
            _data.Token = tokenMap.Value ?? "";
        }

        if (data.TryGetValue("Compress", out var compress) && compress is ConfigBoolMap compressMap)
        {
            _data.Compress = compressMap.Value;
        }

        if (data.TryGetValue("ReconnectSeconds", out var reconnect) && reconnect is ConfigIntMap reconnectMap)
        {
            _data.ReconnectSeconds = Math.Clamp(reconnectMap.Value, 3, 600);
        }

        SaveConfig();
    }

    /// <summary>
    /// 发一条消息，列表逐条发
    /// </summary>
    /// <param name="message">收到的消息，用来取回复目标</param>
    /// <param name="reply">要发的消息</param>
    public async Task SendAsync(ProxyMessage message, BaseMessage reply)
    {
        var items = reply is ListMessage list ? list.Messages : [reply];

        foreach (var item in items)
        {
            if (item is ReplyMessage)
            {
                continue;
            }

            var converted = KookMessage.ToKook(item);

            if (converted is null)
            {
                Logger.Debug($"KOOK 不支持的消息 {item.Type}");

                continue;
            }

            // 私聊发到用户 id，频道发到频道 id
            var direct = message.SenderType is MessageSenderType.User or MessageSenderType.GuildUser;
            var target = direct ? message.Sender : message.Target;

            if (string.IsNullOrEmpty(target))
            {
                Logger.Warn("消息没有目标，不发送");

                continue;
            }

            var obj = new KookSendObj
            {
                Type = converted.Value.Type,
                Content = converted.Value.Content,
                TargetId = target,
                Quote = message.ReplyId,
                ReplyMsgId = message.ReplyId
            };

            var result = await KookApi.SendMessageAsync(_data.Token, obj, direct);

            if (result?.Code == 0)
            {
                _sent++;
                _sendState?.Set(_sent);
            }
            else
            {
                Logger.Warn($"发送失败 {result?.Code} {result?.Message}");
            }
        }
    }

    /// <summary>
    /// 发一条回复：先过拦截器，再真正发出去
    /// </summary>
    private Task Send(ProxyMessage context, BaseMessage reply)
    {
        return _send is null ? SendAsync(context, reply) : _send.SendAsync(context, reply);
    }

    /// <summary>
    /// 网关事件
    /// </summary>
    private void OnEvent(JsonElement data)
    {
        try
        {
            if (ProxyMain.LogEvent)
            {
                Logger.Debug(data.GetRawText());
            }

            var message = KookEvent.Parse(_proxyId, _uuid, data);

            if (message is null)
            {
                return;
            }

            _received++;
            _receiveState?.Set(_received);

            var replies = _dispatch?.Dispatch(message);

            if (replies is null)
            {
                return;
            }

            foreach (var reply in replies)
            {
                _ = Send(message, reply);
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, "处理网关事件失败");
        }
    }

    /// <summary>
    /// 建客户端并挂上回调
    /// </summary>
    private KookClient CreateClient()
    {
        var client = new KookClient();

        client.EventReceived += OnEvent;

        client.StateChanged += connected =>
        {
            _connectedState?.Set(connected);

            if (connected)
            {
                Logger.Info("已连上 KOOK 网关");
            }
        };

        return client;
    }

    /// <summary>
    /// 连接，失败交给 Tick 重连
    /// </summary>
    private void Connect()
    {
        _lastTry = DateTime.Now;

        try
        {
            _client?.StartAsync(_data.Token, _data.Compress).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            Logger.Warn($"连接网关失败 {e.Message}");
        }
    }

    /// <summary>
    /// 状态值转 long，读不到就当 0
    /// </summary>
    private static long ToLong(object? value)
    {
        return value is null ? 0 : Convert.ToInt64(value);
    }

    /// <summary>
    /// 读取实例配置
    /// </summary>
    private bool ReadConfig()
    {
        try
        {
            if (File.Exists(_configFile))
            {
                var obj = JsonUtils.ToObj(File.ReadAllText(_configFile), SourceGenerationContext.Default.InstanceDataObj);

                if (obj is not null)
                {
                    _data = obj;
                    return true;
                }
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, "实例配置读取失败");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 保存实例配置
    /// </summary>
    private void SaveConfig()
    {
        if (string.IsNullOrEmpty(_configFile))
        {
            return;
        }

        try
        {
            File.WriteAllText(_configFile, JsonUtils.ToString(_data, SourceGenerationContext.Default.InstanceDataObj));
        }
        catch (Exception e)
        {
            Logger.Error(e, "实例配置保存失败");
        }
    }
}
