using NLog;
using PlugBotSharp.Api;

namespace PlugBotSharp.QQLib;

/// <summary>
/// QQLib 只有数据模型和转换方法，没有运行逻辑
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
        Logger = LogManager.GetLogger($"QQLib");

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
