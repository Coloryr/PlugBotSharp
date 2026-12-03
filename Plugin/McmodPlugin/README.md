# McmodPlugin（MC百科模组搜索）

在聊天里搜 MC百科（mcmod.cn）的模组，回名称、作者和条目链接。数据来自 `https://api.coloryr.com/findmod`：

```http
POST https://api.coloryr.com/findmod
Content-Type: application/json

{ "type": 2, "ids": ["jei", "0", "", "", "0"] }
```

`ids` 依次是：关键词、页码（从 0 开始）、空、游戏版本、加载器编号（0 任意 / 1 Forge / 2 Fabric / 3 Quilt / 4 NeoForge）。每条结果按 `mcmod_id` 拼出 `https://www.mcmod.cn/class/{id}.html`。

## 功能

- `/mcmod <关键词> [页码]` 搜索，结果带 mcmod.cn 链接
- 支持中文命令头 `/模组`、`/mc百科`
- 可以按游戏版本、加载器筛选，也可以选择是否包含整合包
- 接口一页 20 条，一次只回前 N 条，带「下一页」提示
- 相同搜索会缓存一段时间，避免反复打接口
- 同一个人有搜索冷却，防止刷屏
- 可以选文本或 markdown 回复

## 安装

```bash
dotnet build Plugin/McmodPlugin/McmodPlugin.csproj
```

把 `bin/Debug/net10.0/McmodPlugin.zip` 传到面板，「组件」页加载、启用即可。没有组件依赖，也不带 NuGet 包。

## 命令

默认命令头：`/mcmod`、`/模组`、`/mc百科`，可以在设置里改。

| 命令 | 说明 |
| --- | --- |
| `/mcmod jei` | 搜「jei」，回第 1 页 |
| `/mcmod 机械动力 2` | 搜「机械动力」，回第 2 页 |
| `/mcmod` | 用法和当前筛选 |
| `/模组 jei` | 中文命令头，效果一样 |

- 页码从 1 开始，接口内部会转成 0 开始；页码范围 1 - 100
- 关键词最后一个单独的整数会当成页码，比如 `/mcmod 机械动力 2`
- 关键词里可以带空格，比如 `/mcmod 1.20.1 创造`；只有最后一个是纯数字时才当页码
- 关键词最多 60 个字

## 配置

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Heads` | `/mcmod`、`/模组`、`/mc百科` | 命令头，一行一个 |
| `Help` | 内置用法 | 帮助信息：只发 `/mcmod` 或参数不对时回这段；默认已填好内置文案，支持 {head} {version} {loader} {packs} |
| `UseMarkdown` | 关 | 用 `MarkdownMessage` 发回复；平台不支持就保持关闭 |
| `MaxResults` | `8` | 一次最多回几条，1 - 20 |
| `GameVersion` | 空 | 只搜这个游戏版本，空表示不限，例如 `1.20.1` |
| `Loader` | `any` | `any` / `forge` / `fabric` / `quilt` / `neoforge` |
| `IncludeModPacks` | 关 | 把整合包也列出来；默认只列模组 |
| `ShowAuthor` | 开 | 显示作者，作者超过 32 个字会截断 |
| `CooldownSeconds` | `5` | 同一个人两次搜索之间的冷却，`0` 不限制 |
| `CacheSeconds` | `300` | 相同关键词的缓存时间，`0` 表示每次都请求接口 |
| `TimeoutMs` | `10000` | 接口超时，1000 - 30000 毫秒 |
| `ApiUrl` | `https://api.coloryr.com/findmod` | 搜索接口，一般不用改；换镜像或本地测试时才改 |

保存配置后自动重载，缓存会清空。

## 回复长什么样

```text
MC百科「jei」：共 104 条 · 第 1 页

1. JEI物品管理器（mezz,CFGrafanaStats）
   https://www.mcmod.cn/class/459.html
2. JEI Addons（mezz）
   https://www.mcmod.cn/class/460.html
...
… 本页还有 12 条，可以翻页或者把 MaxResults 调大
下一页：/mcmod jei 2
```

- 没结果时回「没有找到相关模组」，并提示换关键词或检查筛选
- 接口出错时回「搜索失败：…」，异常写进日志
- 打开 `UseMarkdown` 后，名称会变成 `[名称](链接)` 的 markdown 链接
- 选中 `IncludeModPacks` 时，整合包会带 `[整合包]` 前缀
- 页面到底时不会再给「下一页」提示

## 面板状态

| 状态 | 类型 | 说明 |
| --- | --- | --- |
| `queries` | 单值 | 累计搜索次数 |
| `failures` | 单值 | 接口失败次数 |
| `last_keyword` | 单值 | 最近一次搜索的关键词 |
| `last_count` | 单值 | 最近一次命中的总数 |
| `keywords` | 键值 | 各关键词被搜索的次数 |

## 目录

```text
McmodPlugin.csproj   工程，引用 PlugBotSharp.Api 和打包工具
Meta.cs              组件清单（id = mcmod，无依赖）
McmodConfig.cs       配置项、加载器编号、命令头
McmodCommand.cs      命令解析、消息摊文本
McmodClient.cs       findmod 请求和响应解析
McmodFormatter.cs    搜索结果和帮助文本
PluginMain.cs        插件本体：订阅、冷却、缓存、回复
README.md            本文件
```

## 开发

```bash
dotnet build Plugin/McmodPlugin/McmodPlugin.csproj
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~McmodPluginTests"
```

测试覆盖命令解析、请求体、响应解析、整合包过滤、总数兜底、业务码 / HTTP / JSON / 地址错误、文本和 markdown 格式化、插件端到端、筛选参数、分页、帮助、空结果、错误、缓存、冷却、禁用和面板状态声明。

## 注意

- 结果只给 MC百科链接；CurseForge / Modrinth 的信息接口里也有，但没有显示
- 接口一页固定 20 条，插件不能一次拿更多；用页码翻页
- 作者名来自 `mcmod_author`，接口没给时就不显示
- 搜索结果按接口返回的顺序显示，没有额外排序
- 这个接口是第三方服务（api.coloryr.com），不可用时会回「搜索失败」，不影响机器人其它功能
