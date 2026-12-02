using NLog;
using PlugBotSharp.Api;

namespace PlugBotSharp.GitHubLib;

/// <summary>
/// GitHubLib：webhook 模型、验签和接口封装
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
        Logger = LogManager.GetLogger("GitHubLib");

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
