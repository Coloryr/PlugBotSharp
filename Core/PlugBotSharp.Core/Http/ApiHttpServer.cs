using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog;
using PlugBotSharp.Core.Components;

namespace PlugBotSharp.Core.Http;

/// <summary>
/// 组件接口 Http 服务器：只处理注册到 ApiRegistry 的 /api/{**path}，
/// 和管理面板分开，各自监听一个端口
/// </summary>
internal sealed class ApiHttpServer
{
    /// <summary>
    /// 组件接口可能收上传，放宽请求体大小
    /// </summary>
    private const long MaxRequestBodySize = 256L * 1024 * 1024;

    private readonly Logger _logger = LogManager.GetLogger(nameof(ApiHttpServer));

    private WebApplication? _app;

    /// <summary>
    /// 是否正在运行
    /// </summary>
    public bool IsRunning => _app is not null;

    /// <summary>
    /// 是否用的是 https
    /// </summary>
    public bool IsHttps { get; private set; }

    /// <summary>
    /// 启动服务器
    /// </summary>
    /// <param name="port">监听端口</param>
    /// <param name="certificate">pfx 证书路径，为空走 http</param>
    /// <param name="certificatePassword">证书密码</param>
    public async Task<bool> Start(ushort port, CertificateProvider? certificate = null)
    {
        if (_app is not null)
        {
            return true;
        }

        _logger.Info(BotLang.GetLang(BotLangKey.ApiStart, port));

        IsHttps = certificate is not null;

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Listen(IPAddress.Loopback, port, options =>
            {
                if (certificate is not null)
                {
                    // 每次握手都取当前证书，续期后不用重启
                    options.UseHttps(https => https.ServerCertificateSelector = (_, _) => certificate.Current);
                }
            });

            k.Limits.MaxRequestBodySize = MaxRequestBodySize;
        });

        builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = MaxRequestBodySize);

        // Ctrl+C 时走正常关闭流程；面板没开时靠它让 WaitForShutdown 返回
        builder.Host.UseConsoleLifetime();

        var app = builder.Build();

        // 组件注册的接口都在 /api 下，没有前端资源，也不做面板登录校验
        app.MapGet("/api/status", Status);
        app.Map("/api/{**path}", Api);

        try
        {
            await app.StartAsync();
        }
        catch (Exception e)
        {
            _logger.Error(e, BotLang.GetLang(BotLangKey.ApiStartFail));
            await app.DisposeAsync();
            return false;
        }

        _app = app;
        _logger.Info(BotLang.GetLang(BotLangKey.ApiListening, IsHttps ? "https" : "http", port));

        return true;
    }

    /// <summary>
    /// 阻塞到服务器停止
    /// </summary>
    public void WaitForShutdown()
    {
        _app?.WaitForShutdownAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// 停止服务器
    /// </summary>
    public async Task Stop()
    {
        var app = Interlocked.Exchange(ref _app, null);

        if (app is null)
        {
            return;
        }

        _logger.Info(BotLang.GetLang(BotLangKey.ApiStop));

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await app.StopAsync(cts.Token);
        }
        catch (Exception e)
        {
            _logger.Error(e, BotLang.GetLang(BotLangKey.HttpStopError));
        }
        finally
        {
            await app.DisposeAsync();
        }
    }

    /// <summary>
    /// 状态接口，和面板的一致
    /// </summary>
    private static IResult Status()
    {
        return Results.Json(new
        {
            version = typeof(ApiHttpServer).Assembly.GetName().Version?.ToString(),
            uptime = (DateTime.Now - BotManager.StartTime).ToString(@"d\.hh\:mm\:ss"),
            plugins = ComponentManager.Plugins.Count,
            proxies = ComponentManager.Proxys.Count
        });
    }

    /// <summary>
    /// 组件/实例注册的接口，路径 /api/{**path}
    /// </summary>
    private static async Task Api(HttpContext ctx)
    {
        var path = (ctx.Request.Path.Value ?? "").TrimStart('/');

        if (path.Length == 0 || !ApiRegistry.TryGet(path, out var call))
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;

            return;
        }

        try
        {
            await call!(ctx);
        }
        catch (Exception e)
        {
            BotManager.Logger.Error(e, BotLang.GetLang(BotLangKey.HttpApiError, "/" + path));

            if (!ctx.Response.HasStarted)
            {
                ctx.Response.Clear();
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            }
        }
    }
}
