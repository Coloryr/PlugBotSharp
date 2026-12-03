# PlugBotSharp

通用平台机器人框架

- **单进程**：面板、机器人、插件都运行在一个进程
- **组件热插拔**：组件是一个 zip，面板里上传就能装，加载 / 卸载 / 禁用都不用重启
- **插件与平台解耦**：同一个插件可以同时在QQ、OneBot、KOOK、Discord等平台上处理消息，换平台不用改代码
- **自带管理面板**：组件、实例、配置、实时状态、调试聊天、账户都在网页里操作
- **支持Https证书**：自带TLS证书管理，可以配置https证书

---

## 已接入平台

| 平台 | 组件 | 适合场景 |
| --- | --- | --- |
| QQ 机器人（官方） | [`QQProxy`](Proxy/PlugBotSharp.QQProxy) | QQ 群 / 单聊机器人，支持 WebHook、自建 HTTP、WebSocket 三种收消息方式 |
| OneBot 11 / 12 | [`OneBotProxy`](Proxy/PlugBotSharp.OneBotProxy) | 接 NapCat、Lagrange 等 OneBot 实现，作为客户端或服务端 |
| KOOK | [`KookProxy`](Proxy/PlugBotSharp.KookProxy) | KOOK 频道 / 私聊机器人 |
| Discord | [`DiscordProxy`](Proxy/PlugBotSharp.DiscordProxy) | Discord 服务器 / 私信机器人 |
| gsuid_core | [`GsCoreProxy`](Proxy/PlugBotSharp.GsCoreProxy) | 把原神、星铁等 gsuid_core 插件接到任意聊天平台 |
| GitHub | [`GitHubProxy`](Proxy/PlugBotSharp.GitHubProxy) | 收仓库 webhook（push、issue、PR、评论），可自动回评论 |

