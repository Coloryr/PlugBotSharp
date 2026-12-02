using System.Security.Cryptography;
using System.Text;

namespace PlugBotSharp.GitHubLib;

/// <summary>
/// webhook 验签：X-Hub-Signature-256 是 sha256= + HMAC-SHA256(secret, body)
/// </summary>
public static class GitHubSignature
{
    /// <summary>
    /// 校验签名
    /// </summary>
    /// <param name="secret">webhook 配置的 secret</param>
    /// <param name="body">原始请求体</param>
    /// <param name="signature">X-Hub-Signature-256 头</param>
    public static bool Verify(string secret, string body, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signature))
        {
            return false;
        }

        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));
        var expected = "sha256=" + Convert.ToHexStringLower(hash);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    /// <summary>
    /// 算一个签名，测试和自检用
    /// </summary>
    /// <param name="secret">webhook 配置的 secret</param>
    /// <param name="body">原始请求体</param>
    public static string Sign(string secret, string body)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));

        return "sha256=" + Convert.ToHexStringLower(hash);
    }
}
