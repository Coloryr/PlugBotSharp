# GitHubCardPlugin（GitHub 仓库卡片）

发一个仓库名或 GitHub 链接，插件拉 GitHub 接口、拼 HTML，用 WebView2 渲染成 PNG 发回来。

默认只出**仓库卡片**；发用户名出**用户卡片**；再发一条 `/gh readme` 单独出一张 **README 图**，都是分开的图。

![仓库卡片](docs/sample-card.png)

![用户卡片](docs/sample-user.png)

![README](docs/sample-readme.png)

仓库卡片包含头像、名称、描述、Star / Fork / Issue / Watcher、语言、协议、默认分支、大小、更新时间和 topics。用户卡片包含头像、显示名、`@login`、简介、Followers / Following / Repos / Gists、公司、位置、主页、Twitter、加入时间和 Hireable 标记。README 图支持标题、列表、代码块、表格、图片等 GitHub 样式，不是整页 GitHub 网页截图。

## 功能

- `/gh owner/repo` 出仓库卡片
- `/gh 用户名` 或 `/gh user 用户名` 出用户卡片
- `/gh readme [owner/repo]` 单独出 README 图；不带仓库时用这个人最近查过的仓库
- 命令里可以写 `dark` / `light` 临时覆盖默认主题，比如 `/gh light owner/repo`
- 查询时先回一句「正在查询中…」，图片渲染好后再发图片；缓存直接命中时只发图片
- `qqproxy` 群聊 / 单聊里，图片内嵌进同一条 markdown，底部挂「打开仓库 / 查看 README / 打开主页」网址按钮，不再拆成两条消息
- WebView2 跑 HTML 再截图，深色 / 浅色两套主题
- README 太长可以限制高度并在底部提示
- 「渲染内容」面板可以勾选卡片上要显示哪些字段，并直接预览仓库 / 用户两张图
- 查询时先回一句「正在查询中…」，拿到图片后再发图；缓存命中时不发
- 头像、topics、描述、宽度、最大高度都能配置
- 匿名 GitHub 接口每小时 60 次，填 Token 可以提额度
- 同一仓库的图片会缓存一段时间，重复查询不再打接口和渲染
- 渲染在专用 STA 线程做，第一次会等 WebView2 初始化，之后很快

## 运行要求

- **Windows 10 / 11 / Windows Server**
- **Microsoft Edge WebView2 Runtime**（Win10/11 一般自带；没有的话从微软官网装「WebView2 Runtime」）
- 组件依赖 `Microsoft.Web.WebView2`，宿主会在装组件时自动下载；`Microsoft.Web.WebView2.Core.dll` 从 NuGet 包加载，组件 zip 只带插件本体
- 组件还依赖 `qqlib`（QQ 键盘模型），用于 qqproxy 的网址按钮；装 QQ 代理时一般已经有了

WebView2 的浏览器进程需要桌面会话；跑在 Session 0 的服务里可能初始化失败，这种情况要先确认运行账户和桌面环境。

## 安装

```bash
dotnet build Plugin/GitHubCardPlugin/GitHubCardPlugin.csproj
```

把 `bin/Debug/net10.0/GitHubCardPlugin.zip` 传到面板，「组件」页加载、启用即可。第一次渲染会创建 `Configs/githubcard/webview2` 用户数据目录，属正常现象。

## 命令

默认命令头：`/gh`、`/github`、`/仓库`，可以在设置里改。

| 命令 | 说明 |
| --- | --- |
| `/gh torvalds/linux` | 渲染仓库卡片 |
| `/gh readme torvalds/linux` | 单独渲染 README |
| `/gh readme` | 用这个人最近查询的仓库渲染 README |
| `/gh torvalds` | 渲染用户卡片 |
| `/gh user torvalds` | 渲染用户卡片（显式写法） |
| `/gh torvalds light` | 浅色用户卡片 |
| `/gh torvalds/linux light` | 用浅色主题渲染卡片 |
| `/gh readme torvalds/linux dark` | 用深色主题渲染 README |
| `/gh https://github.com/ppy/osu` | 直接贴 GitHub 链接 |
| `/gh git@github.com:owner/repo.git` | 也认 git 地址 |
| `/gh` | 用法 |

链接后面带 `/issues/1`、`/tree/main` 之类的路径也没关系，只取前两段 `owner/repo`。

带 `/` 的当仓库，不带 `/` 的当用户名；也可以用 `user` 明确指定是用户，用 `@用户名` 也可以。

`dark` / `light` 写在指令**最后**，例如：

```text
/gh owner/repo dark
/gh owner/repo light
/gh readme owner/repo dark
/gh owner/repo readme light
/gh readme dark
/gh user octocat light
```

写在前面（`/gh dark owner/repo`）会提示「主题写在指令最后面」。

命令里的主题只影响这一条消息，不会改设置里的默认主题。

