# SystemInfoPlugin（系统信息插件）

查系统信息和运行状态：CPU、内存、磁盘、网络、进程、宿主编组，一条命令看全，也能只看某一块。回复内容全部是模板，模板里的变量可以改成任意样子，还能加自定义变量。

## 功能

- `/sysinfo` 一次回完整报告，`/sysinfo cpu` / `mem` / `disk` / `net` / `os` / `bot` 只看一块
- **开机时间**（`boot_time`）和已运行时长（`uptime`）分开显示
- 回复模板、命令头、冷却、缓存、列表条数都能在面板改
- 模板有单独的「回复模板」标签，7 个多行文本框，长模板不用挤在一行里改
- 每个子命令可以单独设权限：所有人 / 管理员 / 指定用户 / 关闭
- 模板用 `{变量}` 取值，数字支持 `{cpu_usage:0.0}` 这种格式
- 「Variables」里可以加自定义变量，和内置变量一起用，同名会覆盖内置值
- CPU 使用率和网速由后台每 2 秒采样，查询消息不会被阻塞
- 面板状态里能看到查询次数、CPU / 内存 / 磁盘使用率和各主题次数

## 界面

回复模板在单独的标签里，用多行文本框编辑，长模板不用挤在一行：

![回复模板](docs/panel-templates.png)

子命令权限每个主题一行，可以选所有人 / 管理员 / 指定用户 / 关闭：

![子命令权限](docs/panel-access.png)

## 安装

```bash
dotnet build Plugin/SystemInfoPlugin/SystemInfoPlugin.csproj
```

把 `bin/Debug/net10.0/SystemInfoPlugin.zip` 传到面板，「组件」页加载、启用即可。没有组件依赖，也不带 NuGet 包。

## 命令

默认命令头是 `/sysinfo`、`/sys`、`/系统信息`、`/系统状态`，可以在设置的「Heads」里改。

| 命令 | 回复 |
| --- | --- |
| `/sysinfo` | 完整报告（模板 `Template`） |
| `/sysinfo cpu` | CPU、核心数、使用率、负载（`CpuTemplate`） |
| `/sysinfo mem` | 内存、可用、交换分区（`MemTemplate`） |
| `/sysinfo disk` | 磁盘总量和每个盘（`DiskTemplate`） |
| `/sysinfo net` | 上下行速度、累计流量、地址、网卡（`NetTemplate`） |
| `/sysinfo os` | 系统版本、架构、用户、开机时间、运行时长、时区（`OsTemplate`） |
| `/sysinfo bot` | 进程内存 / 线程 / 运行时长、GC、组件和实例数（`BotTemplate`） |
| `/sysinfo help` | 用法和全部模板变量 |

主题还有中文别名：`全部`、`状态`、`信息`、`处理器`、`性能`、`内存`、`磁盘`、`硬盘`、`空间`、`网络`、`网卡`、`系统`、`进程`、`运行`、`宿主`、`帮助`；`all`、`status`、`process` 这些英文也认。

