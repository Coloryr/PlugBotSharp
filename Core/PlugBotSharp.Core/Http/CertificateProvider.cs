using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using NLog;
using PlugBotSharp.Api;

namespace PlugBotSharp.Core.Http;

/// <summary>
/// https 证书来源：启动时加载，之后按配置的间隔检查文件有没有更新，
/// 更新了就换掉当前证书，Kestrel 通过 selector 直接拿新的，不用重启
/// </summary>
internal sealed class CertificateProvider : IDisposable
{
    /// <summary>
    /// 证书快到期时提前多久提醒
    /// </summary>
    private static readonly TimeSpan ExpireWarning = TimeSpan.FromDays(7);

    private readonly Logger _logger = LogManager.GetLogger(nameof(CertificateProvider));

    /// <summary>
    /// 配置里填的证书名或路径，每次刷新都重新解析，Certs.json 改了也能跟上
    /// </summary>
    private readonly string _source;

    private readonly string? _password;
    private readonly string? _keyPath;
    private readonly TimeSpan _interval;

    private readonly Lock _lock = new();

    private Timer? _timer;

    /// <summary>
    /// 当前证书
    /// </summary>
    private X509Certificate2? _current;

    /// <summary>
    /// 上一张证书，延迟到下次替换时再释放，避免正在握手的连接拿到已释放的对象
    /// </summary>
    private X509Certificate2? _retired;

    /// <summary>
    /// 防止定时器和手动刷新同时加载
    /// </summary>
    private int _refreshing;

    private string _file = "";
    private string? _keyFile;
    private string _fileHash = "";
    private string _keyHash = "";

    /// <summary>
    /// 创建证书来源
    /// </summary>
    /// <param name="source">证书名（Certs 目录里的）或证书路径，支持 pfx / pem</param>
    /// <param name="password">证书密码</param>
    /// <param name="keyPath">pem 私钥路径，不填时找同目录的 privkey.pem / key.pem</param>
    /// <param name="reloadSeconds">多久检查一次更新，小于等于 0 表示不检查</param>
    public CertificateProvider(string source, string? password, string? keyPath, int reloadSeconds)
    {
        _source = source;
        _password = password;
        _keyPath = keyPath;
        _interval = TimeSpan.FromSeconds(Math.Max(0, reloadSeconds));
    }

    /// <summary>
    /// 当前证书，没加载成功时是 null
    /// </summary>
    public X509Certificate2? Current => Volatile.Read(ref _current);

    /// <summary>
    /// 是否已经加载到证书
    /// </summary>
    public bool HasCertificate => Current is not null;

    /// <summary>
    /// 加载证书，失败时保留原来的证书
    /// </summary>
    /// <returns>是否加载成功</returns>
    public bool Load()
    {
        try
        {
            if (!CertStore.TryResolve(_source, _password, out var file, out var password))
            {
                _logger.Error(BotLang.GetLang(BotLangKey.CertNotFound, _source));

                return false;
            }

            var keyFile = ResolveKey(file);
            var certificate = LoadCertificate(file, keyFile, password);

            lock (_lock)
            {
                var previous = Interlocked.Exchange(ref _current, certificate);

                // 上一张再留一代，正在握手的连接还能拿到它
                Interlocked.Exchange(ref _retired, previous)?.Dispose();

                _file = file;
                _keyFile = keyFile;
                _fileHash = FileHash(file);
                _keyHash = string.IsNullOrEmpty(keyFile) ? "" : FileHash(keyFile);
            }

            _logger.Info(BotLang.GetLang(BotLangKey.CertLoaded, certificate.Subject, certificate.NotAfter.ToString("yyyy-MM-dd")));

            WarnIfExpiring(certificate);

            return true;
        }
        catch (Exception e)
        {
            _logger.Error(e, BotLang.GetLang(BotLangKey.CertLoadFail, _source));

            return false;
        }
    }

    /// <summary>
    /// 启动定时检查，首次加载成功后调用
    /// </summary>
    public void StartWatch()
    {
        if (_interval <= TimeSpan.Zero)
        {
            return;
        }

        _timer ??= new Timer(_ => Refresh(), null, _interval, _interval);
    }

