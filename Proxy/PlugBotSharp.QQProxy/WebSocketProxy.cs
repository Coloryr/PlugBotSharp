using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.QQProxy;

/// <summary>
/// 用官方 WebSocket 网关收事件的代理：网关只收事件，发消息还是走 http 接口
/// </summary>
public sealed class WebSocketProxy : IProxy, IDisposable
{
    /// <summary>
    /// 事件推送
    /// </summary>
    private const int OpDispatch = 0;

    /// <summary>
    /// 客户端心跳
    /// </summary>
    private const int OpHeartbeat = 1;

    /// <summary>
    /// 登录鉴权
    /// </summary>
    private const int OpIdentify = 2;

    /// <summary>
    /// 恢复会话
    /// </summary>
    private const int OpResume = 6;

    /// <summary>
    /// 服务端要求重连
    /// </summary>
    private const int OpReconnect = 7;

    /// <summary>
    /// 会话失效
    /// </summary>
    private const int OpInvalidSession = 9;

    /// <summary>
    /// 握手包
    /// </summary>
    private const int OpHello = 10;

    /// <summary>
    /// 心跳回应
    /// </summary>
    private const int OpHeartbeatAck = 11;

    /// <summary>
    /// 断线重连间隔
    /// </summary>
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 所属实例，事件从它分发出去
    /// </summary>
    private readonly ProxyInstance _instance;

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    /// <summary>
    /// 访问凭证
    /// </summary>
    private string? _token;

    /// <summary>
    /// 订阅的事件位
    /// </summary>
    private int _intents;

    /// <summary>
    /// 上次的会话 id，重连时用来 resume
    /// </summary>
    private string? _sessionId;

    /// <summary>
    /// 处理成功的最新事件序号
    /// </summary>
    private int _seq = -1;

    /// <summary>
    /// 心跳间隔，由 hello 下发
    /// </summary>
    private int _heartbeatMs = 45000;

    /// <summary>
    /// 这次心跳有没有收到 ack
    /// </summary>
    private bool _acked;

    /// <summary>
    /// 是否已经主动停止
    /// </summary>
    private volatile bool _closed;

    /// <summary>
    /// 创建 WebSocket 代理
    /// </summary>
    /// <param name="instance">所属实例</param>
    public WebSocketProxy(ProxyInstance instance)
    {
        _instance = instance;
    }

    /// <inheritdoc/>
    public void SetToken(string? token)
    {
        _token = token;
    }

    /// <summary>
    /// 开始连接，连不上会一直重试
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="intents">订阅的事件位</param>
    public void Start(string token, int intents)
    {
        _token = token;
        _intents = intents;
        _closed = false;

        if (_cts is null || _cts.IsCancellationRequested)
        {
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
        }

        _loop ??= Task.Run(() => RunAsync(_cts.Token));
    }

    /// <inheritdoc/>
    public void Stop()
    {
        _closed = true;

        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // 已取消不影响后续
        }

