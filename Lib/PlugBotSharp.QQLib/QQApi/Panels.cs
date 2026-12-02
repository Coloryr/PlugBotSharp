using System.Text.Json.Serialization;

namespace PlugBotSharp.QQLib;

/// <summary>
/// 指令面板接口：v2/panels
/// </summary>
public static partial class QQApi
{
    /// <summary>
    /// 面板接口路径
    /// </summary>
    public const string PanelPath = "v2/panels";

    /// <summary>
    /// 取某个范围下的面板列表
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <param name="scope">c2c / group / channel / dm</param>
    /// <param name="cursor">翻页游标</param>
    public static Task<PanelListObj?> GetPanelsAsync(string token, string scope, string? cursor = null)
    {
        var path = $"{PanelPath}?scope={Uri.EscapeDataString(scope)}&limit=50";

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            path += "&cursor=" + Uri.EscapeDataString(cursor);
        }

        return Get(token, path, QQJsonContext.Default.PanelListObj);
    }

    /// <summary>
    /// 创建面板
    /// </summary>
    public static Task<(CreatePanelResObj? Data, long Code)> CreatePanelAsync(string token, CreatePanelObj obj)
    {
        return Post(token, PanelPath, obj, QQJsonContext.Default.CreatePanelObj,
            QQJsonContext.Default.CreatePanelResObj);
    }

    /// <summary>
    /// 修改面板
    /// </summary>
    public static Task<bool> UpdatePanelAsync(string token, string panelId, PanelObj panel)
    {
        var obj = new UpdatePanelObj { Panel = panel };

        return Put(token, $"{PanelPath}/{Uri.EscapeDataString(panelId)}", obj,
            QQJsonContext.Default.UpdatePanelObj);
    }

    /// <summary>
    /// 删除面板
    /// </summary>
    public static Task<bool> DeletePanelAsync(string token, string panelId)
    {
        return SendBoolean(token, HttpMethod.Delete, $"{PanelPath}/{Uri.EscapeDataString(panelId)}", null);
    }
}

/// <summary>
/// 面板里的一个条目
/// </summary>
public record PanelItemObj
{
    /// <summary>
    /// 元素名称，最多 14 字符
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>
    /// 元素描述，最多 30 字符
    /// </summary>
    [JsonPropertyName("desc")]
    public string Desc { get; set; } = "";

    /// <summary>
    /// 类型：command / link
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "command";

    /// <summary>
    /// 跳转链接，type 为 link 时使用
    /// </summary>
    [JsonPropertyName("link")]
    public string Link { get; set; } = "";

    /// <summary>
    /// 仅管理员可用
    /// </summary>
    [JsonPropertyName("only_admin")]
    public bool OnlyAdmin { get; set; }
}

/// <summary>
/// 面板内容
/// </summary>
public record PanelObj
{
    /// <summary>
    /// 面板条目
    /// </summary>
    [JsonPropertyName("items")]
    public List<PanelItemObj> Items { get; set; } = [];

    /// <summary>
    /// 备注
    /// </summary>
    [JsonPropertyName("remark")]
    public string Remark { get; set; } = "";

    /// <summary>
    /// 版本号，更新时带回去
    /// </summary>
    [JsonPropertyName("version")]
    public int Version { get; set; }
}

/// <summary>
/// 面板记录
/// </summary>
public record PanelRecordObj
{
    [JsonPropertyName("panel_id")]
    public string PanelId { get; set; } = "";

    [JsonPropertyName("scope")]
    public string Scope { get; set; } = "";

    [JsonPropertyName("target_type")]
    public string TargetType { get; set; } = "";

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; } = "";

    [JsonPropertyName("updated_at")]
    public string UpdatedAt { get; set; } = "";

    [JsonPropertyName("version")]
    public int Version { get; set; }

    [JsonPropertyName("panel")]
    public PanelObj Panel { get; set; } = new();
}

/// <summary>
/// 面板列表
/// </summary>
public record PanelListObj
{
    [JsonPropertyName("records")]
    public List<PanelRecordObj> Records { get; set; } = [];

    [JsonPropertyName("next_cursor")]
    public string NextCursor { get; set; } = "";

    [JsonPropertyName("is_end")]
    public bool IsEnd { get; set; }
}

/// <summary>
/// 创建面板的请求
/// </summary>
public record CreatePanelObj
{
    [JsonPropertyName("panel")]
    public PanelObj Panel { get; set; } = new();

    [JsonPropertyName("scope")]
    public string Scope { get; set; } = "";

    [JsonPropertyName("target_type")]
    public string? TargetType { get; set; }

    [JsonPropertyName("user_openids")]
    public List<string>? UserOpenIds { get; set; }

    [JsonPropertyName("group_openids")]
    public List<string>? GroupOpenIds { get; set; }
}

/// <summary>
/// 创建面板的结果
/// </summary>
public record CreatePanelResObj
{
    [JsonPropertyName("panel_id")]
    public string PanelId { get; set; } = "";
}

/// <summary>
/// 修改面板的请求
/// </summary>
public record UpdatePanelObj
{
    [JsonPropertyName("panel")]
    public PanelObj Panel { get; set; } = new();
}
