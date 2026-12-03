using PlugBotSharp.Api;

namespace PlugBotSharp.QQLib;

public enum LibLangKey
{
    ApiError,
    GetInfoError,
    MediaPrepareFail,
    MediaUploadFail,
    MediaCompleteFail,
}

public static class LibLang
{
    /// <summary>
    /// 按当前语言取文案并格式化参数
    /// </summary>
    public static string GetLang(LibLangKey key, params object?[] args)
    {
        var text = ComponentApi.Lang == Lang.en_us ? GetEn(key) : GetZh(key);

        return args.Length == 0 ? text : string.Format(text, args);
    }

    /// <summary>
    /// 中文文案
    /// </summary>
    private static string GetZh(LibLangKey key)
    {
        switch (key)
        {
            case LibLangKey.ApiError:
                return "请求 {0} 失败 {1} {2}";
            case LibLangKey.GetInfoError:
                return "获取信息 {0} 失败 {1} {2}";
            case LibLangKey.MediaPrepareFail:
                return "素材图片 {0} 申请上传失败";
            case LibLangKey.MediaUploadFail:
                return "素材图片 {0} 上传失败 {1}";
            case LibLangKey.MediaCompleteFail:
                return "素材图片 {0} 确认上传失败";
        }

        return "";
    }

    /// <summary>
    /// 英文文案
    /// </summary>
    private static string GetEn(LibLangKey key)
    {
        switch (key)
        {
            case LibLangKey.ApiError:
                return "Request {0} failed {1} {2}";
            case LibLangKey.GetInfoError:
                return "Get info {0} failed {1} {2}";
            case LibLangKey.MediaPrepareFail:
                return "Prepare media image {0} failed";
            case LibLangKey.MediaUploadFail:
                return "Upload media image {0} failed {1}";
            case LibLangKey.MediaCompleteFail:
                return "Complete media image {0} failed";
        }

        return "";
    }
}