using PlugBotSharp.Api.Configs;

namespace McmodPlugin;

/// <summary>
/// 插件配置，落盘到 Configs/mcmod/Config.json
/// </summary>
public sealed class McmodConfig
{
    /// <summary>
    /// 默认接口地址
    /// </summary>
    public const string DefaultApiUrl = "https://api.coloryr.com/findmod";

    /// <summary>
    /// 默认命令头
    /// </summary>
    public static List<string> DefaultHeads() => ["/mcmod", "/模组", "/mc百科"];

    /// <summary>
    /// 命令头，可以配多个，第一条会出现在帮助里
    /// </summary>
    public List<string> Heads { get; set; } = DefaultHeads();

    /// <summary>
    /// 帮助信息，默认是内置文案；支持 {head} / {version} / {loader} / {packs}
    /// </summary>
    public string Help { get; set; } = DefaultHelp;

    /// <summary>
    /// 用 markdown 发回复，关掉就是纯文本
    /// </summary>
    public bool UseMarkdown { get; set; }

    /// <summary>
    /// 一次最多回几条，接口一页是 20 条
    /// </summary>
    public int MaxResults { get; set; } = 8;

    /// <summary>
    /// 只搜某个游戏版本，空表示不限
    /// </summary>
    public string GameVersion { get; set; } = "";

    /// <summary>
    /// 只搜某个加载器：any / forge / fabric / quilt / neoforge
    /// </summary>
    public string Loader { get; set; } = "any";

    /// <summary>
    /// 是否把整合包也列出来
    /// </summary>
    public bool IncludeModPacks { get; set; }

    /// <summary>
    /// 是否显示模组作者
    /// </summary>
    public bool ShowAuthor { get; set; } = true;

    /// <summary>
    /// 同一个人两次搜索之间的冷却（秒），0 表示不限制
    /// </summary>
    public int CooldownSeconds { get; set; } = 5;

    /// <summary>
    /// 搜索结果缓存时间（秒），0 表示不缓存
    /// </summary>
    public int CacheSeconds { get; set; } = 300;

    /// <summary>
    /// 接口超时（毫秒）
    /// </summary>
    public int TimeoutMs { get; set; } = 10_000;

    /// <summary>
    /// 搜索接口，一般不用改；换镜像或者本地测试时才改
    /// </summary>
    public string ApiUrl { get; set; } = DefaultApiUrl;

    /// <summary>
    /// 加载器对应的接口编号：0 任意 / 1 Forge / 2 Fabric / 3 Quilt / 4 NeoForge
    /// </summary>
    public int LoaderId => Loader switch
    {
        "forge" => 1,
        "fabric" => 2,
        "quilt" => 3,
        "neoforge" => 4,
        _ => 0
    };

    /// <summary>
    /// 加载器在帮助里的显示名
    /// </summary>
    public string LoaderText => Loader switch
    {
        "forge" => "Forge",
        "fabric" => "Fabric",
        "quilt" => "Quilt",
        "neoforge" => "NeoForge",
        _ => "任意"
    };

    /// <summary>
    /// 内置帮助信息，占位符会被替换
    /// </summary>
    public const string DefaultHelp = """
        用法：{head} <关键词> [页码]
        例：{head} jei
        例：{head} 机械动力 2
        最后一个单独的数字会当成页码
        当前筛选：版本 {version} · 加载器 {loader} · {packs}
        结果来自 MC百科（mcmod.cn），每条会给出条目链接
        """;