## 配置

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Heads` | `/sysinfo`、`/sys`、`/系统信息`、`/系统状态` | 命令头，一行一个 |
| `UseMarkdown` | 关 | 用 `MarkdownMessage` 发回复；平台不支持就保持关闭 |
| `CooldownSeconds` | `3` | 同一个人两次查询之间的冷却，`0` 不限制 |
| `CacheSeconds` | `3` | 采集结果缓存时间；CPU / 网速由后台采样，不受影响 |
| `TopCount` | `5` | 磁盘列表、网卡列表最多显示几行 |
| `Variables` | 空 | 自定义变量，键是模板变量名，值会覆盖同名内置变量 |

7 个模板（`Template`、`CpuTemplate`、`MemTemplate`、`DiskTemplate`、`NetTemplate`、`OsTemplate`、`BotTemplate`）不在配置页的短输入框里改，统一放在组件设置页的「回复模板」标签里，用多行文本框编辑；模板留空会退回默认值。

## 子命令权限

组件设置页的「子命令权限」标签里，7 个子命令各一行：

| 主题 | 对应命令 |
| --- | --- |
| 完整报告 | `/sysinfo` |
| CPU | `/sysinfo cpu` |
| 内存 | `/sysinfo mem` |
| 磁盘 | `/sysinfo disk` |
| 网络 | `/sysinfo net` |
| 系统 | `/sysinfo os` |
| 进程 / 宿主 | `/sysinfo bot` |

每个主题可以选：

- `所有人`：默认，谁都能用
- `管理员`：只有「管理员」名单里的发送者能用
- `指定用户`：只有这一行填的发送者 id 能用（逗号或空格分隔）
- `关闭`：这个主题不可用，回复一句「这个主题已关闭」

「管理员」和「指定用户」填的是**发送者 id**：QQ 的 openid、OneBot 的 user_id。发一条 `/sysinfo help`，回复末尾会显示「你的 id：…」，复制过来填即可。

没权限时回复「没有权限使用这个主题」；`help` 和参数错误提示不受权限影响。

示例：完整报告所有人可用，CPU 只给管理员，内存只给 `user1`、`user2`，系统信息关闭：

```text
管理员：admin-openid
完整报告：所有人
CPU：管理员
内存：指定用户  user1, user2
系统：关闭
```

## 模板语法

| 写法 | 结果 |
| --- | --- |
| `{machine}` | 变量值 |
| `{cpu_usage:0.0}` | 数字按格式输出，比如 `12.3` |
| `{{machine}}` | 输出字面量 `{machine}`，不是变量 |
| `{没定义的名字}` | 原样保留，方便发现写错的变量名 |

- 数字变量（`*_percent`、`*_speed` 等）适合自己加格式；`*_text` 是已经带单位的显示文本
- 变量值统一按固定区域性格式化，小数点是 `.`，不会因为系统语言变成逗号
- 「Variables」里的自定义变量优先级最高，比如把 `machine` 改成 `家里的小主机`，所有模板里都会跟着变

### 变量

| 分类 | 变量 |
| --- | --- |
| 系统 / 开机时间 | `os`、`os_version`、`os_arch`、`machine`、`user`、`now`、`date`、`time`、`timezone`、`boot_time`、`uptime`、`uptime_days`、`uptime_hours`、`uptime_minutes`、`dotnet`、`dotnet_version`、`culture` |
| CPU | `cpu_name`、`cpu_count`、`cpu_usage`、`cpu_usage_text`、`load1`、`load5`、`load15`、`load_text` |
| 内存 | `mem_total`、`mem_used`、`mem_free`、`mem_percent` 和对应的 `*_text`；`swap_total`、`swap_used`、`swap_percent` 和对应的 `*_text` |
| 磁盘 | `disk_count`、`disk_total`、`disk_used`、`disk_free`、`disk_percent` 和对应的 `*_text`、`disk_list` |
| 网络 | `net_tx_total`、`net_rx_total`、`net_tx_speed`、`net_rx_speed` 和对应的 `*_text`、`net_ip`、`net_if_list` |
| 进程 / 宿主 | `process_name`、`process_id`、`process_mem`、`process_mem_text`、`process_threads`、`process_start`、`process_uptime`、`process_uptime_text`、`plugin_uptime_text`、`gc_heap`、`gc_heap_text`、`gc_gen0`、`gc_gen1`、`gc_gen2`、`bot_version`、`bot_components`、`bot_enabled_components`、`bot_instances`、`bot_enabled_instances` |
| 状态 | `health`、`health_level`、`health_percent`、`health_text` |

- `boot_time` 是开机那一刻的时间，`uptime` 是已经运行了多久
- `health` 取 CPU / 内存 / 磁盘里最紧张的一项：低于 80% 是「正常」，80% 到 95% 是「繁忙」，95% 以上是「告警」
- `cpu_usage`、`net_*_speed` 需要两次采样，刚启用的一两秒内可能显示「未知」或 0，之后恢复正常

## 改回复的例子

在「回复模板」标签里把「完整报告」改成：

```text
{health} · {machine}
开机 {boot_time}，已运行 {uptime}
CPU {cpu_usage_text} · 内存 {mem_percent_text} · 磁盘 {disk_percent_text}
管理员：{owner}
```

在「Variables」里加一行 `owner = 管理员`，保存后 `/sysinfo` 就会带上自定义内容。

## 面板状态

| 状态 | 类型 | 说明 |
| --- | --- | --- |
| `queries` | 单值 | 累计回复的查询次数 |
| `cpu` / `memory` / `disk` | 单值 | 最近一次采集的使用率（%） |
| `topics` | 键值 | 各主题被查询的次数 |

## 目录

```text
SystemInfoPlugin.csproj  工程，引用 PlugBotSharp.Api 和打包工具
Meta.cs                  组件清单（id = sysinfo，无依赖）
SysInfoConfig.cs         配置、默认模板、子命令权限
SysInfoTopics.cs         子命令主题目录和权限值
SysInfoCommand.cs        命令 / 主题解析、消息摊文本
SysInfoTemplate.cs       模板渲染
SysInfoPanels.cs         「回复模板」和「子命令权限」两个面板
SysInfoHelp.cs           帮助文本和变量分组
SysInfoMetrics.cs        平台数据读取（Windows / Linux / macOS）
SysInfoSampler.cs        后台 CPU / 网速采样
SysInfoCollector.cs      把采样结果摊成变量表
PluginMain.cs            插件本体：订阅、冷却、缓存、回复
README.md                本文件
```

## 开发

```bash
dotnet build Plugin/SystemInfoPlugin/SystemInfoPlugin.csproj
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~SystemInfoPluginTests"
```

测试覆盖命令解析、模板渲染 / 转义 / 数字格式、全部文档变量都能采到、完整报告、主题模板、自定义变量覆盖、自定义命令头、帮助和发送者 id、markdown、冷却、禁用静默、配置落盘、子命令权限、两个面板的读取 / 保存 / 校验，以及面板状态声明。

## 注意

- 磁盘只统计固定盘（Windows 的 `Fixed` 盘符 / Linux 的本地挂载点），不统计光驱、可移动盘和伪文件系统
- 网卡只统计已启用且有地址的；纯驱动 / 过滤器虚拟网卡不会出现在列表里
- macOS 的 CPU 使用率显示「未知」（没有走额外进程去读），负载、内存和开机时间正常
- 查询走同步消息回调，但只读采样结果和缓存，不在回调里做网络等待；CPU / 网速的耗时采样在后台线程
