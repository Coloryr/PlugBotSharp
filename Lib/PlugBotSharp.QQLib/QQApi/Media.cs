using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace PlugBotSharp.QQLib;

/// <summary>
/// Markdown 素材图片：先传到平台，拿到 qqbot-media:// 引用后再写进 markdown
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 把图片传到 Markdown 素材库
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="data">图片二进制</param>
    /// <param name="fileName">文件名，扩展名要和图片格式一致</param>
    /// <returns>引用地址和图片 id，失败返回 null</returns>
    public static async Task<(string Url, string ImageId, string PreviewUrl)?> UploadMarkdownImageAsync(string token,
        byte[] data, string fileName)
    {
        if (data.Length == 0)
        {
            return null;
        }

        var contentType = ContentTypeOf(fileName);
        var md5 = Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();
        var sha1 = Convert.ToHexString(SHA1.HashData(data)).ToLowerInvariant();

        var prepare = new QQMediaPrepareObj
        {
            FileName = fileName,
            FileSize = data.LongLength,
            ContentType = contentType,
            Md5 = md5,
            Sha1 = sha1
        };

        var (res, _) = await Post(token, "v2/media-images/prepare", prepare,
            QQJsonContext.Default.QQMediaPrepareObj, QQJsonContext.Default.QQMediaPrepareResObj);

        if (res is null || string.IsNullOrEmpty(res.UploadId) || string.IsNullOrEmpty(res.PresignedUrl))
        {
            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.MediaPrepareFail, fileName));

            return null;
        }

        // 预签名地址不带机器人凭证，Content-Type 必须和申请时一致，不然 COS 会 403
        using var put = new HttpRequestMessage(HttpMethod.Put, res.PresignedUrl)
        {
            Content = new ByteArrayContent(data)
        };

        put.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using var putRes = await _httpClient.SendAsync(put);

        if (!putRes.IsSuccessStatusCode)
        {
            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.MediaUploadFail, fileName, (int)putRes.StatusCode));

            return null;
        }

        // COS 返回的 ETag 就是文件 MD5，确认上传时服务端拿它核对
        var etag = putRes.Headers.ETag?.Tag?.Trim('"');

        var complete = new QQMediaCompleteObj
        {
            UploadId = res.UploadId,
            Md5 = string.IsNullOrEmpty(etag) ? md5 : etag
        };

        var (done, _) = await Post(token, "v2/media-images/complete", complete,
            QQJsonContext.Default.QQMediaCompleteObj, QQJsonContext.Default.QQMediaCompleteResObj);

        if (done is null || string.IsNullOrEmpty(done.Url) || string.IsNullOrEmpty(done.ImageId))
        {
            LibMain.Logger.Warn(LibLang.GetLang(LibLangKey.MediaCompleteFail, fileName));

            return null;
        }

        return (done.Url, done.ImageId, done.PreviewUrl ?? "");
    }

    /// <summary>
    /// 删掉 Markdown 素材图片
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="imageId">图片 id</param>
    public static Task<bool> DeleteMarkdownImageAsync(string token, string imageId)
    {
        return SendBoolean(token, HttpMethod.Delete, $"v2/media-images/{imageId}/delete", null);
    }

    /// <summary>
    /// 列出素材库里的全部图片，按上传时间从旧到新
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <returns>图片列表，查不到返回空表</returns>
    public static async Task<List<QQMediaImageObj>> ListMarkdownImagesAsync(string token)
    {
        var images = new List<QQMediaImageObj>();
        var cursor = "";

        for (var page = 0; page < 20; page++)
        {
            var path = "v2/media-images";

            if (!string.IsNullOrEmpty(cursor))
            {
                path += "?cursor=" + Uri.EscapeDataString(cursor);
            }

            var res = await Get(token, path, QQJsonContext.Default.QQMediaListObj);

            if (res?.Images is null)
            {
                break;
            }

            images.AddRange(res.Images);
            cursor = res.NextCursor ?? "";

            if (cursor.Length == 0 || images.Count >= res.Total)
            {
                break;
            }
        }

        return [.. images.OrderBy(item => item.CreatedAt)];
    }

    /// <summary>
    /// 按扩展名猜图片 MIME 类型，扩展名和类型对不上会传不上去
    /// </summary>
    private static string ContentTypeOf(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => "image/png"
        };
    }
}