    /// <summary>
    /// 算好的帮助文本：占位符换成当前设置
    /// </summary>
    public string ResolveHelp()
    {
        var head = Heads?.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item))?.Trim() ?? "/mcmod";
        var text = string.IsNullOrWhiteSpace(Help) ? DefaultHelp : Help;

        return text
            .Replace("{head}", head)
            .Replace("{version}", string.IsNullOrWhiteSpace(GameVersion) ? "任意" : GameVersion)
            .Replace("{loader}", LoaderText)
            .Replace("{packs}", IncludeModPacks ? "含整合包" : "不含整合包");
    }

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
        Help = string.IsNullOrWhiteSpace(Help) ? DefaultHelp : Help.TrimEnd();
        MaxResults = Math.Clamp(MaxResults, 1, 20);
        CooldownSeconds = Math.Clamp(CooldownSeconds, 0, 3600);
        CacheSeconds = Math.Clamp(CacheSeconds, 0, 3600);
        TimeoutMs = Math.Clamp(TimeoutMs, 1000, 30_000);
        GameVersion = (GameVersion ?? "").Trim();
        Loader = NormalizeLoader(Loader);
        ApiUrl = NormalizeApiUrl(ApiUrl);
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
                Description = "命令头，一行一个；比如 /mcmod jei、/模组 机械动力"
            },
            ["Help"] = new ConfigStringMap
            {
                Key = "Help",
                Value = Help,
                Default = DefaultHelp,
                MaxLength = 2000,
                Multiline = true,
                Description = "帮助信息：只发 /mcmod 或参数不对时回这段；{head} 命令头、{version} 游戏版本、{loader} 加载器、{packs} 整合包开关，留空用内置"
            },
            ["UseMarkdown"] = new ConfigBoolMap
            {
                Key = "UseMarkdown",
                Value = UseMarkdown,
                Default = false,
                Description = "用 markdown 发回复；平台不支持时保持关闭，发纯文本"
            },
            ["MaxResults"] = new ConfigIntMap
            {
                Key = "MaxResults",
                Value = MaxResults,
                Min = 1,
                Max = 20,
                Default = 8,
                Description = "一次最多回几条，接口一页是 20 条"
            },
            ["GameVersion"] = new ConfigStringMap
            {
                Key = "GameVersion",
                Value = GameVersion,
                Default = "",
                MaxLength = 32,
                Placeholder = "留空表示不限，例如 1.20.1",
                Description = "只搜这个游戏版本，空表示不限"
            },
            ["Loader"] = new ConfigEnumMap
            {
                Key = "Loader",
                Value = Loader,
                Default = "any",
                Options = ["any", "forge", "fabric", "quilt", "neoforge"],
                Description = "只搜这个加载器：any 任意、forge、fabric、quilt、neoforge"
            },
            ["IncludeModPacks"] = new ConfigBoolMap
            {
                Key = "IncludeModPacks",
                Value = IncludeModPacks,
                Default = false,
                Description = "把整合包也列出来；默认只列模组"
            },
            ["ShowAuthor"] = new ConfigBoolMap
            {
                Key = "ShowAuthor",
                Value = ShowAuthor,
                Default = true,
                Description = "在结果里显示模组作者，作者太长会截断"
            },
            ["CooldownSeconds"] = new ConfigIntMap
            {
                Key = "CooldownSeconds",
                Value = CooldownSeconds,
                Min = 0,
                Max = 3600,
                Default = 5,
                Description = "同一个人两次搜索之间的冷却（秒），0 表示不限制"
            },
            ["CacheSeconds"] = new ConfigIntMap
            {
                Key = "CacheSeconds",
                Value = CacheSeconds,
                Min = 0,
                Max = 3600,
                Default = 300,
                Description = "相同关键词的搜索结果缓存时间（秒），0 表示每次都请求接口"
            },
            ["TimeoutMs"] = new ConfigIntMap
            {
                Key = "TimeoutMs",
                Value = TimeoutMs,
                Min = 1000,
                Max = 30000,
                Default = 10000,
                Description = "接口超时（毫秒）"
            },
            ["ApiUrl"] = new ConfigStringMap
            {
                Key = "ApiUrl",
                Value = ApiUrl,
                Default = DefaultApiUrl,
                MaxLength = 300,
                Description = "搜索接口，一般不用改；换镜像或者本地测试时才改"
            }
        };
    }

    /// <summary>
    /// 加载器只认这几个值，写坏了就当任意
    /// </summary>
    private static string NormalizeLoader(string? loader)
    {
        var value = (loader ?? "").Trim().ToLowerInvariant();

        return value is "forge" or "fabric" or "quilt" or "neoforge" ? value : "any";
    }

    /// <summary>
    /// 接口地址必须是 http / https，写坏了用默认地址
    /// </summary>
    private static string NormalizeApiUrl(string? url)
    {
        var value = (url ?? "").Trim();

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? value
            : DefaultApiUrl;
    }
}
