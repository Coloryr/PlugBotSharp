using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.Api;

/// <summary>
/// 面板自定义视图：代理 / 实例实现这个接口，实例设置页会多出一块自己的面板
/// </summary>
public interface IPanelView
{
    /// <summary>
    /// 当前要显示的面板列表，设置页会按顺序生成 tab，第一个 tab 固定是配置
    /// </summary>
    List<PanelView> GetPanelView();

    /// <summary>
    /// 执行面板里的操作，参数和返回值都是 JSON，具体含义由视图类型决定
    /// </summary>
    /// <param name="key">操作标识</param>
    /// <param name="argument">操作参数，可以为空</param>
    Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null);
}

/// <summary>
/// 自定义面板的视图描述
/// </summary>
public sealed record PanelView
{
    /// <summary>
    /// 视图类型，网页端按这个选组件：generic 只有按钮，qq.panels 是 QQ 指令面板
    /// </summary>
    [JsonPropertyName("kind")]
    public string Kind { get; init; } = "generic";

    /// <summary>
    /// 标题
    /// </summary>
    [JsonPropertyName("title")]
    public string Title { get; init; } = "";

    /// <summary>
    /// 说明
    /// </summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = "";

    /// <summary>
    /// 通用按钮，所有视图都可以带
    /// </summary>
    [JsonPropertyName("buttons")]
    public List<PanelButton> Buttons { get; init; } = [];

    /// <summary>
    /// 视图的初始数据，由具体视图解释
    /// </summary>
    [JsonPropertyName("data")]
    public JsonNode? Data { get; init; }

    /// <summary>
    /// 自定义 HTML，填了面板会放进沙箱 iframe 里显示，优先于 Kind。
    /// 里面的脚本可以调 <c>panelAction(key, argument)</c> 请求后端，返回 Promise。
    /// </summary>
    [JsonPropertyName("html")]
    public string Html { get; init; } = "";
}

/// <summary>
/// 面板上的一个自定义按钮
/// </summary>
public sealed record PanelButton
{
    /// <summary>
    /// 按钮标识，点的时候原样传回 <see cref="IPanelView.InvokePanelAction"/>
    /// </summary>
    [JsonPropertyName("key")]
    public required string Key { get; init; }

    /// <summary>
    /// 按钮文字
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// 鼠标悬停时的说明
    /// </summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = "";

    /// <summary>
    /// 样式：primary、danger，留空是普通按钮
    /// </summary>
    [JsonPropertyName("style")]
    public string Style { get; init; } = "";

    /// <summary>
    /// 点击前是否弹确认框
    /// </summary>
    [JsonPropertyName("confirm")]
    public bool Confirm { get; init; }
}

/// <summary>
/// 自定义面板操作的执行结果
/// </summary>
public sealed record PanelResult
{
    /// <summary>
    /// 是否成功
    /// </summary>
    [JsonPropertyName("ok")]
    public bool Ok { get; init; }

    /// <summary>
    /// 给用户看的结果说明
    /// </summary>
    [JsonPropertyName("message")]
    public string Message { get; init; } = "";

    /// <summary>
    /// 返回给视图的数据，比如列表查询结果
    /// </summary>
    [JsonPropertyName("data")]
    public JsonNode? Data { get; init; }

    /// <summary>
    /// 成功
    /// </summary>
    public static PanelResult Success(string message = "", JsonNode? data = null)
    {
        return new PanelResult { Ok = true, Message = message, Data = data };
    }

    /// <summary>
    /// 失败
    /// </summary>
    public static PanelResult Fail(string message)
    {
        return new PanelResult { Ok = false, Message = message };
    }
}

/// <summary>
/// RawMessage 的 HTML 预览：代理实现这个接口，调试面板里就能把直通消息渲染成控件
/// </summary>
public interface IRawMessageView
{
    /// <summary>
    /// 把代理自己的 RawMessage 渲染成 HTML
    /// </summary>
    /// <param name="message">直通消息</param>
    /// <returns>返回 null 表示不认得这条消息，调试面板退回显示文本</returns>
    string? Render(RawMessage message);
}