        _ws?.Abort();
        _ws = null;
    }

    /// <inheritdoc/>
    public Task<SendResult> Send(string target, MessageScene scene, BaseMessage message, string? replyId,
        int sequence, string? replyEventId = null)
    {
        return QQApi.Send(_token ?? "", target, scene, message, replyId, sequence, replyEventId);
    }

    /// <summary>
    /// 重连循环：连上就一直收，断了等几秒再连
    /// </summary>
    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && !_closed)
        {
            try
            {
                await RunOnceAsync(token);
            }
            catch (Exception e)
            {
                ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsError, e.Message));
            }

            if (token.IsCancellationRequested || _closed)
            {
                break;
            }

            try
            {
                await Task.Delay(ReconnectDelay, token);
            }
            catch
            {
                break;
            }
        }
    }

    /// <summary>
    /// 连一次网关，直到连接断掉才返回
    /// </summary>
    private async Task RunOnceAsync(CancellationToken token)
    {
        var gateway = await QQApi.GetGatewayAsync(_token ?? "");

        if (string.IsNullOrEmpty(gateway?.Url))
        {
            ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsGatewayFail));

            return;
        }

        using var ws = new ClientWebSocket();

        _ws = ws;

        ProxyInstance.Logger.Info(ProxyLang.GetLang(ProxyLangKey.WsConnect, gateway.Url));

        await ws.ConnectAsync(new Uri(gateway.Url), token);

        await ReceiveLoopAsync(ws, token);
    }

    /// <summary>
    /// 收帧
    /// </summary>
    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken token)
    {
        var buffer = new byte[8192];
        using var frame = new MemoryStream();

        try
        {
            while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                frame.SetLength(0);

                WebSocketReceiveResult result;

                do
                {
                    result = await ws.ReceiveAsync(buffer, token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsClose, ws.CloseStatus, ws.CloseStatusDescription));

                        return;
                    }

                    frame.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                HandleFrame(frame.ToArray(), token);
            }
        }
        catch (OperationCanceledException)
        {
            // 主动停止
        }
        catch (Exception e)
        {
            ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsError, e.Message));
        }
    }

    /// <summary>
    /// 解析一帧
    /// </summary>
    /// <param name="payload">帧内容</param>
    /// <param name="token">取消令牌</param>
    internal void HandleFrame(byte[] payload, CancellationToken token)
    {
        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(payload));
        var root = doc.RootElement;

        if (!root.TryGetProperty("op", out var op))
        {
            return;
        }

        switch (op.GetInt32())
        {
            case OpHello:
                HandleHello(root, token);
                break;
            case OpDispatch:
                HandleDispatch(root);
                break;
            case OpHeartbeatAck:
                _acked = true;
                break;
            case OpReconnect:
                ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsReconnect));

                _ws?.Abort();
                break;
            case OpInvalidSession:
                ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsInvalidSession));

                _sessionId = null;
                _seq = -1;

                _ws?.Abort();
                break;
        }
    }

    /// <summary>
    /// 握手：起心跳，然后登录或恢复会话
    /// </summary>
    private void HandleHello(JsonElement root, CancellationToken token)
    {
        if (root.TryGetProperty("d", out var data) && data.TryGetProperty("heartbeat_interval", out var interval))
        {
            _heartbeatMs = interval.GetInt32();
        }

        _ = Task.Run(() => HeartbeatLoopAsync(token));

        if (!string.IsNullOrEmpty(_sessionId) && _seq >= 0)
        {
            ProxyInstance.Logger.Info(ProxyLang.GetLang(ProxyLangKey.WsResume));

            SendJson(new JsonObject
            {
                ["op"] = OpResume,
                ["d"] = new JsonObject
                {
                    ["token"] = "QQBot " + (_token ?? ""),
                    ["session_id"] = _sessionId,
                    ["seq"] = _seq
                }
            });

            return;
        }

        ProxyInstance.Logger.Info(ProxyLang.GetLang(ProxyLangKey.WsIdentify));

        SendJson(new JsonObject
        {
            ["op"] = OpIdentify,
            ["d"] = new JsonObject
            {
                ["token"] = "QQBot " + (_token ?? ""),
                ["intents"] = _intents,
                ["shard"] = new JsonArray(0, 1),
                ["properties"] = new JsonObject
                {
                    ["$os"] = "windows",
                    ["$browser"] = "PlugBotSharp",
                    ["$device"] = "PlugBotSharp"
                }
            }
        });
    }

    /// <summary>
    /// 事件分发
    /// </summary>
    private void HandleDispatch(JsonElement root)
    {
        if (root.TryGetProperty("s", out var seq) && seq.ValueKind == JsonValueKind.Number)
        {
            _seq = seq.GetInt32();
        }

        if (!root.TryGetProperty("t", out var type))
        {
            return;
        }

        var name = type.GetString() ?? "";

        if (name == "READY")
        {
            _sessionId = root.GetProperty("d").TryGetProperty("session_id", out var session) ? session.GetString() : null;

            ProxyInstance.Logger.Info(ProxyLang.GetLang(ProxyLangKey.WsReady));

            return;
        }

        if (name == "RESUMED")
        {
            ProxyInstance.Logger.Info(ProxyLang.GetLang(ProxyLangKey.WsResumed));

            return;
        }

        if (!root.TryGetProperty("d", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var envelope = new BaseMessageObj
        {
            OpCode = OpDispatch,
            Serial = _seq,
            Type = name,
            Data = JsonNode.Parse(data.GetRawText()) as JsonObject ?? new JsonObject()
        };

        var message = QQEventParser.Parse(_instance.ProxyId, _instance.Uuid, envelope);

        if (message is null)
        {
            return;
        }

        var replies = _instance.Dispatch(message);

        foreach (var reply in replies)
        {
            _ = _instance.Send(message, reply);
        }
    }

    /// <summary>
    /// 心跳，超时没 ack 就断开重连
    /// </summary>
    private async Task HeartbeatLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _ws?.State == WebSocketState.Open)
        {
            try
            {
                await Task.Delay(_heartbeatMs, token);
            }
            catch
            {
                return;
            }

            _acked = false;

            SendJson(new JsonObject
            {
                ["op"] = OpHeartbeat,
                ["d"] = _seq < 0 ? null : _seq
            });

            var deadline = DateTime.Now.AddSeconds(6);

            while (!_acked && DateTime.Now < deadline)
            {
                try
                {
                    await Task.Delay(500, token);
                }
                catch
                {
                    return;
                }
            }

            if (!_acked)
            {
                ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsHeartbeatTimeout));

                _ws?.Abort();

                return;
            }
        }
    }

    /// <summary>
    /// 发一帧 json
    /// </summary>
    private void SendJson(JsonObject payload)
    {
        var ws = _ws;

        if (ws is null || ws.State != WebSocketState.Open)
        {
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(payload.ToJsonString());

        // 帧很小，直接同步等，避免心跳任务里再套一层
        _sendLock.Wait();

        try
        {
            ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            ProxyInstance.Logger.Warn(ProxyLang.GetLang(ProxyLangKey.WsError, e.Message));
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Stop();

        _cts?.Dispose();
        _sendLock.Dispose();
    }
}
