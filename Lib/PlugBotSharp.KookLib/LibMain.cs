using NLog;
using PlugBotSharp.Api;

namespace PlugBotSharp.KookLib;

/// <summary>
/// KookLib：KOOK 的报文模型、接口封装和消息转换
/// </summary>
public class LibMain : IBaseLib
{
    /// <summary>
    /// 日志
    /// </summary>
    public static Logger Logger;

    /// <inheritdoc/>
    public bool Init(string path)
    {
        Logger = LogManager.GetLogger("KookLib");

        return true;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        return true;
    }
}
