# PlugBotSharp.Api

组件开发用的 API 包：插件、代理、运行库只引用这个包，不引用宿主。

- 组件接口：`IBasePlugin`、`IBaseProxy`、`IProxyInstasnce`、`IBaseLib`、`IComponent`
- 消息模型：`BaseMessage` 及文本、图片、Markdown、卡片、引用、直通、事件等类型
- 注册与句柄：`IRegister`、`SendHandle`、`RaiseHandle`、`ProxyEventHandle`、状态句柄
- 面板：`ConfigMap`、`IPanelView`、`IRawMessageView`
- 宿主能力：`ComponentApi`、`CertStore`

## 安装

```bash
dotnet add package PlugBotSharp.Api --version 1.0.0
```

组件工程还需要引用 `PlugBotSharp.MetaGen`（构建工具包），由它读取 `Meta.cs` 生成 `Meta.json` 并打包成组件 zip。

## 使用

```csharp
public class PluginMain : IBasePlugin
{
    public bool Init(string path) => true;
    public bool Load() => true;
    public bool Unload() => true;
    public bool Enable() => true;
    public bool Disable() => true;
    public void Reload() { }
    public Dictionary<string, ConfigMap> ConfigMap() => new();
    public void UpdateMap(Dictionary<string, ConfigMap> data) { }

    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(message =>
            message.Message is TextMessage text ? [new TextMessage("收到：" + text.Text)] : []);
    }
}
```

教程见仓库 `docs/` 目录，组件清单和打包见 `docs/reference/package.md`。

## 目标框架

- `net10.0`
- 依赖 `Microsoft.AspNetCore.App` 共享框架和 `NLog`，组件运行在宿主进程里，不需要自己启动服务

## 许可

MIT，见仓库根目录 `LICENSE-MIT`。
