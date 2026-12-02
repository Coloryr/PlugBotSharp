# 第三章：写一个代理

代理接一个平台：登录、收事件、把消息翻译成统一模型，再把插件返回的消息翻译成平台格式发出去。**代理里不写业务逻辑。**

这一章按顺序把代理写出来，代码都是可以直接跑的骨架，完整实现看 [ProxyDemo](../../Proxy/ProxyDemo)。

## 1. 代理要做的三件事

```
平台协议（http / ws / 长连接） ──▶ 代理 ──▶ ProxyMessage ──▶ Dispatch ──▶ 插件
                                   ▲                                   │
                                   └────── 平台报文 ◀── BaseMessage ◀────┘
```

1. **收**：把平台的消息转成 `ProxyMessage`
2. **转**：调用 `Dispatch(message)`，拿到插件要回的 `List<BaseMessage>`
3. **发**：把 `BaseMessage` 转回平台格式发出去；插件主动发的消息走 `SendAsync`

## 2. 建工程

```
Proxy/EchoProxy/
  EchoProxy.csproj
  Meta.cs
  ProxyMain.cs          组件：配置、创建实例
  EchoInstance.cs       实例：连接、收发、状态
  DataObjs.cs           报文模型 + JsonSerializerContext（可选）
```

`csproj` 和插件一样：引用 `PlugBotSharp.Api`、引用 `MetaGen` 但不带 dll、Import 打包目标。

## 3. 清单 Meta.cs

```csharp
public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "EchoProxy",
        Id = "echoproxy",
        Version = "1.0.0",
        Description = "示例代理",
        Type = ComponentType.Proxy,
        Dlls = ["EchoProxy.dll"],
        Deps = []
    };
}
```

`Type` 必须是 `ComponentType.Proxy`，只有代理能被创建实例。

## 4. 组件：ProxyMain

```csharp
public class ProxyMain : IBaseProxy
{
    private string _path = "";
    private ProxyConfigObj _config = new();

    public bool Init(string path)          // Configs/echoproxy
    {
        _path = path;
        ReadConfig();

        return true;
    }

    public bool Load() => true;
    public bool Unload() => true;
    public bool Enable() => true;
    public bool Disable() => true;

    public void Reload() => ReadConfig();

    // 组件级订阅，一般空着
    public void RegisterEventHook(IRegister register) { }

    // 一个实例 = 一个账号 / 一条连接
    public IProxyInstasnce CreateInstance() => new EchoInstance(Meta.Info.Id);

    // 组件配置变了，推给已有实例
    public void Reload(IProxyInstasnce instasnce) { }

    public Dictionary<string, ConfigMap> ConfigMap() => new()
    {
        ["LogMessage"] = new ConfigBoolMap { Key = "LogMessage", Value = _config.LogMessage, Default = false }
    };

    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("LogMessage", out var item) && item is ConfigBoolMap map)
        {
            _config.LogMessage = map.Value;
        }
    }

    private void ReadConfig() { /* 读 Configs/echoproxy/Config.json */ }
}
```

## 5. 实例：连平台、收消息

实例是代理的核心，一个实例对应一个账号：

