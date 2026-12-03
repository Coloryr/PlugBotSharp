# McPing（PlugBotSharp 插件）

Minecraft 服务器状态查询插件，是 [McPing](https://github.com/Coloryr/McPing) 的插件化重写：原来的独立程序和机器人连接代码都不要了，只保留「查服务器」和「画 MOTD」两件事，消息收发交给宿主和代理。

- Java 版：1.7 及以后走状态查询，1.6 及以前走旧版 `0xFE 0x01`
- 基岩版：RakNet 的 unconnected ping / pong
- 没写端口时先查 `_minecraft._tcp` 的 SRV 记录
- MOTD 渲染成图片：颜色、加粗、斜体、下划线、删除线、乱码、表情、中文都能画
- 面板配置、累计状态、冷却、结果缓存

## 命令

| 消息 | 效果 |
| --- | --- |
| `/mc` | 配了 `DefaultServer` 就查它，没配就回用法 |
| `/mc <地址>` | 查 `<地址>`，端口默认 25565 |
| `/mc <地址> <端口>` | 分开写端口也行（地址结尾多写了「：」也不要紧） |
| `/mc <地址>:<端口>` | 端口写在地址里 |
| `/mc` | 用法 |

- 地址支持域名、IPv4、IPv6（`[::1]:25565`），也接受 `minecraft://` 前缀
- 冒号写中文「：」也认，中文输入法的全角数字（`：２５５６５`）也认，解析前会换成半角
- Java 版查不到会自动试基岩版的 19132（写了端口就先试那个端口）
- 回复先发一条「正在获取」，查到之后发图片；开了 `TextOnly` 就发文本

## 效果

Java 版（两行 MOTD、颜色、表情、中文）：

![Java 版效果](docs/sample-java.png)

基岩版（长 MOTD 自动换行、第二行 MOTD、游戏模式）：

![基岩版效果](docs/sample-bedrock.png)

## 安装

```bash
dotnet build Plugin/McPingPlugin/McPingPlugin.csproj
```

产物是 `Plugin/McPingPlugin/bin/Debug/net10.0/McPingPlugin.zip`，在面板「组件」页上传后加载、启用即可。

- 依赖 `SkiaSharp`，走 `Deps` 里的 NuGet 声明，宿主会自动装到 `Nugets/`
- 不用装运行库，也不用改代理：QQ、OneBot、KOOK、Discord 上都能用

## 配置

面板「组件」页的设置，落盘在 `Configs/mcping/Config.json`。

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Head` | `/mc` | 命令头，消息以它开头才处理 |
| `DefaultServer` | 空 | 只发命令头时查哪个服务器 |
| `Help` | 内置用法 | 帮助信息：只发 `/mc` 或参数不对时回这段；默认已填好内置文案，支持 {prefix} {server} {default} |
| `TimeoutMs` | `5000` | 单次连接超时（毫秒） |
| `CooldownSeconds` | `10` | 同一个人查询的冷却，`0` 不限制 |
| `CacheSeconds` | `0` | 同一个服务器的结果缓存，`0` 不缓存 |
| `EnableSrv` | 开 | 查 SRV（只在没写端口、也不是 IP 时） |
| `EnableBedrock` | 开 | Java 失败后试基岩版 |
| `EnableLegacy` | 开 | Java 连上了但响应看不懂时，再试 1.6 的旧版查询 |
| `TextOnly` | 关 | 只回文本，不生成图片 |
| `ImageWidth` | `660` | 图片宽度 |
| `FontSize` | `17` | 字号 |
| `MaxMotdLines` | `3` | MOTD 最多显示几行，超出用省略号截断 |
| `FontNormal` / `FontBold` / `FontItalic` | `Microsoft YaHei` | 正文 / 加粗 / 斜体字体，Linux 上可以换 `Noto Sans CJK SC` |
| `FontEmoji` | `Segoe UI Emoji` | 表情字体 |
| `BackgroundColor` | `#1C1C1C` | 背景色 |
| `GoodPingColor` / `BadPingColor` | `#7CFC00` / `#FF4500` | 延迟在 100ms 上下分别用的颜色 |
| `PlayerColor` / `VersionColor` | `#A020F0` / `#8B795E` | 在线人数 / 版本的颜色 |

生成的图片放在 `Configs/mcping/Images/`，超过 30 分钟或者超过 200 张会在下次生成时清掉。

## 面板状态

| 状态 | 说明 |
| --- | --- |
| `queries` | 累计查询次数，重启后接着上次的数 |
| `failures` | 累计失败次数 |
| `last` | 最近一次查询的服务器和延迟 |
| `recent` | 最近查过的服务器 → 类型 / 人数 / 延迟 |

## 清理缓存

设置页多一个「缓存」标签，点「清理缓存」（会先弹确认）会：

- 清空查询结果缓存，下次查询重新 ping
- 删掉 `Images` 目录里已经生成的 PNG，释放磁盘

## 和旧版 McPing 的对照

| 旧版 `config.json` | 现在 |
| --- | --- |
| `Head` | `Head` |
| `DefaultIP` | `DefaultServer`（可以带端口） |
| `Delay` | `CooldownSeconds` |
| `Show.*` | 同名配置，颜色值的写法不变 |
| `Group` | 不需要：想限制在哪些群用，交给代理或别的插件 |
| `Robot.Url` / `Robot.Port` / `IsOnebot` | 不需要：消息收发是代理的事 |
| `NoInput` | 不需要：插件没有控制台 |

原来 `/mc` 只查默认服务器、`/mc IP 端口` 查指定服务器，现在这两种写法都还在；额外支持 `/mc 地址:端口`。

## 目录

```
McPingPlugin.csproj      工程，引用 PlugBotSharp.Api 和 SkiaSharp
Meta.cs                  组件清单（id = mcping，依赖 SkiaSharp）
PluginMain.cs            插件本体：命令、配置、状态、冷却、缓存、图片落盘
McPingConfig.cs          配置对象和面板配置项
McPingCommandParser.cs   命令解析
Ping/                    协议层：地址、Java / 基岩版 ping、SRV、MOTD 模型
Render/                  SkiaSharp 渲染：主题和布局
```

## 开发

```bash
dotnet build Plugin/McPingPlugin/McPingPlugin.csproj
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~McPingPluginTests"
```

测试里带了假的 Java 服务端（TCP，走真实状态协议）和假的基岩版服务端（UDP pong），渲染用真实 SkiaSharp 出图，不依赖外网。