### qqproxy 的网址按钮

检测到代理是 `qqproxy`、并且会话是群聊 / 单聊时，回复是一条 markdown 消息：图片内嵌在正文里，底部挂一个网址按钮，不再是「图片 + 文字」两条。

| 查询 | 按钮文字 | 链接 |
| --- | --- | --- |
| 仓库卡片 | 打开仓库 | `https://github.com/owner/repo` |
| README | 查看 README | `https://github.com/owner/repo#readme` |
| 用户卡片 | 打开主页 | `https://github.com/login` |

其它代理（OneBot、KOOK、Discord 等）和 QQ 频道只发图片，不带按钮；不想带按钮就把 `QQUrlButton` 关掉。

图片内嵌走 QQ 的 Markdown 素材接口：先上传拿 `qqbot-media://` 引用，消息里引用的就是这个地址，所以**不能发完就删**。这层缓存由 `qqproxy` 管：引用按 MD5 记在实例目录的 `media.json`，同一张图复用；超过 80 张删最旧的，平台报满 100 张时先拉素材库清理再重试。合并是 `qqlib` / `qqproxy` 做的，两边都要更新到带内嵌图片的版本；旧代理会退回「图片 + 按钮」两条。

## 渲染内容与预览

组件设置页的「渲染内容」标签里，仓库卡片和用户卡片各有一组复选框：

| 仓库卡片 | 用户卡片 |
| --- | --- |
| 描述、Star、Fork、Issue、Watcher、语言、协议、默认分支、大小、更新时间、底部链接 | 简介、Followers、Following、公开仓库数、Gist、公司、位置、主页、Twitter、加入时间、Hireable、底部链接 |

- 点「预览」会用内置示例数据渲染仓库 / 用户两张图，不请求 GitHub
- 预览使用当前保存的主题和宽度；勾选改完点「保存」才会写进配置
- 头像和 topics 仍在「配置」页的 `ShowAvatar` / `ShowTopics` 控制
- 字段存在 `Config.json` 的 `repoFields` / `userFields` 里，换配置后图片缓存会清空
- 面板顶部有「清理缓存」按钮（会先确认），清空内存缓存并删掉 `images` 目录里已渲染的 PNG，下次查询重新渲染

## 配置

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Heads` | `/gh`、`/github`、`/仓库` | 命令头，一行一个 |
| `Token` | 空 | GitHub Token，公开仓库可以不填；填了能提高接口额度 |
| `Help` | 内置用法 | 帮助信息：只发 `/gh` 或参数不对时回这段；默认已填好内置文案，直接改就行 |
| `Width` | `900` | 图片宽度（600 - 1400） |
| `Theme` | `dark` | 默认主题：`dark` 深色 / `light` 浅色；命令里写 `dark` / `light` 可临时覆盖 |
| `ShowAvatar` | 开 | 显示拥有者头像；拉不到时用首字母渐变头像 |
| `ShowTopics` | 开 | 显示 topics 标签，最多 6 个 |
| `QQUrlButton` | 开 | qqproxy 时把图片内嵌进 markdown，底部挂网址按钮；关掉就只发图片 |
| `ShowProgress` | 开 | 查询时先回「正在查询中…」；缓存命中或关掉时不发 |
| `CooldownSeconds` | `10` | 同一个人两次查询的冷却，`0` 不限制 |
| `CacheSeconds` | `300` | 图片缓存时间，`0` 表示每次都重新拉取和渲染 |
| `TimeoutMs` | `10000` | GitHub 接口超时 |
| `RenderTimeoutMs` | `30000` | WebView2 渲染超时；第一次要等浏览器初始化和 README 图片 |
| `MaxHeight` | `3200` | 单张图片最大高度，超出截断 |
| `ReadmeMaxHeight` | `2400` | README 图最多显示多高，`0` 表示不单独限制；太长时底部会提示 |
| `MaxDescriptionLength` | `240` | 描述最多保留几个字，`0` 不截断 |

`Help` 里可以写 `{head}`（第一个命令头）、`{theme}`（深色 / 浅色）、`{width}`（图片宽度），发出去时会替换成当前设置。比如：

```text
有问题找 @管理员
{head} <owner/repo> [dark|light]    仓库卡片
{head} <用户名> [dark|light]        用户卡片
```

保存配置后会自动重载，旧图片缓存清空。

## 实现

1. **仓库卡片**：`GitHubRepoClient` 请求 `https://api.github.com/repos/{owner}/{repo}`，取仓库信息和 `owner.avatar_url`；头像走 `avatars.githubusercontent.com`，限制大小后嵌成 data URI
2. **用户卡片**：请求 `https://api.github.com/users/{login}`，取显示名、简介、公司、位置、主页、Twitter 和各项计数，`BuildUser` 拼用户卡片
3. `GitHubCardHtml` 拼一张卡片 HTML，`WebView2HtmlRenderer` 在专用 STA 线程创建屏幕外窗口，`NavigateToString` 后按 `#root` 高度调整视口，`CapturePreviewAsync` 截 PNG
4. **README 命令**：仓库再请求 `/repos/{owner}/{repo}/readme`，用 `Accept: application/vnd.github.html+json` 让 GitHub 直接返回渲染好的 README HTML；没有 README 就回一句提示，不出图
5. `BuildReadme` 拼一张单独的 README HTML（顶部带仓库名和链接）；README 里的相对图片地址会先按默认分支补成 raw 地址，再由插件并发下载转成 data URI 内嵌，渲染时不用等网络（单张最大 1.5MB、最多 12 张、总预算约 1.1MB）
6. 图片分别按 `card` / `user` / `readme` 缓存，缓存键里带实际主题；PNG 写到 `Configs/githubcard/images`，用 `ImageFileMessage` 发出去，一小时前的图和超过 100 张的旧图会自动清理
7. qqproxy 群聊 / 单聊且 `QQUrlButton` 打开时，把 PNG 传到 `/v2/media-images` 换 `qqbot-media://` 引用，写进 markdown 正文，按钮（`JumpHttp`）挂同一条消息；引用记到实例目录的 `media.json`，按 MD5 复用，超过 80 张删最旧的
8. 「渲染内容」面板通过 `IPanelView` 的 `panelAction` 读 / 存字段，预览走同一套 WebView2 渲染器，返回 data URI 给面板显示
7. `/gh readme` 不带仓库时，用这个人最近一次查询的仓库；每个发送者单独记