```csharp
public class EchoInstance : IProxyInstasnce
{
    private readonly string _proxyId;
    private Guid _uuid;
    private bool _enabled;

    private ProxyEventHandle? _dispatch;      // 收消息后注入
    private StateValueHandle? _recvState;
    private int _recv;

    public EchoInstance(string proxyId) => _proxyId = proxyId;

    public void Init(string path, Guid uuid)   // Instances/{uuid}
    {
        _uuid = uuid;
    }

    public bool Load() => true;
    public void Reload() { }
    public bool Unload() => true;
    public bool Enable() { _enabled = true; return true; }
    public bool Disable() { _enabled = false; return true; }
    public void Tick() { }                     // 每秒一次：重连、重试

    public void RegisterEventHook(IRegister register)
    {
        _dispatch = register.RegisterProxyEvent();
        register.RegisterHttpPath(HandleAsync);

        _recvState = register.RegisterState("recv", "收到条数", "平台推进来的消息条数");
    }

    // 平台来了消息（http / ws 回调里都行）
    private void OnPlatformMessage(string sender, string target, string text, string replyId)
    {
        var message = new ProxyMessage
        {
            Id = _proxyId,
            Uuid = _uuid,
            SenderType = MessageSenderType.Group,
            Sender = sender,
            Target = target,
            ReplyId = replyId,
            Message = new TextMessage(text)
        };

        _recvState?.Set(++_recv);

        var replies = _dispatch?.Dispatch(message) ?? [];

        foreach (var reply in replies)
        {
            SendToPlatform(target, Describe(reply));
        }
    }

    // http 入口：把报文转成一条消息（真实代理这里换成 ws / 长连接的回调）
    private async Task HandleAsync(HttpContext ctx)
    {
        var request = await JsonSerializer.DeserializeAsync<RequestObj>(ctx.Request.Body) ?? new RequestObj();

        OnPlatformMessage(request.Sender, request.Target, request.Text, request.ReplyId);

        await ctx.Response.WriteAsJsonAsync(new { ok = true });
    }

    // 桩：真正发到平台，换成你自己的发送实现
    private void SendToPlatform(string target, string text) { }

    private static string Describe(BaseMessage message) => message switch
    {
        TextMessage text => text.Text,
        MarkdownMessage markdown => markdown.Content,
        ListMessage list => string.Join(" ", list.Messages.Select(Describe)),
        _ => `[{message.Type}]`
    };
}
```

- `Dispatch` 是**同步**的，插件回调可能很慢，别在锁里调
- 返回 `List<BaseMessage>`，按 `message.Type` 分派到平台格式（文本、图片、列表……）
- 平台发不了的类型直接丢，不要抛异常
- 平台事件（进群、成员变动、加群申请）没有正文，转成 `EventMessage` 的子类型再 `Dispatch`；事件没有消息 id，回复一般发不出去

```csharp
/// <summary>
/// http 报文模型
/// </summary>
public class RequestObj
{
    public string Sender { get; set; } = "";
    public string Target { get; set; } = "";
    public string Text { get; set; } = "";
    public string ReplyId { get; set; } = "";
}
```

## 6. 插件主动发的消息：SendAsync

```csharp
public async Task SendAsync(ProxyMessage message, BaseMessage reply)
{
    var target = string.IsNullOrEmpty(message.Target) ? message.Sender : message.Target;

    await SendToPlatformAsync(target, Describe(reply));
}
```

调用链是：插件 `SendHandle.SendAsync` → 所有发送拦截器 → 目标实例的 `SendAsync`。拦截器已经放行，实例只管发。

## 7. 实例配置

```csharp
public Dictionary<string, ConfigMap> ConfigMap() => new()
{
    ["Callback"] = new ConfigStringMap
    {
        Key = "Callback",
        Value = _data.Callback,
        Default = "",
        Description = "回复发到这个地址"
    },
    ["TimeoutSeconds"] = new ConfigIntMap
    {
        Key = "TimeoutSeconds",
        Value = _data.TimeoutSeconds,
        Min = 1, Max = 60, Default = 10
    }
};
```

实例配置存在 `Instances/{uuid}/config.json`，由实例自己读写；面板保存后宿主会调 `Reload`。

## 8. 打包和测试

```bash
dotnet build Proxy/EchoProxy/EchoProxy.csproj
```

产物 `EchoProxy.zip`，装进面板 → 启用组件 → 新建实例 → 调用实例的 http 路径：

```bash
curl -X POST http://127.0.0.1:10001/api/echoproxy/{实例uuid} ^
  -H "Content-Type: application/json" ^
  -d "{\"sender\":\"u1\",\"target\":\"g1\",\"text\":\"/text\"}"
```

