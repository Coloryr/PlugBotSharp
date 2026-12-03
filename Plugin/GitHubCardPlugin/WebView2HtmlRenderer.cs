using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace GitHubCardPlugin;

/// <summary>
/// HTML 转 PNG 的接口，测试里可以换成假实现
/// </summary>
public interface IHtmlRenderer : IDisposable
{
    /// <summary>
    /// 把 HTML 渲染成 PNG
    /// </summary>
    /// <param name="html">完整 HTML</param>
    /// <param name="width">宽度</param>
    /// <param name="maxHeight">最大高度</param>
    /// <param name="timeoutMs">超时（毫秒）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>PNG 字节</returns>
    Task<byte[]> RenderPngAsync(string html, int width, int maxHeight, int timeoutMs,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 渲染失败，消息可以直接给用户看
/// </summary>
public sealed class HtmlRenderException : Exception
{
    /// <summary>
    /// 建一个渲染异常
    /// </summary>
    /// <param name="message">给用户看的消息</param>
    /// <param name="inner">底层异常</param>
    public HtmlRenderException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>
/// 用 WebView2 跑 HTML 再截图。
/// WebView2 要求所有调用都在同一个 STA 线程上，这里开一个专用线程：
/// 线程里建一个屏幕外的窗口、装一个消息循环，异步回调都排到这个线程上执行。
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WebView2HtmlRenderer : IHtmlRenderer
{
    private const uint WsPopup = 0x80000000;
    private const uint WsVisible = 0x10000000;
    private const uint WsExToolWindow = 0x00000080;
    private const uint SwShowNoActivate = 4;
    private const uint PmRemove = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoMove = 0x0002;

    private readonly string _userDataFolder;
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private readonly SemaphoreSlim _renderLock = new(1, 1);
    private readonly TaskCompletionSource _shutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private Thread? _thread;
    private TaskCompletionSource _init = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CoreWebView2Controller? _controller;
    private CoreWebView2? _core;
    private IntPtr _hwnd;
    private volatile bool _stop;
    private bool _disposed;

    /// <summary>
    /// 建一个渲染器；真正启动 WebView2 是第一次渲染时
    /// </summary>
    /// <param name="userDataFolder">WebView2 用户数据目录</param>
    public WebView2HtmlRenderer(string userDataFolder)
    {
        _userDataFolder = userDataFolder;
    }

    /// <inheritdoc/>
    public async Task<byte[]> RenderPngAsync(string html, int width, int maxHeight, int timeoutMs,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new HtmlRenderException("图片渲染只支持 Windows（WebView2）");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);

        if (html.Length > 1_500_000)
        {
            throw new HtmlRenderException("页面太大，WebView2 的 NavigateToString 放不下");
        }

        await EnsureStartedAsync(cancellationToken);

        await _renderLock.WaitAsync(cancellationToken);

        try
        {
            var result = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

            Post(async _ =>
            {
                try
                {
                    result.TrySetResult(await RenderCoreAsync(html, width, maxHeight, timeoutMs));
                }
                catch (Exception e)
                {
                    result.TrySetException(e);
                }
            });

            return await result.Task.WaitAsync(TimeSpan.FromMilliseconds(Math.Max(2000, timeoutMs)), cancellationToken);
        }
        finally
        {
            _renderLock.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stop = true;

        try
        {
            _init.TrySetException(new ObjectDisposedException(nameof(WebView2HtmlRenderer)));
        }
        catch
        {
            // 已经完成就忽略
        }

        if (_thread is null)
        {
            _shutdown.TrySetResult();
        }

        _shutdown.Task.Wait(5000);

        // 等线程真正退出，否则 WebView2 的 COM 对象还会把组件程序集钉住
        _thread?.Join(5000);
        _thread = null;
        _controller = null;
        _core = null;
    }

    /// <summary>
    /// 第一次渲染时把线程和 WebView2 启动起来
    /// </summary>
    private async Task EnsureStartedAsync(CancellationToken cancellationToken)
    {
        if (_thread is not null)
        {
            await _init.Task.WaitAsync(cancellationToken);

            return;
        }

        await _startLock.WaitAsync(cancellationToken);

        try
        {
            if (_thread is null)
            {
                StartThread();
            }
        }
        finally
        {
            _startLock.Release();
        }

        await _init.Task.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// 起专用 STA 线程
    /// </summary>
    private void StartThread()
    {
        _init = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _thread = new Thread(ThreadMain)
        {
            IsBackground = true,
            Name = "GitHubCard.WebView2"
        };

        if (OperatingSystem.IsWindows())
        {
            _thread.SetApartmentState(ApartmentState.STA);
        }

        _thread.Start();
    }

    /// <summary>
    /// 专用线程：建窗口、跑消息循环
    /// </summary>
    private void ThreadMain()
    {
        try
        {
            _hwnd = CreateWindowEx(WsExToolWindow, "STATIC", "GitHubCard", WsPopup | WsVisible,
                -3000, -3000, 900, 600, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);

            if (_hwnd == IntPtr.Zero)
            {
                _init.TrySetException(new HtmlRenderException("创建 WebView2 宿主窗口失败"));
                _shutdown.TrySetResult();

                return;
            }

            ShowWindow(_hwnd, SwShowNoActivate);
            SynchronizationContext.SetSynchronizationContext(new PumpContext(this));
            Post(async _ => await InitializeAsync());

            while (!_stop)
            {
                PumpMessages();
                DrainQueue();
                Thread.Sleep(1);
            }
        }
        catch (Exception e)
        {
            _init.TrySetException(new HtmlRenderException("WebView2 线程启动失败：" + e.Message, e));
        }
        finally
        {
            try
            {
                _controller?.Close();
            }
            catch
            {
                // 退出阶段忽略
            }

            _controller = null;
            _core = null;

            if (_hwnd != IntPtr.Zero)
            {
                DestroyWindow(_hwnd);
            }

            _shutdown.TrySetResult();
        }
    }

    /// <summary>
    /// 初始化 WebView2
    /// </summary>
    private async Task InitializeAsync()
    {
        try
        {
            Directory.CreateDirectory(_userDataFolder);

            try
            {
                _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch (Exception e)
            {
                throw new HtmlRenderException("没有找到 WebView2 运行时，请先安装 Microsoft Edge WebView2 Runtime", e);
            }

            var environment = await CoreWebView2Environment.CreateAsync(null, _userDataFolder, null);

            _controller = await environment.CreateCoreWebView2ControllerAsync(_hwnd);
            _controller.Bounds = new Rectangle(0, 0, 900, 600);
            _controller.IsVisible = true;
            _core = _controller.CoreWebView2;
            _core.Settings.AreDevToolsEnabled = false;
            _core.Settings.AreDefaultContextMenusEnabled = false;
            _core.Settings.IsStatusBarEnabled = false;
            _core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            _core.Settings.IsZoomControlEnabled = false;

            _init.TrySetResult();
        }
        catch (Exception e)
        {
            _init.TrySetException(e is HtmlRenderException
                ? e
                : new HtmlRenderException("WebView2 初始化失败：" + e.Message, e));
        }
    }

    /// <summary>
    /// 真正渲染一页
    /// </summary>
    private async Task<byte[]> RenderCoreAsync(string html, int width, int maxHeight, int timeoutMs)
    {
        if (_controller is null || _core is null)
        {
            throw new HtmlRenderException("WebView2 没有初始化完成");
        }

        SetBounds(width, 140);

        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // 等 DOMContentLoaded 就够了：NavigationCompleted 要等所有图片加载完，
        // README 图片慢的时候会把整个渲染拖过超时
        void OnDom(object? sender, CoreWebView2DOMContentLoadedEventArgs args)
        {
            loaded.TrySetResult();
        }

        void OnNav(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (!args.IsSuccess)
            {
                loaded.TrySetException(new HtmlRenderException("页面加载失败：" + args.WebErrorStatus));
            }
        }

        _core.DOMContentLoaded += OnDom;
        _core.NavigationCompleted += OnNav;
        _core.NavigateToString(html);

        try
        {
            await loaded.Task;
        }
        finally
        {
            _core.DOMContentLoaded -= OnDom;
            _core.NavigationCompleted -= OnNav;
        }

        await Task.Delay(120);

        // README 里的远端图片可能要十几秒（raw.githubusercontent.com 很慢），等到都加载完，
        // 或者一段时间没进展；总预算按渲染超时留出截图和处理的时间
        var budget = Math.Clamp(timeoutMs - 6000, 2000, 20000);
        var deadline = DateTime.UtcNow.AddMilliseconds(budget);
        var idleLimit = Math.Clamp((int)(budget / 5.0), 1000, 5000) / 80;
        var lastPending = int.MaxValue;
        var idle = 0;

        while (DateTime.UtcNow < deadline)
        {
            var pending = -1;

            try
            {
                var json = await _core.ExecuteScriptAsync(
                    "(function(){var imgs=Array.from(document.images);return imgs.filter(function(i){return !i.complete;}).length;})()");

                int.TryParse(json, out pending);
            }
            catch
            {
                break;
            }

            if (pending == 0)
            {
                break;
            }

            if (pending == lastPending)
            {
                idle++;

                // 图片一直不动（多半是加载不出来），别死等
                if (idle > idleLimit)
                {
                    break;
                }
            }
            else
            {
                lastPending = pending;
                idle = 0;
            }

            await Task.Delay(80);
        }

        var heightJson = await _core.ExecuteScriptAsync(
            $"Math.ceil(document.getElementById('{GitHubCardHtml.RootId}').getBoundingClientRect().height)");

        var height = 0;

        try
        {
            height = (int)Math.Ceiling(JsonSerializer.Deserialize<double>(heightJson));
        }
        catch
        {
            // 取不到就用默认高度
        }

        if (height <= 0)
        {
            height = 600;
        }

        height = Math.Clamp(height, 140, Math.Max(400, maxHeight));

        SetBounds(width, height);
        await Task.Delay(250);

        using var stream = new MemoryStream();

        await _core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);

        return stream.ToArray();
    }

    /// <summary>
    /// 同时改 WebView2 控制器和宿主窗口的大小
    /// </summary>
    private void SetBounds(int width, int height)
    {
        if (_controller is null)
        {
            return;
        }

        _controller.Bounds = new Rectangle(0, 0, width, height);
        SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, width, height, SwpNoMove | SwpNoZOrder | SwpNoActivate);
    }

    /// <summary>
    /// 抽消息队列，WebView2 的事件靠它
    /// </summary>
    private static void PumpMessages()
    {
        while (PeekMessage(out var message, IntPtr.Zero, 0, 0, PmRemove))
        {
            TranslateMessage(ref message);
            DispatchMessage(ref message);
        }
    }

    /// <summary>
    /// 跑排队的异步回调
    /// </summary>
    private void DrainQueue()
    {
        while (_queue.TryDequeue(out var item))
        {
            try
            {
                item.Callback(item.State);
            }
            catch
            {
                // 回调自己的异常由任务处理
            }
        }
    }

    /// <summary>
    /// 排一个回调到专用线程
    /// </summary>
    private void Post(SendOrPostCallback callback, object? state = null)
    {
        _queue.Enqueue((callback, state));
    }

    /// <summary>
    /// 把 async 续体排到专用线程的同步上下文
    /// </summary>
    private sealed class PumpContext(WebView2HtmlRenderer renderer) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
            renderer.Post(d, state);
        }

        public override void Send(SendOrPostCallback d, object? state)
        {
            d(state);
        }
    }

    /// <summary>
    /// Win32 消息
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool PeekMessage(out Msg message, IntPtr hwnd, uint filterMin, uint filterMax, uint remove);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Msg message);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
}
