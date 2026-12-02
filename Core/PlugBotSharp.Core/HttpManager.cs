using PlugBotSharp.Api;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Core;

/// <summary>
/// http 服务器管理：面板一个，组件接口一个，各自监听端口
/// </summary>
internal static class HttpManager
{
    /// <summary>
    /// 管理面板服务器
    /// </summary>
    internal static CoreHttpServer? Panel { get; private set; }

    /// <summary>
    /// 组件接口服务器
    /// </summary>
    internal static ApiHttpServer? Api { get; private set; }

    /// <summary>
    /// 面板端口，没启动时为 0
    /// </summary>
    internal static ushort PanelPort { get; private set; }

    /// <summary>
    /// 组件接口端口，没启动时为 0
    /// </summary>
    internal static ushort ApiPort { get; private set; }

    /// <summary>
    /// 访问协议，配了证书是 https
    /// </summary>
    internal static string Scheme { get; private set; } = "http";

    /// <summary>
    /// 证书来源，没配证书时是 null；面板和组件接口共用
    /// </summary>
    internal static CertificateProvider? Certificate { get; private set; }

    /// <summary>
    /// 面板访问地址，面板没启用时是空串
    /// </summary>
    internal static string Address => PanelPort == 0 ? "" : $"{Scheme}://127.0.0.1:{PanelPort}";

    /// <summary>
    /// 组件接口访问地址，接口服务器没启用时是空串
    /// </summary>
    internal static string ApiAddress => ApiPort == 0 ? "" : $"{Scheme}://127.0.0.1:{ApiPort}";

    /// <summary>
    /// 启动两个服务器，任何一个启动失败都直接退出程序
    /// </summary>
    /// <param name="panelPort">面板端口，0 表示不启动</param>
    /// <param name="apiPort">组件接口端口，0 表示不启动</param>
    /// <param name="certificate">证书名或路径，支持 pfx / pem</param>
    /// <param name="certificatePassword">证书密码</param>
    /// <param name="certificateKey">pem 私钥路径，不填时找同目录的 privkey.pem</param>
    /// <param name="certificateReloadSeconds">证书检查间隔（秒），0 表示不检查</param>
    public static void Start(ushort panelPort, ushort apiPort, string? certificate = null, string? certificatePassword = null,
        string? certificateKey = null, int certificateReloadSeconds = 0)
    {
        if (Panel is not null || Api is not null)
        {
            return;
        }

        if (panelPort != 0 && panelPort == apiPort)
        {
            BotManager.Logger.Error(BotLang.GetLang(BotLangKey.HttpPortConflict, panelPort));
            Environment.Exit(1);
        }

        // 证书先按名字找 Certs 目录，找不到再当路径用；加载成功后定时检查更新
        if (!string.IsNullOrWhiteSpace(certificate))
        {
            var provider = new CertificateProvider(certificate, certificatePassword, certificateKey, certificateReloadSeconds);

            if (!provider.Load())
            {
                BotManager.Logger.Error(BotLang.GetLang(BotLangKey.CertLoadFail, certificate));
                Environment.Exit(1);
            }

            provider.StartWatch();
            Certificate = provider;
        }

        if (panelPort != 0)
        {
            var panel = new CoreHttpServer();

            if (!panel.Start(panelPort, Certificate).GetAwaiter().GetResult())
            {
                BotManager.Logger.Error(BotLang.GetLang(BotLangKey.PanelStartFail));
                Environment.Exit(1);
            }

            Panel = panel;
            PanelPort = panelPort;
            Scheme = panel.IsHttps ? "https" : "http";
        }
        else
        {
            BotManager.Logger.Warn(BotLang.GetLang(BotLangKey.PanelDisabled));
        }

        if (apiPort != 0)
        {
            var api = new ApiHttpServer();

            if (!api.Start(apiPort, Certificate).GetAwaiter().GetResult())
            {
                BotManager.Logger.Error(BotLang.GetLang(BotLangKey.ApiStartFail));
                Environment.Exit(1);
            }

            Api = api;
            ApiPort = apiPort;

            if (panelPort == 0)
            {
                Scheme = api.IsHttps ? "https" : "http";
            }
        }
        else
        {
            BotManager.Logger.Warn(BotLang.GetLang(BotLangKey.ApiDisabled));
        }
    }

    /// <summary>
    /// 阻塞到服务器停止，进程保持运行：优先等面板，面板没开就等接口服务器
    /// </summary>
    public static void WaitForShutdown()
    {
        if (Panel is { } panel)
        {
            panel.WaitForShutdown();

            return;
        }

        Api?.WaitForShutdown();
    }

    /// <summary>
    /// 停止两个服务器
    /// </summary>
    public static void Stop()
    {
        if (Panel is { } panel)
        {
            Panel = null;
            PanelPort = 0;
            panel.Stop().GetAwaiter().GetResult();
        }

        if (Api is { } api)
        {
            Api = null;
            ApiPort = 0;
            api.Stop().GetAwaiter().GetResult();
        }

        Certificate?.Dispose();
        Certificate = null;
    }
}
