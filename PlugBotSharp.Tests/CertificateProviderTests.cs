using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Tests;

/// <summary>
/// 证书热更新：pfx / pem 加载，文件变了自动换掉
/// </summary>
public class CertificateProviderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pbs-cert-" + Guid.NewGuid().ToString("N"));

    public CertificateProviderTests()
    {
        Directory.CreateDirectory(_dir);
    }

    [Fact]
    public void Pfx_is_loaded()
    {
        var file = WritePfx("CN=panel-one", "pass");

        using var provider = new CertificateProvider(file, "pass", null, 0);

        Assert.True(provider.Load());
        Assert.True(provider.HasCertificate);
        Assert.Contains("CN=panel-one", provider.Current!.Subject);
    }

    [Fact]
    public void Wrong_password_fails_without_throwing()
    {
        var file = WritePfx("CN=panel-two", "pass");

        using var provider = new CertificateProvider(file, "wrong", null, 0);

        Assert.False(provider.Load());
        Assert.False(provider.HasCertificate);
    }

    [Fact]
    public void Changed_file_is_reloaded()
    {
        var file = WritePfx("CN=panel-old", "pass");

        using var provider = new CertificateProvider(file, "pass", null, 0);

        Assert.True(provider.Load());

        var before = provider.Current!.Thumbprint;

        Thread.Sleep(20);
        WritePfx("CN=panel-new", "pass", file);

        Assert.True(provider.Refresh());
        Assert.NotEqual(before, provider.Current!.Thumbprint);
        Assert.Contains("CN=panel-new", provider.Current.Subject);
    }

    [Fact]
    public void Unchanged_file_skips_reload()
    {
        var file = WritePfx("CN=panel-same", "pass");

        using var provider = new CertificateProvider(file, "pass", null, 0);

        Assert.True(provider.Load());
        Assert.False(provider.Refresh());
    }

    [Fact]
    public void Pem_with_key_is_loaded()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=panel-pem", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30));

        var certFile = Path.Combine(_dir, "fullchain.pem");
        var keyFile = Path.Combine(_dir, "privkey.pem");

        File.WriteAllText(certFile, cert.ExportCertificatePem());
        File.WriteAllText(keyFile, rsa.ExportPkcs8PrivateKeyPem());

        using var provider = new CertificateProvider(certFile, null, keyFile, 0);

        Assert.True(provider.Load());
        Assert.Contains("CN=panel-pem", provider.Current!.Subject);
        Assert.True(provider.Current.HasPrivateKey);
    }

    /// <summary>
    /// 写一张自签证书到 pfx
    /// </summary>
    private string WritePfx(string subject, string password, string? path = null)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30));

        var file = path ?? Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".pfx");

        File.WriteAllBytes(file, cert.Export(X509ContentType.Pkcs12, password));

        return file;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch
        {
            // 临时目录删不掉不影响测试结果
        }
    }
}