    /// <summary>
    /// 检查一次：证书文件变了、换了路径、还没加载成功，就重新加载
    /// </summary>
    /// <returns>是否重新加载了</returns>
    internal bool Refresh()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
        {
            return false;
        }

        try
        {
            // 清单和目录可能被外部改了，先扫一遍；目录临时不可用不影响这次检查
            try
            {
                CertStore.Reload();
            }
            catch
            {
                // 证书目录被删 / 正在被占用时忽略，直接按现有路径检查
            }

            if (!CertStore.TryResolve(_source, _password, out var file, out var password))
            {
                _logger.Warn(BotLang.GetLang(BotLangKey.CertNotFound, _source));

                return false;
            }

            var keyFile = ResolveKey(file);

            // 用内容哈希判断，续期工具保留 mtime 或者文件系统时间精度不高时也不会漏掉
            var changed = Current is null
                || !string.Equals(file, _file, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(keyFile, _keyFile, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(FileHash(file), _fileHash, StringComparison.Ordinal)
                || (!string.IsNullOrEmpty(keyFile) && !string.Equals(FileHash(keyFile), _keyHash, StringComparison.Ordinal));

            if (!changed)
            {
                return false;
            }

            _logger.Info(BotLang.GetLang(BotLangKey.CertChanged, file));

            return Load();
        }
        catch (Exception e)
        {
            _logger.Warn(e, BotLang.GetLang(BotLangKey.CertLoadFail, _source));

            return false;
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    /// <summary>
    /// 算文件内容哈希，用来判断证书有没有变
    /// </summary>
    private static string FileHash(string path)
    {
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    /// <summary>
    /// pem 证书找私钥：配置优先，其次同目录的常见命名
    /// </summary>
    private string? ResolveKey(string file)
    {
        if (!string.IsNullOrWhiteSpace(_keyPath))
        {
            return File.Exists(_keyPath) ? _keyPath : null;
        }

        var ext = Path.GetExtension(file).ToLowerInvariant();

        if (ext is not (".pem" or ".crt" or ".cer"))
        {
            return null;
        }

        var folder = Path.GetDirectoryName(file);

        if (string.IsNullOrEmpty(folder))
        {
            return null;
        }

        foreach (var name in new[] { "privkey.pem", "key.pem", Path.GetFileNameWithoutExtension(file) + ".key" })
        {
            var candidate = Path.Combine(folder, name);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// 按扩展名加载证书：pfx 直接读，pem 需要证书和私钥两个文件
    /// </summary>
    private static X509Certificate2 LoadCertificate(string file, string? keyFile, string? password)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();

        if (ext is ".pem" or ".crt" or ".cer")
        {
            if (string.IsNullOrEmpty(keyFile) || !File.Exists(keyFile))
            {
                throw new InvalidOperationException("pem 证书需要配套的私钥文件，可以在 CertificateKey 里指定");
            }

            using var pem = X509Certificate2.CreateFromPemFile(file, keyFile);

            // 转成 pfx 再读一次，Windows 下私钥可用性更稳
            return X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pkcs12), null,
                X509KeyStorageFlags.EphemeralKeySet);
        }

        return X509CertificateLoader.LoadPkcs12FromFile(file, password, X509KeyStorageFlags.EphemeralKeySet);
    }

    /// <summary>
    /// 快过期时提醒一下
    /// </summary>
    private void WarnIfExpiring(X509Certificate2 certificate)
    {
        var left = certificate.NotAfter - DateTime.Now;

        if (left <= ExpireWarning)
        {
            _logger.Warn(BotLang.GetLang(BotLangKey.CertExpiring, certificate.Subject, certificate.NotAfter.ToString("yyyy-MM-dd"), (int)left.TotalDays));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;

        Interlocked.Exchange(ref _current, null)?.Dispose();
        Interlocked.Exchange(ref _retired, null)?.Dispose();
    }
}
