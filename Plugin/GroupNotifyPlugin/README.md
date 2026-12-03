# GroupNotifyPlugin（进群 / 退群）

机器人被拉进群、被踢出群时做点事：

- **进群**：发一条欢迎语（可配，可带变量），同时把这个群记下来
- **退群**：把群从记录里去掉，按配置给指定 openid 发一条通知
- 面板上能看到「已加入的群」「进群次数」「退群次数」

## 事件从哪来

QQ 代理会把 `GROUP_ADD_ROBOT` / `GROUP_DEL_ROBOT` 转成 `GroupAddRobotMessage` / `GroupDelRobotMessage`，插件订阅消息事件就能收到，不用管平台报文。

其它平台没有对应事件的话，这个插件不会触发。

## 配置

面板「组件设置 → 配置」，落盘在 `Configs/groupnotify/Config.json`。

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Welcome` | 感谢邀请！… | 进群欢迎语，留空就不发；支持 `\n` 和变量 `{group}` `{operator}` `{time}` |
| `LeaveNotify` | 空 | 退群通知发到这个 openid（群或用户），留空就只记录不通知 |
| `LeaveNotifyGroup` | 开 | 上面的目标是群（开）还是单个用户（关） |
| `LeaveText` | 机器人已退出群：`{group}`… | 退群通知的模板，支持 `\n` 和变量 |
| `BindCommand` | `/绑定通知` | 私聊机器人发这个命令，把自己设成退群通知目标 |
| `UnbindCommand` | `/解绑通知` | 私聊机器人发这个命令，取消绑定 |

变量：

| 变量 | 含义 |
| --- | --- |
| `{group}` | 群 openid |
| `{operator}` | 操作者 openid（拉机器人进群 / 踢它出去的人） |
| `{time}` | 事件发生时间 `yyyy-MM-dd HH:mm:ss` |

## 私聊发给我（绑定自己）

不想手动填 openid，可以直接让机器人记住你：

1. **私聊**机器人（不是群里），发 `/绑定通知`
2. 机器人回「已绑定」，并显示记下的 openid，同时把配置里的 `LeaveNotify` 填成你、`LeaveNotifyGroup` 关掉
3. 以后有群把机器人踢了，就私聊发一条通知给你
4. 不要了再私聊发 `/解绑通知`

- 必须在私聊里发：群里拿到的是群成员 openid，和单聊的 openid 不一样，绑了也发不到
- 面板「回复内容」里会显示当前目标，比如「通知目标：私聊 A1B2C3D4E5F6」
- QQ 对机器人**主动私聊**有频次限制，发不出去时代理只记日志；如果一直收不到，可以把 `LeaveNotifyGroup` 打开、`LeaveNotify` 填一个群，改成退群通知发群里

## 回复内容面板

「组件设置 → 回复内容」专门编辑这两段文案，比配置页的单行输入好用：

![回复内容](docs/panel-reply.png)

- 进群欢迎语、退群通知各一块，都是多行文本框，直接换行就是多行回复
- 点变量按钮按光标位置插入 `{group}` `{operator}` `{time}`
- 每块下面都有实时预览，示例是「示例群 / 示例操作者」
- 退群通知那块上方会显示当前通知目标（私聊谁 / 群 / 未设置）
- 「保存」写进 `Config.json` 的 `Welcome` / `LeaveText`，「恢复默认」回到默认文案；配置页和面板改的是同一个值

## 面板状态

| 状态 | 说明 |
| --- | --- |
| `groups` | 机器人当前在的群，值是加入时间，面板上是可展开的表格 |
| `joined` | 累计进群次数 |
| `left` | 累计退群次数 |

状态由宿主自动落盘，重启后接着用；群列表也会在重载后恢复。

## 注意

- 进群的欢迎语是**主动消息**，会占 QQ 的主动消息额度（每群每天 1000 条），可以用 [QuotaPlugin](../QuotaPlugin) 查
- 退群之后没法再往这个群发消息，所以通知只能发到 `LeaveNotify` 指定的群或用户
- 欢迎语发不出去（比如群设置限制）只会记日志，不影响事件记录

## 安装

```bash
dotnet build Plugin/GroupNotifyPlugin/GroupNotifyPlugin.csproj
```

把 `bin/Debug/net10.0/GroupNotifyPlugin.zip` 传到面板「组件」页，加载、启用即可，没有依赖。

## 目录

```
GroupNotifyPlugin.csproj   工程
Meta.cs                    组件清单（id = groupnotify）
NotifyConfig.cs            四项配置和面板配置项
GroupNotifyPanel.cs        回复内容面板（两段模板、变量、预览）
PluginMain.cs              事件处理、欢迎语、退群通知、群列表状态
```

## 开发

```bash
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~GroupNotifyPluginTests"
```

测试覆盖：进群欢迎、欢迎语变量、空欢迎语静默、退群移除群、退群通知（群 / 用户目标）、没配目标不发送、其它事件忽略、禁用后不响应、配置项、模板换行、`{time}` 变量、私聊绑定 / 群里绑定被拒 / 解绑、绑定后退群通知走私聊、回复内容面板（加载 / 保存 / 预览 / 恢复默认 / 重读保留 / 多行转义）。