渲染线程自己跑消息循环，不占宿主主线程；WebView2 初始化、导航、截图都是异步的，插件用 `SubscribeMessage` 长任务版回复。README 里的远端图片最多等 2 秒，加载不到会保留加载失败的占位，不阻塞发图。

## 目录

```text
GitHubCardPlugin.csproj   工程，引用 PlugBotSharp.Api 和 WebView2 Core
Meta.cs                   组件清单（id = githubcard，依赖 Microsoft.Web.WebView2）
GitHubCardConfig.cs       配置项、渲染字段
GitHubCardFields.cs       可开关字段目录
GitHubCardPanels.cs       「渲染内容」面板和预览
GitHubCardPreview.cs      预览用的示例仓库 / 用户
GitHubCardCommand.cs      仓库 / 用户解析、命令解析、消息摊文本
GitHubRepoClient.cs       GitHub 仓库接口、README 和头像
GitHubCardHtml.cs         HTML 卡片
WebView2HtmlRenderer.cs   WebView2 屏幕外渲染
PluginMain.cs             插件本体：缓存、冷却、渲染、发图
README.md                 本文件
docs/sample-card.png      仓库卡片示例
docs/sample-user.png      用户卡片示例
docs/sample-readme.png    README 图示例
```

## 开发

```bash
dotnet build Plugin/GitHubCardPlugin/GitHubCardPlugin.csproj
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~GitHubCardPluginTests"
```

单元测试用假 GitHub 客户端和假渲染器覆盖仓库 / 用户解析、命令和主题、接口解析、错误映射、HTML 转义 / 主题 / 字段开关 / README 高度限制、卡片和 README 分开渲染、最近仓库、缓存、QQ 按钮、字段面板的读取 / 保存 / 预览、禁用和配置落盘。WebView2 渲染本身需要真实浏览器，不在单测里跑，构建后用真实仓库（卡片 + README 两张图）、面板预览和群里「图片 + 按钮是不是一条消息」手工验证。

## 注意

- 只支持 Windows；其他平台会在渲染时回「图片渲染只支持 Windows（WebView2）」
- 默认只渲染仓库卡片；`/gh readme` 才单独渲染 README，两张图不拼在一起
- README 超过 `ReadmeMaxHeight` 会截断并在底部提示，超过 800KB 的 README 会跳过
- 仓库卡片只打仓库接口（+ 头像），用户卡片只打用户接口（+ 头像），README 查询打仓库 + README 两个接口；匿名限流 60 次/小时，常用建议配 `Token`
- 开着 `ShowProgress` 时，qqproxy 一条查询会先收到「正在查询中…」，再收到一条内嵌图片、底部带网址按钮的 markdown
- 用户查询只渲染资料卡片，不查用户的 profile README（`用户名/用户名` 仓库）
- 同一仓库的 dark / light 会分开缓存，切换主题不会复用另一套图
- README 里的图片是远端地址，加载失败会显示占位；最多等 2 秒，不阻塞整张图
- 头像拉取失败不影响卡片，会用首字母渐变头像
- 图片文件在 `Configs/githubcard/images`，一小时后自动清理；要长期保存请自己复制
- WebView2 用户数据目录 `Configs/githubcard/webview2` 不要删，删了下次会重新初始化
