using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using PlugBotSharp.DiscordLib;

namespace PlugBotSharp.DiscordProxy;

/// <summary>
/// Discord 网关客户端：握手、IDENTIFY / RESUME、心跳和事件分发
/// </summary>
internal sealed class DiscordClient : IDisposable
{
    /// <summary>
    /// 事件
    /// </summary>
    private const int OpDispatch = 0;

    /// <summary>
    /// 客户端心跳
    /// </summary>
    private const int OpHeartbeat = 1;

    /// <summary>
    /// 握手，第一次连接用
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
    /// 服务端握手包
    /// </summary>
    private const int OpHello = 10;

    /// <summary>
    /// 心跳回应
    /// </summary>
    private const int OpHeartbeatAck = 11;

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;

    private string _token = "";
    private int _intents;

    /// <summary>
    /// 上次会话 id，断线重连时用来 resume
    /// </summary>
    private string? _sessionId;

    /// <summary>
    /// 最新的事件序号
    /// </summary>
    private int _seq = -1;

    /// <summary>
    /// 心跳间隔，由 hello 下发
    /// </summary>
    private int _heartbeatMs = 41250;

    /// <summary>
    /// 这次心跳有没有收到 ack
    /// </summary>
    private bool _acked;

    /// <summary>
    /// 连接状态变化
    /// </summary>
    public event Action<bool>? StateChanged;

    /// <summary>
    /// 事件：事件名和事件体
    /// </summary>
    public event Action<string, JsonElement>? EventReceived;

    /// <summary>
    /// 是否已连上
    /// </summary>
    public bool Connected => _ws?.State == WebSocketState.Open;

    /// <summary>
    /// 连网关，地址从接口拿
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <param name="intents">订阅的事件位</param>
    public async Task<bool> StartAsync(string token, int intents)
    {
        await StopAsync();

        _token = token;
        _intents = intents;

        var url = await DiscordApi.GetGatewayAsync(token) ?? "wss://gateway.discord.gg";

        url += (url.Contains('?') ? "&" : "?") + "v=10&encoding=json";

        var ws = new ClientWebSocket();
        var cts = new CancellationTokenSource();

        _ws = ws;
        _cts = cts;

        try
        {
            await ws.ConnectAsync(new Uri(url), cts.Token);
        }
        catch (Exception e)
        {
            LibMain.Logger?.Warn($"连接网关失败 {e.Message}");

            return false;
        }

        _ = Task.Run(() => ReceiveLoopAsync(ws, cts.Token));

        return true;
    }

    /// <summary>
    /// 断开，保留会话用于 resume
    /// </summary>
    public async Task StopAsync()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        var ws = Interlocked.Exchange(ref _ws, null);

        cts?.Cancel();
        cts?.Dispose();

        if (ws is not null)
        {
            try
            {
                if (ws.State == WebSocketState.Open)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", timeout.Token);
                }
            }
            catch
            {
                // 断开失败不影响后续
            }

            ws.Dispose();
        }

        StateChanged?.Invoke(false);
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
                        try
                        {
                            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token);
                        }
                        catch
                        {
                            // 回关闭帧失败不影响退出
                        }

                        return;
                    }

                    frame.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                HandleFrame(frame.ToArray());
            }
        }
        catch
        {
            // 连接断开，交给实例重连
        }
        finally
        {
            StateChanged?.Invoke(false);
        }
    }

    /// <summary>
    /// 解析一帧网关报文
    /// </summary>
    /// <param name="payload">帧内容</param>
    internal void HandleFrame(byte[] payload)
    {
        try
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
                    HandleHello(root);
                    break;
                case OpDispatch:
                    HandleDispatch(root);
                    break;
                case OpHeartbeatAck:
                    _acked = true;
                    break;
                case OpHeartbeat:
                    _ = SendHeartbeatAsync();
                    break;
                case OpReconnect:
                    LibMain.Logger?.Warn("Discord 要求重连");

                    _ = StopAsync();
                    break;
                case OpInvalidSession:
                    if (!root.TryGetProperty("d", out var resumable) || !resumable.GetBoolean())
                    {
                        LibMain.Logger?.Warn("会话失效，重新握手");

                        _sessionId = null;
                        _seq = -1;
                    }

                    _ = StopAsync();
                    break;
            }
        }
        catch (Exception e)
        {
            LibMain.Logger?.Warn(e, "解析网关报文失败");
        }
    }

    /// <summary>
    /// 收到 hello 后开始心跳，并发 IDENTIFY 或 RESUME
    /// </summary>
    private void HandleHello(JsonElement root)
    {
        if (root.TryGetProperty("d", out var data)
            && data.TryGetProperty("heartbeat_interval", out var interval))
        {
            _heartbeatMs = interval.GetInt32();
        }

        var token = _cts?.Token ?? CancellationToken.None;

        _ = Task.Run(() => HeartbeatLoopAsync(token));

        if (!string.IsNullOrEmpty(_sessionId))
        {
            SendResume();

            return;
        }

        SendIdentify();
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

        if (!root.TryGetProperty("d", out var data))
        {
            return;
        }

        if (name == "READY")
        {
            _sessionId = data.TryGetProperty("session_id", out var session) ? session.GetString() : null;

            LibMain.Logger?.Info("Discord 网关握手成功");
            StateChanged?.Invoke(true);

            return;
        }

        if (name == "RESUMED")
        {
            LibMain.Logger?.Info("Discord 会话恢复完成");
            StateChanged?.Invoke(true);

            return;
        }

        EventReceived?.Invoke(name, data.Clone());
    }

    /// <summary>
    /// 心跳，超时没 ack 就断开重连
    /// </summary>
    private async Task HeartbeatLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && Connected)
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

            await SendHeartbeatAsync();

            var deadline = DateTime.Now.AddMilliseconds(_heartbeatMs);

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
                LibMain.Logger?.Warn("心跳超时，断开重连");

                _ = StopAsync();

                return;
            }
        }
    }

    /// <summary>
    /// 发心跳，带上最新序号
    /// </summary>
    private Task SendHeartbeatAsync()
    {
        return SendJson(new Dictionary<string, object?>
        {
            ["op"] = OpHeartbeat,
            ["d"] = _seq < 0 ? null : _seq
        });
    }

    /// <summary>
    /// 第一次连接发 IDENTIFY
    /// </summary>
    private void SendIdentify()
    {
        _ = SendJson(new Dictionary<string, object?>
        {
            ["op"] = OpIdentify,
            ["d"] = new Dictionary<string, object?>
            {
                ["token"] = _token,
                ["intents"] = _intents,
                ["properties"] = new Dictionary<string, string>
                {
                    ["os"] = "windows",
                    ["browser"] = "PlugBotSharp",
                    ["device"] = "PlugBotSharp"
                }
            }
        });
    }

    /// <summary>
    /// 断线重连发 RESUME
    /// </summary>
    private void SendResume()
    {
        _ = SendJson(new Dictionary<string, object?>
        {
            ["op"] = OpResume,
            ["d"] = new Dictionary<string, object?>
            {
                ["token"] = _token,
                ["session_id"] = _sessionId,
                ["seq"] = _seq
            }
        });
    }

    /// <summary>
    /// 发一帧 json，失败只记日志
    /// </summary>
    private async Task SendJson(Dictionary<string, object?> payload)
    {
        var ws = _ws;

        if (ws is null || ws.State != WebSocketState.Open)
        {
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        await _sendLock.WaitAsync();

        try
        {
            await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e)
        {
            LibMain.Logger?.Warn(e, "发送网关报文失败");
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
        _sendLock.Dispose();
    }
}