能看到插件回的文本就说明「收 → 转 → 发」全通了。

## 9. 自定义面板

设置页除了配置表单，还能显示代理 / 实例自己的面板：实现 `IPanelView`，`GetPanelView()` 返回一组视图。设置页的 tab 里第一个固定是「配置」，后面按返回顺序排列，用 `Title` 当 tab 名。

```csharp
public class EchoProxy : IBaseProxy, IPanelView
{
    private int _count;

    public List<PanelView> GetPanelView() =>
    [
        new PanelView
        {
            Kind = "generic",
            Title = "回声",
            Description = "演示自定义面板",
            Buttons =
            [
                new PanelButton { Key = "ping", Name = "发一条测试", Description = "打一条日志" }
            ]
        }
    ];

    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        if (key != "ping")
        {
            return Task.FromResult(PanelResult.Fail("未知操作"));
        }

        _count++;

        return Task.FromResult(PanelResult.Success($"已发送 {_count} 次"));
    }
}
```

实例实现同一个接口就是实例级面板，配置页和实例页都会显示。返回的 `Data`、传入的 `argument` 都是 `JsonNode`，格式自己定；一个对象可以返回多个视图，设置页会按顺序生成 tab，比如 QQ 实例分成「机器人信息」「单聊面板」「群聊面板」「频道面板」「群私信面板」「连接」。

### 直接返回 HTML

`Html` 比按钮更自由：面板把 HTML 放进沙箱 iframe，脚本可以调 `panelAction(key, argument)`，返回 Promise：

```csharp
public List<PanelView> GetPanelView() =>
[
    new PanelView
    {
        Title = "HTML 面板",
        Html = """
        <button id="btn">点我</button>
        <p id="msg"></p>
        <script>
          document.getElementById('btn').onclick = function () {
            panelAction('hello', { name: 'test' }).then(function (r) {
              document.getElementById('msg').textContent = r.message;
            });
          };
        </script>
        """
    }
];

public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
{
    var name = argument?["name"]?.GetValue<string>() ?? "";

    return Task.FromResult(PanelResult.Success($"你好，{name}"));
}
```

iframe 是 `sandbox="allow-scripts"`，拿不到宿主页面的 cookie 和 DOM，只能通过 `panelAction` 和后端通信。HTML 里的平台数据要自己转义。

`PlugBotSharp.QQProxy` 的实例面板用的是 `qq.panels` 视图，直接管理 QQ 开放平台的指令面板；`ProxyDemo` 里有一个最小的 HTML 面板示例。

面板的远程接口：

| 接口 | 说明 |
| --- | --- |
| `GET /api/admin/{components/{id} \| instances/{uuid}}/panel` | 取面板视图列表，第一个 tab 是配置 |
| `POST /api/admin/{components/{id} \| instances/{uuid}}/panel/{key}` | 执行操作，请求体是 JSON 参数 |

## 10. 常见坑

| 现象 | 原因 |
| --- | --- |
| 插件收不到消息 | 忘了 `Dispatch`，或者 `ProxyEventHandle` 没在 `RegisterEventHook` 里拿 |
| 回复发给了错误的实例 | `ProxyMessage.Uuid` 填错，宿主按它找实例 |
| 插件主动发消息被拒 | `SendHandle` 填了自己的代理 id 且不是自己这个实例 |
| 禁用后还在发 | `Disable` 里没停连接 / 定时器 |
| 消息重复 | 同一个 `ProxyMessage` `Dispatch` 了两次，或者转发时没做回环保护 |
| 卡住整个机器人 | `Dispatch` 或 `Tick` 里做了耗时操作 |

现有代理（QQ / OneBot / GsCore）的实现细节见 [proxy.md](../reference/proxy.md)。

---

上一章：[第二章 · 完整插件制作](ch02-plugin.md) ｜ [返回目录](../README.md) ｜ 下一章：[第四章 · 写一个运行库](ch04-lib.md)
