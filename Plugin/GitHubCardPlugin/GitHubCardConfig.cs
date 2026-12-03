using PlugBotSharp.Api.Configs;

namespace GitHubCardPlugin;

/// <summary>
/// 插件配置，落盘到 Configs/githubcard/Config.json
/// </summary>
public sealed class GitHubCardConfig
{
    /// <summary>
    /// 默认命令头
    /// </summary>
    public static List<string> DefaultHeads() => ["/gh", "/github", "/仓库"];

    /// <summary>
    /// 命令头，可以配多个
    /// </summary>
    public List<string> Heads { get; set; } = DefaultHeads();

    /// <summary>
    /// GitHub Token，公开仓库可以不填；填了能提高接口额度
    /// </summary>
    public string Token { get; set; } = "";

    /// <summary>
    /// 图片宽度
    /// </summary>
    public int Width { get; set; } = 900;

    /// <summary>
    /// 主题：dark / light
    /// </summary>
    public string Theme { get; set; } = "dark";

    /// <summary>
    /// 是否显示仓库拥有者头像
    /// </summary>
    public bool ShowAvatar { get; set; } = true;

    /// <summary>
    /// 是否显示 topics
    /// </summary>
    public bool ShowTopics { get; set; } = true;

    /// <summary>
    /// 同一个人两次查询之间的冷却（秒），0 表示不限制
    /// </summary>
    public int CooldownSeconds { get; set; } = 10;

    /// <summary>
    /// 图片缓存时间（秒），0 表示每次都重新拉取和渲染
    /// </summary>
    public int CacheSeconds { get; set; } = 300;

    /// <summary>
    /// GitHub 接口超时（毫秒）
    /// </summary>
    public int TimeoutMs { get; set; } = 10_000;

    /// <summary>
    /// WebView2 渲染超时（毫秒）
    /// </summary>
    public int RenderTimeoutMs { get; set; } = 30_000;

    /// <summary>
    /// 图片最大高度，超过就截断
    /// </summary>
    public int MaxHeight { get; set; } = 3200;

    /// <summary>
    /// README 最多显示多高，0 表示不单独限制
    /// </summary>
    public int ReadmeMaxHeight { get; set; } = 2400;

    /// <summary>
    /// 描述最多保留几个字，0 表示不截断
    /// </summary>
    public int MaxDescriptionLength { get; set; } = 240;

    /// <summary>
    /// 是否深色主题
    /// </summary>
    public bool IsDark => Theme == "dark";

    /// <summary>
    /// 修掉不合理的值，配置文件被手改坏了也能跑
    /// </summary>
    public void Normalize()
    {
        var heads = new List<string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var head in Heads ?? [])
        {
            var value = (head ?? "").Trim();

            if (value.Length > 0 && used.Add(value))
            {
                heads.Add(value);
            }
        }

        Heads = heads.Count > 0 ? heads : DefaultHeads();
        Token = (Token ?? "").Trim();
        Width = Math.Clamp(Width, 600, 1400);
        Theme = (Theme ?? "").Trim().ToLowerInvariant() == "light" ? "light" : "dark";
        CooldownSeconds = Math.Clamp(CooldownSeconds, 0, 3600);
        CacheSeconds = Math.Clamp(CacheSeconds, 0, 3600);
        TimeoutMs = Math.Clamp(TimeoutMs, 1000, 30_000);
        RenderTimeoutMs = Math.Clamp(RenderTimeoutMs, 2000, 60_000);
        MaxHeight = Math.Clamp(MaxHeight, 400, 8000);
        ReadmeMaxHeight = Math.Clamp(ReadmeMaxHeight, 0, 6000);
        MaxDescriptionLength = Math.Clamp(MaxDescriptionLength, 0, 1000);
    }

    /// <summary>
    /// 拼面板配置项，返回的是当场拼的快照
    /// </summary>
    /// <returns>配置项</returns>
    public Dictionary<string, ConfigMap> ToConfigMap()
    {
        return new Dictionary<string, ConfigMap>
        {
            ["Heads"] = new ConfigListMap
            {
                Key = "Heads",
                Value = [.. Heads],
                Default = DefaultHeads(),
                MaxCount = 12,
                Description = "命令头，一行一个；比如 /gh torvalds/linux 或 /github https://github.com/owner/repo"
            },
            ["Token"] = new ConfigStringMap
            {
                Key = "Token",
                Value = Token,
                Default = "",
                MaxLength = 300,
                Secret = true,
                Description = "GitHub Token，公开仓库可以不填；填了能提高接口额度，匿名每小时只有 60 次"
            },
            ["Width"] = new ConfigIntMap
            {
                Key = "Width",
                Value = Width,
                Min = 600,
                Max = 1400,
                Default = 900,
                Description = "图片宽度（像素）"
            },
            ["Theme"] = new ConfigEnumMap
            {
                Key = "Theme",
                Value = Theme,
                Default = "dark",
                Options = ["dark", "light"],
                Description = "卡片主题：dark 深色 / light 浅色"
            },
            ["ShowAvatar"] = new ConfigBoolMap
            {
                Key = "ShowAvatar",
                Value = ShowAvatar,
                Default = true,
                Description = "显示仓库拥有者头像；头像拉不到时会用首字母代替"
            },
            ["ShowTopics"] = new ConfigBoolMap
            {
                Key = "ShowTopics",
                Value = ShowTopics,
                Default = true,
                Description = "显示仓库的 topics 标签"
            },
            ["CooldownSeconds"] = new ConfigIntMap
            {
                Key = "CooldownSeconds",
                Value = CooldownSeconds,
                Min = 0,
                Max = 3600,
                Default = 10,
                Description = "同一个人两次查询之间的冷却（秒），0 表示不限制"
            },
            ["CacheSeconds"] = new ConfigIntMap
            {
                Key = "CacheSeconds",
                Value = CacheSeconds,
                Min = 0,
                Max = 3600,
                Default = 300,
                Description = "同一仓库的图片缓存时间（秒），0 表示每次都重新拉取和渲染"
            },
            ["TimeoutMs"] = new ConfigIntMap
            {
                Key = "TimeoutMs",
                Value = TimeoutMs,
                Min = 1000,
                Max = 30000,
                Default = 10000,
                Description = "GitHub 接口超时（毫秒）"
            },
            ["RenderTimeoutMs"] = new ConfigIntMap
            {
                Key = "RenderTimeoutMs",
                Value = RenderTimeoutMs,
                Min = 2000,
                Max = 60000,
                Default = 30000,
                Description = "WebView2 渲染超时（毫秒），第一次渲染要等浏览器初始化和 README 图片"
            },
            ["MaxHeight"] = new ConfigIntMap
            {
                Key = "MaxHeight",
                Value = MaxHeight,
                Min = 400,
                Max = 8000,
                Default = 3200,
                Description = "单张图片最大高度，超过就截断"
            },
            ["ReadmeMaxHeight"] = new ConfigIntMap
            {
                Key = "ReadmeMaxHeight",
                Value = ReadmeMaxHeight,
                Min = 0,
                Max = 6000,
                Default = 2400,
                Description = "README 最多显示多高（像素），0 表示不单独限制；太长时底部会提示"
            },
            ["MaxDescriptionLength"] = new ConfigIntMap
            {
                Key = "MaxDescriptionLength",
                Value = MaxDescriptionLength,
                Min = 0,
                Max = 1000,
                Default = 240,
                Description = "仓库描述最多保留几个字，0 表示不截断"
            }
        };
    }
}
