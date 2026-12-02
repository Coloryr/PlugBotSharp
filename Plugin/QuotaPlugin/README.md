# QuotaPlugin（主动消息额度）

群里发一条命令，查**本群今天还能发多少条主动消息**。数据直接读 QQ 代理记在实例目录里的 `quota.json`，和代理实际发送用的是同一份计数。

- 默认命令 `/额度`
- 只在群聊里有效，私聊会回一句「这个命令只能在群里用」
- 每天 0 点重置（QQ 代理跨天会自动清零，插件读到的日期不是今天就按 0 条算）

## 效果

群里发 `/额度`：

```
本群今日主动消息
已用：12/1000
剩余：988
```

## 配置

面板「组件设置 → 配置」，落盘在 `Configs/quota/Config.json`。

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Command` | `/额度` | 查额度用的命令，完全匹配、忽略大小写 |
| `Limit` | `1000` | 每个群每天主动消息上限，QQ 目前是 1000 |
| `Template` | 三行模板 | 回复模板，`\n` 换行，可用变量 `{used}` `{left}` `{limit}` `{date}` `{group}` |

模板示例：

```text
剩余 {left} 条（{date}）
```

变量：

| 变量 | 含义 |
| --- | --- |
| `{used}` | 今天这个群已经发出去的主动消息条数 |
| `{left}` | 还剩多少条 |
| `{limit}` | 每天上限 |
| `{date}` | 今天的日期 `yyyy-MM-dd` |
| `{group}` | 群 openid |

## 数据从哪来

QQ 代理在 `Instances/{实例uuid}/quota.json` 里记「某一天各群已发条数」：

```json
{
  "Date": "2026-12-02",
  "Groups": {
    "群openid": 12
  }
}
```

插件按消息里的实例 uuid 找到实例目录，读这个文件；文件不存在、读坏了、或者日期不是今天，都按 0 条算。

- 统计的是**主动消息**（机器人主动推送），被动回复不占额度
- 代理每条主动消息发出去就写一次文件，所以插件读到的基本是实时的
- 普通群成员查自己群的额度是安全的，不会消耗额度

## 安装

```bash
dotnet build Plugin/QuotaPlugin/QuotaPlugin.csproj
```

把 `bin/Debug/net10.0/QuotaPlugin.zip` 传到面板「组件」页，加载、启用即可，没有其他依赖。

## 目录

```
QuotaPlugin.csproj   工程
Meta.cs              组件清单（id = quota）
QuotaConfig.cs       三项配置和面板配置项
QuotaFile.cs         读 quota.json，算已用 / 剩余
PluginMain.cs        命令匹配、找实例目录、拼回复
```

## 开发

```bash
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~QuotaPluginTests"
```

测试覆盖：计数读取、跨天归零、文件缺失 / 损坏、多群隔离、私聊拒绝、找不到实例、自定义命令与模板、上限配置、列表消息（@ + 文本）、关闭后静默。
