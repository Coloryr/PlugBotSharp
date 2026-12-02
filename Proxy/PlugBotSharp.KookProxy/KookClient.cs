using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using PlugBotSharp.KookLib;

namespace PlugBotSharp.KookProxy;

/// <summary>
/// 连 KOOK 网关的 WebSocket 客户端，负责握手、心跳、断线和重连参数
/// </summary>
internal sealed class KookClient : IDisposable
{
    /// <summary>
    /// 消息事件
    /// </summary>
    private const int SignalEvent = 0;

    /// <summary>
    /// 握手结果
    /// </summary>
    private const int SignalHello = 1;

    /// <summary>
    /// 心跳回应
    /// </summary>
    private const int SignalPong = 3;

    /// <summary>
    /// 服务端要求重连
    /// </summary>
    private const int SignalReconnect = 5;

    /// <summary>
    /// resume 完成
    /// </summary>
    private const int SignalResumeAck = 6;

    /// <summary>
    /// 心跳间隔
    /// </summary>
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 心跳超时
    /// </summary>
    private static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(7);

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;

    /// <summary>
    /// 上次会话的 id，重连时带上 resume
    /// </summary>
    private string? _sessionId;

    /// <summary>
    /// 处理成功的最新 sn
    /// </summary>
    private int _sn;

    /// <summary>
    /// 这次 ping 有没有收到 pong
    /// </summary>
    private bool _pong;

    /// <summary>
    /// 连接状态变化
    /// </summary>
    public event Action<bool>? StateChanged;

    /// <summary>
    /// 事件体
    /// </summary>
    public event Action<JsonElement>? EventReceived;

    /// <summary>
    /// 是否已连上
    /// </summary>
    public bool Connected => _ws?.State == WebSocketState.Open;

    /// <summary>
    /// 取网关、连上去，握手交给接收循环
    /// </summary>
    /// <param name="token">机器人 token</param>
    /// <param name="compress">网关数据是否压缩</param>
    public async Task<bool> StartAsync(string token, bool compress)
    {
        await StopAsync();

        var url = await KookApi.GetGatewayAsync(token, compress);

        if (string.IsNullOrEmpty(url))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(_sessionId))
        {
            url += (url.Contains('?') ? "&" : "?") + $"resume=1&sn={_sn}&session_id={Uri.EscapeDataString(_sessionId)}";
        }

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
    /// 断开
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
    /// 收帧，把整帧拼起来再解析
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
    /// 解析一帧信令
    /// </summary>
    /// <param name="payload">帧内容</param>
    internal void HandleFrame(byte[] payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(payload));
            var root = doc.RootElement;

            if (!root.TryGetProperty("s", out var signal))
            {
                return;
            }

            switch (signal.GetInt32())
            {
                case SignalHello:
                    HandleHello(root);
                    break;
                case SignalEvent:
                    if (root.TryGetProperty("sn", out var sn))
                    {
                        _sn = sn.GetInt32();
                    }

                    if (root.TryGetProperty("d", out var d))
                    {
                        EventReceived?.Invoke(d.Clone());
                    }

                    break;
                case SignalPong:
                    _pong = true;
                    break;
                case SignalReconnect:
                    LibMain.Logger?.Warn("网关要求重连，清空会话");

                    _sessionId = null;
                    _sn = 0;

                    _ = StopAsync();
                    break;
                case SignalResumeAck:
                    if (root.TryGetProperty("d", out var ack) && ack.TryGetProperty("session_id", out var sid))
                    {
                        _sessionId = sid.GetString();
                    }

                    LibMain.Logger?.Info("网关会话恢复完成");
                    break;
            }
        }
        catch (Exception e)
        {
            LibMain.Logger?.Warn(e, "解析网关报文失败");
        }
    }

    /// <summary>
    /// 握手结果：成功就开始心跳，失败清掉会话下次全量连
    /// </summary>
    private void HandleHello(JsonElement root)
    {
        if (!root.TryGetProperty("d", out var data) || !data.TryGetProperty("code", out var code))
        {
            return;
        }

        if (code.GetInt32() != 0)
        {
            LibMain.Logger?.Warn($"网关握手失败 {code.GetInt32()}，下次重新连接");

            _sessionId = null;
            _sn = 0;

            _ = StopAsync();

            return;
        }

        if (data.TryGetProperty("session_id", out var sid))
        {
            _sessionId = sid.GetString();
        }

        _pong = true;

        StateChanged?.Invoke(true);

        var token = _cts?.Token ?? CancellationToken.None;

        _ = Task.Run(() => HeartbeatLoopAsync(token));
    }

    /// <summary>
    /// 每 30 秒发一次心跳，7 秒内没回 pong 就当连接断了
    /// </summary>
    private async Task HeartbeatLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && Connected)
        {
            try
            {
                await Task.Delay(HeartbeatInterval, token);
            }
            catch
            {
                return;
            }

            _pong = false;

            await SendAsync($"{{\"s\":2,\"sn\":{_sn}}}");

            var deadline = DateTime.Now + HeartbeatTimeout;

            while (!_pong && DateTime.Now < deadline)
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

            if (!_pong)
            {
                LibMain.Logger?.Warn("心跳超时，断开重连");

                _ = StopAsync();

                return;
            }
        }
    }

    /// <summary>
    /// 发一帧文本，失败只记日志
    /// </summary>
    private async Task SendAsync(string json)
    {
        var ws = _ws;

        if (ws is null || ws.State != WebSocketState.Open)
        {
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(json);

        await _sendLock.WaitAsync();

        try
        {
            await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e)
        {
            LibMain.Logger?.Warn(e, "发送心跳失败");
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
