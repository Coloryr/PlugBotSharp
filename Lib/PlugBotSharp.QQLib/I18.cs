using PlugBotSharp.Api;

namespace PlugBotSharp.QQLib;

public enum LibLangKey
{
    ApiError,
    GetInfoError,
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
        }

        return "";
    }
}