同一个进程里可以同时开多个平台的多个实例，插件收到的是同一套消息模型。完整的组件清单和目录见下面的[组件列表](#组件列表)。

## 组件列表

组件分插件、代理、运行库三类，代码分别在 `Plugin/`、`Proxy/`、`Lib/` 下，构建后各自产出一个 zip，在面板「组件」页上传就能装。目前仓库里有 8 个插件、7 个代理、6 个运行库（含示例组件）。

组件的 `id` 是它在面板、接口和事件里的唯一名字：接口是 `/api/{id}`，自定义事件是 `[id]事件名`，同一个 id 不能重复。

### 插件

| 组件 | id | 说明 |
| --- | --- | --- |
| [DemoPlugin](Plugin/DemoPlugin) | `demo` | 示例插件：文本、markdown、内嵌键盘、卡片、引用、自定义事件、发送拦截 |
| [GitHubCardPlugin](Plugin/GitHubCardPlugin) | `githubcard` | GitHub 仓库 / 用户卡片：默认渲染卡片，用户名渲染用户，`/gh readme` 单独渲染 README，指令最后可加 `dark` / `light`；qqproxy 把图片内嵌进 markdown 带网址按钮（一条消息）；渲染字段可勾选并预览，帮助信息可编辑 |
| [McmodPlugin](Plugin/McmodPlugin) | `mcmod` | MC百科模组搜索：按关键词查模组，返回 mcmod.cn 条目链接，支持版本 / 加载器筛选 |
| [McPingPlugin](Plugin/McPingPlugin) | `mcping` | Minecraft 服务器状态查询：Java / 基岩版 ping、SRV、MOTD 渲染成图片 |
| [QaPlugin](Plugin/QaPlugin) | `qa` | 问答组件：文本 / 图片问答 + 按钮矩阵，按钮可发指令 / 打开网页，可设点击权限 |
| [QuotaPlugin](Plugin/QuotaPlugin) | `quota` | 查询本群今天的主动消息额度（QQ 群，读 QQ 代理的 quota.json） |
| [SystemInfoPlugin](Plugin/SystemInfoPlugin) | `sysinfo` | 系统信息查询：CPU、内存、磁盘、网络、进程、开机时间；回复模板可配，子命令可单独设权限 |
| [GroupNotifyPlugin](Plugin/GroupNotifyPlugin) | `groupnotify` | 机器人进群 / 退群处理：进群欢迎、退群通知、记录已加入的群 |

### 代理

| 组件 | id | 说明 |
| --- | --- | --- |
| [QQProxy](Proxy/PlugBotSharp.QQProxy) | `qqproxy` | 官Q机器人，支持 WebHook、自建 HTTP、WebSocket |
| [OneBotProxy](Proxy/PlugBotSharp.OneBotProxy) | `onebotproxy` | OneBot 11 / 12，可以当客户端也可以当服务端 |
| [KookProxy](Proxy/PlugBotSharp.KookProxy) | `kookproxy` | KOOK 频道 / 私聊 |
| [DiscordProxy](Proxy/PlugBotSharp.DiscordProxy) | `discordproxy` | Discord 服务器 / 私信 |
| [GsCoreProxy](Proxy/PlugBotSharp.GsCoreProxy) | `gscoreproxy` | 接 gsuid_core，把原神 / 星铁插件接到任意聊天平台 |
| [GitHubProxy](Proxy/PlugBotSharp.GitHubProxy) | `githubproxy` | 收 GitHub webhook，可自动回评论 |
| [ProxyDemo](Proxy/ProxyDemo) | `proxydemo` | 示例代理，演示怎么把外部消息转给插件 |

### 运行库

| 组件 | id | 说明 |
| --- | --- | --- |
| [QQLib](Lib/PlugBotSharp.QQLib) | `qqlib` | QQ 机器人平台模型、键盘和卡片、消息转换、接口封装 |
| [OneBotLib](Lib/PlugBotSharp.OneBotLib) | `onebotlib` | OneBot 消息段模型和 BaseMessage 转换 |
| [KookLib](Lib/PlugBotSharp.KookLib) | `kooklib` | KOOK 平台模型和接口 |
| [DiscordLib](Lib/PlugBotSharp.DiscordLib) | `discordlib` | Discord 平台模型和接口 |
| [GitHubLib](Lib/PlugBotSharp.GitHubLib) | `githublib` | GitHub webhook 模型、验签和评论接口 |
| [DemoLib](Lib/DemoLib) | `demolib` | 示例运行库，演示 Lib 组件的写法 |

运行库是给插件 / 代理提供类型的，一般不用手动装：装组件时宿主会按 `Meta.json` 里的 `Deps` 检查依赖，缺哪个会在组件页提示。

### 组件包在哪

`dotnet build PlugBotSharp.slnx` 之后，每个组件的 zip 在自己的 `bin/<配置>/net10.0/` 下：

```bash
# 问答组件
Plugin/QaPlugin/bin/Debug/net10.0/QaPlugin.zip
# QQ 代理
Proxy/PlugBotSharp.QQProxy/bin/Debug/net10.0/PlugBotSharp.QQProxy.zip
```

把 zip 传到面板「组件」页，加载、启用即可。插件 / 代理的用法和配置写在各自目录的 `README.md` 里（还没有的看 [docs/reference](docs/reference) 的参考手册）。

### NuGet 包

组件工程不克隆仓库也能开发，引用这两个包即可：

| 包 | 用途 | 许可 |
| --- | --- | --- |
| `PlugBotSharp.Api` | 组件接口、消息模型、注册器、句柄 | MIT |
| `PlugBotSharp.MetaGen` | 构建工具：读 `Meta.cs` 生成 `Meta.json`，打包成组件 zip | MIT |

```bash
dotnet add package PlugBotSharp.Api --version 1.0.0
dotnet add package PlugBotSharp.MetaGen --version 1.0.0
```

`PlugBotSharp.MetaGen` 的 targets 会自动导入，不用手写 `Import`。自己打包发布：

```powershell
powershell -ExecutionPolicy Bypass -File build\pack-nuget.ps1 -Version 1.0.0
```

产物在 `artifacts/packages`。

### 发布到 NuGet（Trusted Publishing）

仓库带 `.github/workflows/publish-nuget.yml`，推 `v*` tag 时自动打包并发布，用 GitHub OIDC 换 1 小时临时 API key，不保存长期密钥。

1. 登录 nuget.org，打开 **Trusted Publishing**，新建策略：
   - Repository Owner：`Coloryr`
   - Repository：`PlugBotSharp`
   - Workflow File：`publish-nuget.yml`（只填文件名，不带 `.github/workflows/`）
2. GitHub 仓库 **Settings → Secrets and variables → Actions** 添加 `NUGET_USER`，值是 nuget.org 用户名（不是邮箱）
   - 用户名不是敏感信息，推荐加在 **Variables** 里；也可以加在 **Secrets** 里，workflow 两个都认
   - nuget.org 登录后点右上角用户名，个人页地址 `https://www.nuget.org/profiles/<用户名>`，尖括号里就是
3. 推 tag：

```bash
git tag v1.0.0
git push origin v1.0.0
```

workflow 会打包 `PlugBotSharp.Api` 和 `PlugBotSharp.MetaGen`，版本取 tag 去掉开头的 `v`。

Fork 仓库发布时，把策略里的 owner / repository 改成自己的。API key 仍可用于手动发布，但不推荐长期保存。

## 运行要求

- Windows 10 / 11、Windows Server，或常见 Linux 发行版
- [.NET 10 运行时](https://dotnet.microsoft.com/download)
- 面板默认占用 **10000** 端口，组件接口默认 **10001**，都可以改或关闭

## 快速开始

### 1. 启动

从发布页下载发布包，或按文末说明自行构建。解压后直接运行：

```bash
# Windows
PlugBotSharp.exe

# Linux / 命令行
dotnet PlugBotSharp.dll
# 或者
PlugBotSharp
```

从源码构建见文末「开发者文档」。

### 2. 打开面板

浏览器访问 <http://127.0.0.1:10000>。组件注册的接口在另一个端口（默认 `10001`），面板和接口是两个独立的 http 服务器。

第一次启动会让你创建管理员账户，**只能在这里创建这一个**，之后再加账户要到面板里操作。

> 面板只监听本机 `127.0.0.1`，不对外网开放。要从别的机器访问，用 SSH 隧道或反向代理，不要直接把端口暴露出去。

### 3. 装组件

在「组件」页上传组件 zip（也可以填本机 zip 路径），然后：

1. 「组件」页里**加载**组件，需要启用的话点**启用**
2. 代理组件启用后，去「实例」页**创建实例**
3. 点实例的**设置**进入设置页，填 Token、Url、AppId 这些参数，保存后自动重载生效

### 4. 开始用

实例启用后，机器人在平台上收到消息就会交给插件处理，插件的回复再发回平台。

可以先在「调试」页的聊天窗口里发一条消息试试：它会走和真实平台一样的分发流程，但不发到平台，适合确认插件是否装好。

## 各平台要填什么

| 平台 | 必填 | 说明 |
| --- | --- | --- |
| QQ | `AppId`、`AppSecret` | 机器人开放平台的凭证；收消息方式选 `WebHook`（填回调地址）、`WebHost`（自建 HTTP，要证书）或 `WebSocket`（连官方网关，不用回调地址） |
| OneBot | `Url` | 填 OneBot 实现的 ws / http 地址，按需选 `Transport`、`Role`、`Token` |
| KOOK | `Token` | KOOK 开发者后台的机器人 Token |
| Discord | `Token`、`Intents` | Bot Token；默认订阅频道、私信和消息内容，要成员事件得在后台开 `GUILD_MEMBERS` 再调整 `Intents` |
| gsuid_core | `Url`、`BotId` | 填 gsuid_core 的地址和连接用的 bot id |
| GitHub | `Secret`、`Token` | 仓库 webhook 里填 `{面板地址}/api/githubproxy/{实例uuid}` 和同一个 Secret；`Token` 用于自动回评论 |

每个实例的具体参数在面板里都有说明，鼠标停在配置项上能看到。

## 管理面板

| 页签 | 能做什么 |
| --- | --- |
| 概览 | 运行时长、组件 / 实例数量、实时状态卡片、按对象分组的自定义状态 |
| 组件 | 安装 zip、加载、卸载、启用、禁用、重载、删除、改组件配置 |
| 实例 | 创建实例、加载、启用、禁用、重载、删除、改实例配置 |
| 消息 | 收到和发出的消息记录，可按方向、组件、关键字、时间段筛选，点开看完整内容 |
| 调试 | 聊天窗口：模拟一条消息分发给插件，同步 / 异步回复按气泡显示，图片可预览，不会发到真实平台 |
| 账户 | 添加账户、改密码、删除账户、查看 / 撤销登录会话 |

## 配置

程序目录下的 `Config.json`：

```json
{
  "Port": 10000,
  "ApiPort": 10001,
  "Certificate": "",
  "CertificatePassword": "",
  "CertificateKey": "",
  "CertificateReloadSeconds": 3600,
  "StateSaveInterval": 2000,
  "MessageHistory": true,
  "MessageRetentionDays": 7
}
```

| 字段 | 说明 |
| --- | --- |
| `Port` | 面板端口，默认 `10000`，`0` 表示不启动面板 |
| `ApiPort` | 组件接口端口，默认 `10001`，`0` 表示不启动组件接口服务器 |
| `Certificate` | 证书名或证书路径（pfx / pem），填了就走 https |
| `CertificatePassword` | pfx 密码 |
| `CertificateKey` | pem 的私钥路径，不填时找证书同目录的 `privkey.pem` |
| `CertificateReloadSeconds` | 多久检查一次证书更新（秒），默认 3600，`0` 表示只在启动时加载 |
| `StateSaveInterval` | 组件状态自动落盘的间隔（毫秒），最小 1000 |
| `MessageHistory` | 是否把收到和发出的消息记到本地消息库，默认开 |
| `MessageRetentionDays` | 消息保留天数，默认 7，过期的每小时清一次；`0` 表示永久保留 |

想给面板和组件接口开 https：把 IIS 导出的 pfx 放进 `Certs` 目录，在 `Certs/Certs.json` 里登记名字、文件名和密码，然后 `Certificate` 填这个名字；也可以直接填 pfx 路径。

证书**支持热更新**：每 `CertificateReloadSeconds` 秒检查一次文件内容，发现变了就重新加载，不用重启。所以 certbot、acme.sh、云厂商自动续期这类工具把新证书写到同一个路径就行。

用 Let's Encrypt 的 pem 文件时这样填：

```json
{
  "Certificate": "/etc/letsencrypt/live/example.com/fullchain.pem",
  "CertificateKey": "/etc/letsencrypt/live/example.com/privkey.pem",
  "CertificateReloadSeconds": 3600
}
```

不填 `CertificateKey` 时会在 `fullchain.pem` 同目录找 `privkey.pem` 或 `key.pem`。证书快到期（7 天内）日志里会提醒。

## 目录里都有什么

```
Config.json                 面板 / 组件接口端口和证书
Components/{组件id}/         装好的组件（Meta.json + dll）
Instances/{uuid}/           实例定义和实例配置
Configs/                    账户、会话、组件开关、各组件自己的配置
Certs/                      证书
Logs/yyyy-MM-dd.log         日志
Messages.db                 本地消息库（收到 / 发出的消息，面板「消息」页可查）
Nugets/                     组件运行时自动补全的 NuGet 包
```

**备份**：需要迁移或备份时，复制整个程序目录即可，重点是 `Components`、`Instances`、`Configs`、`Certs` 四个目录。

## 控制台指令

进程窗口里可以直接输命令：

| 指令 | 作用 |
| --- | --- |
| `help` / `?` | 帮助 |
| `status` / `st` | 版本、运行时长、面板和组件接口地址、组件 / 实例数量 |
| `components [plugin / proxy / lib]` | 列出组件 |
| `instances` | 列出实例 |
| `load <id>` / `unload <id>` | 加载 / 卸载组件 |
| `enable <id>` / `disable <id>` | 启用 / 禁用组件 |
| `clear` / `cls` | 清屏 |
| `stop` / `exit` / `quit` | 停止并退出 |

作为服务运行、没有标准输入时，控制台线程会自动退出，不影响机器人运行。

## 常见问题

**面板打不开**

- 端口被占用：换 `Config.json` 里的 `Port`，或先停掉占用 10000 的进程
- 只监听 `127.0.0.1`：从别的机器访问要建隧道或反向代理
- 看 `Logs` 里当天的日志，启动失败一般有明确原因

**忘记密码**

账户无法找回。停掉程序，删除 `Configs/Accounts.json`（会清空所有账户），重新启动后可以再创建一次初始管理员，之后重新添加账户。

**组件装不上 / 加载失败**

- zip 里必须有一份 `Meta.json`，声明的 dll 名字要和文件一致
- 依赖的运行库没装、版本不够时，面板会提示缺哪个组件
- 组件和自己编译时的 .NET 版本要一致

**机器人不回复**

- 实例是否已**启用**，凭证 / Token 是否填对
- 平台侧是否把消息推到了正确地址（QQ 看回调地址和签名，OneBot 看 ws 连接，Discord 看 Intents）
- QQ 群聊只能被动回复，同一条消息最多回 5 次，超了就不会再发；回复进群这类事件带的是 `event_id`，同样是被动回复
- 到「调试」页模拟一条消息，先确认插件本身有回复

**日志在哪**

`Logs/yyyy-MM-dd.log`，面板和控制台输出的内容都会写进去。

## 许可

| 部分 | 协议 |
| --- | --- |
| 启动器、核心、面板、测试 | AGPL-3.0-or-later（[LICENSE](LICENSE)） |
| 组件 API（`PlugBotSharp.Api`）和构建工具（`PlugBotSharp.MetaGen`） | MIT（[LICENSE-MIT](LICENSE-MIT)） |
| 各平台运行库和代理、示例插件 / 运行库 / 代理 | Apache-2.0（[LICENSE-APACHE-2.0](LICENSE-APACHE-2.0)）/ MIT |

基于 `PlugBotSharp.Api` 开发的插件可以自由选择协议；修改宿主并分发时需要按 AGPL 公开修改后的源码。

## 开发者文档

想自己写插件、代理或运行库，从 [docs/README.md](docs/README.md) 开始：

- [代理与消息模型](docs/reference/proxy.md)
- [消息与插件](docs/reference/plugin.md)
- [组件清单与打包](docs/reference/package.md)
- [接口与 API](docs/reference/api.md)
- [运行与构建](docs/reference/runtime.md)

构建和运行（需要 .NET 10 SDK），构建完成后各组件工程会在 `bin/<配置>/net10.0/` 下生成 `.zip`，可以直接上传到面板：

```bash
dotnet build PlugBotSharp.slnx
dotnet run --project PlugBotSharp
```