# 参考：代理实现

教程式的代理写法见[第三章](../chapters/ch03-proxy.md)。

代理接一个平台：登录、收事件、把消息翻译成统一模型交给插件，再把插件返回的消息翻译成平台格式发出去。代理里不写业务逻辑。

例子：[ProxyDemo](../../Proxy/ProxyDemo)，一个用 http 收发消息的完整代理，代码不到 300 行。

## 接口

代理分两层：组件（`IBaseProxy`）管配置和创建实例，实例（`IProxyInstasnce`）管一个具体账号的连接和收发。

```csharp
public class ProxyMain : IBaseProxy
{
    public bool Init(string path) { return true; }          // path 是 Configs/{组件id}
    public void RegisterEventHook(IRegister register) { }    // 组件级订阅，一般空着
    public IProxyInstasnce CreateInstance() => new DemoInstance(Meta.Info.Id);
    public bool Load() / bool Unload() / bool Enable() / bool Disable() { return true; }
    public void Reload() { }                                 // 重读组件配置
    public void Reload(IProxyInstasnce instasnce) { }        // 把新配置推给实例
    public Dictionary<string, ConfigMap> ConfigMap() => new();
    public void UpdateMap(Dictionary<string, ConfigMap> data) { }
}

public class DemoInstance : IProxyInstasnce
{
    public void Init(string path, Guid uuid) { }             // path 是 Instances/{uuid}
    public bool Load() { return true; }
    public void RegisterEventHook(IRegister register) { }    // 拿分发句柄、注册 http 路径、报状态
    public bool Enable() { return true; }
    public bool Disable() { return true; }
    public bool Unload() { return true; }
    public void Tick() { }                                   // 每秒调一次，做重连、重试
    public Task SendAsync(ProxyMessage message, BaseMessage reply) { return Task.CompletedTask; }
    public Dictionary<string, ConfigMap> ConfigMap() => new();
    public void UpdateMap(Dictionary<string, ConfigMap> data) { }
}
```

| 阶段 | 说明 |
| --- | --- |
| 代理 `Init → Load → Enable → Disable → Unload` | 代理组件本身的生命周期 |
| 实例 `Init → Load → RegisterEventHook → Enable → Tick(1s) → Disable` | 每个实例一条 |
| 重载代理配置 | `Disable` → `Reload` → `Enable` |
| 重载实例配置 | `Disable 实例` → `Reload(IProxyInstasnce)` → `Reload 实例` → `Enable 实例` |

- 代理组件启用后才能创建实例；组件禁用时它的实例会全部停掉
- 实例的 `Init(path, uuid)` 收到的是实例目录 `Instances/{uuid}`，账号配置写这里
- 组件配置和实例配置都可以用面板表单，见 [api.md](./api.md#组件和实例的设置)

## 消息模型

代理收到平台消息后，先转成 `ProxyMessage` 再交给宿主：

| 字段 | 说明 |
| --- | --- |
| `Id` | 代理组件 id，一般用 `Meta.Info.Id` |
| `Uuid` | 实例 uuid，回复会发回这个实例 |
| `SenderType` | `Group` / `User` / `Guild` / `GuildUser` / `Any` |
| `Sender` | 发送者 id（QQ 的 `member_openid`、OneBot 的 `user_id`） |
| `Target` | 回复目标，群消息填群号，私聊留空（回给 `Sender`） |
| `Message` | `BaseMessage`，文本、图片、列表都行 |
| `ReplyId` | 平台消息 id，被动回复 / 引用回复时带上 |
| `ReplyEventId` | 平台事件 id，频道事件用 |

`Message` 也可能是 `EventMessage` 的子类型：进群、成员变动、加群申请这类事件没有正文，代理把它转成对应子类，`Sender` 填操作者（没有操作者就填当事人），`ReplyId` 留空。事件和普通消息一样走 `Dispatch`，但事件没有消息 id，插件返回的回复通常发不出去。

插件返回的是 `BaseMessage`，代理按 `message.Type` 分派：

```csharp
switch (reply)
{
    case TextMessage text: /* 发文本 */ break;
    case ListMessage list: /* 能并成一条的先并，剩下的拆成多条 */ break;
    case RawMessage raw: /* 平台专属 payload */ break;
}
```

## 分发和回复

实例在 `RegisterEventHook` 里拿两个句柄：

```csharp
public void RegisterEventHook(IRegister register)
{
    // 收到消息时把 ProxyMessage 注入进来，返回值是要回的消息
    _dispatch = register.RegisterProxyEvent();

    // 需要被外部调用时注册 http 路径（插件主动发的消息会走实例的 SendAsync）

    register.RegisterHttpPath(HandleAsync);
}
```

回复链路：

1. 代理调 `_dispatch.Dispatch(message)`，宿主把所有订阅消息事件的插件（和别的代理）跑一遍
2. 收集到的 `List<BaseMessage>` 原样返回给代理
3. 代理自己按平台格式发出去；插件主动发的消息则走另一条：`SendHandle.SendAsync` → 所有发送拦截器 → 目标实例的 `SendAsync`

- `Dispatch` 是**同步**的，收到的消息要尽快转进去，别在代理里排队太久
- 事件（`EventMessage`）同样走 `Dispatch`，返回值一般用不上；插件要发消息会走 `SendHandle`
- 发送拦截器：任何插件返回 `true` 就取消这次发送，代理不需要关心
- 长任务版插件会在后台慢慢处理，之后通过 `MessageEvent.Reply` 回来，代理不用等
- `SendAsync` 是给别人用的入口，填自己的代理 id 会抛异常（除了发给自己这个实例）

## ProxyDemo 讲解

`ProxyDemo` 用一个 http 接口当"平台"：外部程序 POST 一条消息进来，插件处理完再把回复 POST 回去。麻雀虽小，代理要做的几件事它都做了。

| 文件 | 作用 |
| --- | --- |
| `Meta.cs` | 组件清单，`Type = Proxy`，id `proxydemo` |
| `ProxyMain.cs` | 组件级配置 `LogMessage`、创建实例 |
| `DemoInstance.cs` | 收发消息、状态上报、实例配置 |
| `DataObjs.cs` | 配置和报文模型，带 `JsonSerializerContext` |

### 收消息

实例注册一个 http 路径 `/api/proxydemo/{实例uuid}`，外部程序 POST：

```json
{
  "senderType": "group",
  "sender": "u1",
  "target": "g1",
  "replyId": "m1",
  "text": "/text",
  "callback": "http://127.0.0.1:8080/reply"
}
```

代理把它转成 `ProxyMessage`，`Dispatch` 给宿主，再把插件返回的消息发回去：

```csharp
var message = new ProxyMessage
{
    Id = _proxyId,
    Uuid = _uuid,
    SenderType = ParseSenderType(request.SenderType),
    Sender = request.Sender,
    Target = request.Target,
    ReplyId = request.ReplyId,
    Message = new TextMessage(request.Text)
};

var replies = _dispatch?.Dispatch(message) ?? [];
```

### 回消息

`callback` 填了（或者实例配置里配了 `Callback`）就把回复 POST 过去；没填就放进 http 响应里返回：

```json
{
  "ok": true,
  "message": "",
  "replies": [
    { "sender": "u1", "target": "g1", "text": "这是一条文本消息" }
  ]
}
```

插件主动发的消息走实例的 `SendAsync`，同样发到 `Callback`。

### 配置

| 层级 | 配置 | 说明 |
| --- | --- | --- |
| 组件 | `LogMessage` | 把收发内容写进调试日志 |
| 实例 | `Callback` | 回复发到这个地址，留空则放回 http 响应 |
| 实例 | `TimeoutSeconds` | 回调超时，1 ~ 60 秒 |

### 状态

| 名字 | 类型 | 说明 |
| --- | --- | --- |
| `recv` | 单值 | 推进来的消息条数 |
| `sent` | 单值 | 发回去的回复条数 |
| `senders` | 键值 | 发送者 → 条数 |

### 试一下

装好 `ProxyDemo.zip`、启用组件、建一个实例，然后：

```bash
curl -X POST http://127.0.0.1:10001/api/proxydemo/{实例uuid} ^
  -H "Content-Type: application/json" ^
  -d "{\"senderType\":\"group\",\"sender\":\"u1\",\"target\":\"g1\",\"text\":\"/text\"}"
```

`DemoPlugin` 收到 `/text` 会回一条文本，响应里的 `replies` 就是它。

## 现有代理

### QQ 代理

- 收到 `GROUP_AT_MESSAGE_CREATE` / `GROUP_MESSAGE_CREATE`（群）和 `C2C_MESSAGE_CREATE`（单聊）时转成消息事件
- 群事件和好友事件转成对应的 `EventMessage` 子类型，其他只记日志：

| 平台事件 | 统一事件 |
| --- | --- |
| `GROUP_ADD_ROBOT` / `GROUP_DEL_ROBOT` | `GroupAddRobotMessage` / `GroupDelRobotMessage` |
| `GROUP_MSG_RECEIVE` / `GROUP_MSG_REJECT` | `GroupMsgReceiveMessage` / `GroupMsgRejectMessage` |
| `GROUP_MEMBER_ADD` / `GROUP_MEMBER_REMOVE` | `GroupMemberAddMessage` / `GroupMemberRemoveMessage` |
| `GROUP_JOIN_REQUEST` | `GroupJoinRequestMessage`（`join_request_id` → `RequestId`） |
| `FRIEND_ADD` / `FRIEND_DEL` | `FriendAddMessage`（`scene` / `scene_param` / `short_code` / `author.union_openid` 都带上）/ `FriendDeleteMessage` |
| `C2C_MSG_RECEIVE` / `C2C_MSG_REJECT` | `FriendMsgReceiveMessage` / `FriendMsgRejectMessage` |
| `GUILD_CREATE` / `GUILD_UPDATE` / `GUILD_DELETE` | `GuildCreateMessage` / `GuildUpdateMessage` / `GuildDeleteMessage` |
| `CHANNEL_CREATE` / `CHANNEL_UPDATE` / `CHANNEL_DELETE` | `ChannelCreateMessage` / `ChannelUpdateMessage` / `ChannelDeleteMessage` |
| `GUILD_MEMBER_ADD` / `GUILD_MEMBER_UPDATE` / `GUILD_MEMBER_REMOVE` | `GuildMemberAddMessage` / `GuildMemberUpdateMessage` / `GuildMemberRemoveMessage` |
| `MESSAGE_DELETE` / `PUBLIC_MESSAGE_DELETE` / `DIRECT_MESSAGE_DELETE` | `MessageDeleteMessage` |
| `MESSAGE_REACTION_ADD` / `MESSAGE_REACTION_REMOVE` | `MessageReactionAddMessage` / `MessageReactionRemoveMessage` |
| `INTERACTION_CREATE` / `MESSAGE_AUDIT_*` / `FORUM_*` / `AUDIO_*` | `RawEventMessage`，`Name` 是事件名，`Payload` 是原始报文 |

- 频道消息（`AT_MESSAGE_CREATE` / `MESSAGE_CREATE` / `DIRECT_MESSAGE_CREATE`）当普通消息处理：`SenderType` 是 `Guild` / `GuildUser`、`Target` 是子频道 id、`ReplyId` 是消息 id、`ReplyEventId` 是事件 id，回复走子频道消息接口

- 事件都带 `Timestamp`（Unix 秒），群事件还带 `GroupOpenId` / `OperatorOpenId`；事件没有 `msg_id`，但机器人进群 / 退群、群消息推送开关、好友增删这几个事件带 `ReplyEventId`（事件的 `event_id`），回复时按被动回复发，不占主动消息额度；成员变动、加群申请这类事件没有可回复的 id，回复只能走主动消息
- `QQLib` 里封好的机器人接口：`GetBotInfoAsync`（`/users/@me`）、`GetBotGuildsAsync`（`/users/@me/guilds`，支持 `before` / `after` / `limit`）、`GetUserInfoAsync`（`/v2/users/{openid}/info`）、`GenerateShareUrlAsync`（`/v2/generate_url_link`，`callback_data` 会透传到好友添加事件）
- 频道接口：`GetGuildInfoAsync`（`/guilds/{id}`）、`GetGuildChannelsAsync`（`/guilds/{id}/channels`）、`CreateGuildChannelAsync`（`POST /guilds/{id}/channels`）、`GetChannelInfoAsync`（`/channels/{id}`）、`UpdateGuildChannelAsync`（`PATCH /channels/{id}`，只传要改的字段）、`DeleteGuildChannelAsync`（`DELETE /channels/{id}`）、`GetGuildMembersAsync`（分页，`limit` 1-400）、`GetGuildMemberAsync`、`DeleteGuildMemberAsync`（可同时拉黑 / 撤回消息）、`SendGuildMessageAsync`（`/channels/{id}/messages`，带 `msg_id` / `event_id` 为被动回复）、`RecallGuildMessageAsync`
- 身份组：`GetGuildRolesAsync`、`CreateGuildRoleAsync`、`UpdateGuildRoleAsync`、`DeleteGuildRoleAsync`、`AddGuildMemberRoleAsync`、`RemoveGuildMemberRoleAsync`（限定子频道的身份组要传 `channelId`）、`GetChannelOnlineNumsAsync`
- 权限：`GetChannelPermissionsAsync` / `UpdateChannelPermissionsAsync`（用户）、`GetChannelRolePermissionsAsync` / `UpdateChannelRolePermissionsAsync`（身份组），权限用字符串位图 `add` / `remove`；`GetGuildApiPermissionsAsync` 查接口授权状态、`DemandGuildApiPermissionAsync` 发授权链接
- 禁言：`MuteGuildAsync`（全员）、`MuteGuildMemberAsync`（单人）、`MuteGuildMembersAsync`（批量），`mute_seconds` 和 `mute_end_timestamp` 二选一；`GetMessageSettingAsync` 查频道消息设置
- 内容：公告 `CreateGuildAnnounceAsync` / `DeleteGuildAnnounceAsync` / `CreateChannelAnnounceAsync` / `DeleteChannelAnnounceAsync`；精华消息 `AddPinsMessageAsync` / `DeletePinsMessageAsync` / `GetPinsMessagesAsync`；日程 `GetSchedulesAsync` / `GetScheduleAsync` / `CreateScheduleAsync` / `UpdateScheduleAsync` / `DeleteScheduleAsync`；论坛 `GetThreadsAsync` / `GetThreadAsync` / `CreateThreadAsync` / `DeleteThreadAsync`；音频 `ControlAudioAsync`
- 小程序（`miniapp/`）是客户端 SDK 文档，没有 HTTP 接口，不在 `QQLib` 里
- 群消息：`SenderType = Group`、`Sender = member_openid`、`Target = group_openid`、`ReplyId = 平台消息 id`；单聊 `Target` 为空，回复时用 `Sender`
- 回复走被动回复：带 `msg_id`（回复事件时带 `event_id`）和按 id 自增的 `msg_seq`，群里发到 `v2/groups/{group_openid}/messages`，单聊发到 `v2/users/{openid}/messages`；两个 id 都没有就只能发主动消息，走每群每天 1000 条的配额
- `HookType` 三种：`WebHook` 注册到组件接口服务器（`{组件接口地址}/api/qqproxy/{实例uuid}`，默认端口 10001）；`WebHost` 自己起 Kestrel，监听实例配置里的 `Port`；`WebSocket` 连官方网关收事件（发消息仍走 http）
- WebSocket 模式：`GET /gateway` 拿地址，收到 `op 10` 按 `heartbeat_interval` 起心跳，发 `op 2` Identify（`token` 是 `QQBot {AccessToken}`，`intents` 取实例配置，`shard` 固定 `[0,1]`）；断线重连发 `op 6` Resume（带 `session_id` 和最新 `s`），`op 7` / `op 9` 会断开重连，心跳 6 秒没 `op 11` 也重连
- 网关下发的 `t` / `d` 直接塞进 `BaseMessageObj`，和 webhook 走同一个 `QQEventParser`，所以群事件、频道事件、频道消息的处理逻辑完全共用
- `Intents` 默认 `33554433`（`GROUP_AND_C2C_EVENT` + `GUILDS`），频道消息要再按需加 `1<<30`

### OneBot 代理

实例配置拆成四个开关：`Transport`（`WebSocket` / `Http`）、`Role`（`Client` / `Server`）、`Receive`、`Send`。

| Transport | Role | 收事件 | 发消息 |
| --- | --- | --- | --- |
| `WebSocket` | `Client` | 连 `Url` 的 socket | 同一条 socket |
| `WebSocket` | `Server` | 机器人连 `Host:Port` 的 `/ws` | `Url` 上的 HTTP API |
| `Http` | `Server` | 机器人 POST 到 `Host:Port` 的 `/` | `Url` 上的 HTTP API |
| `Http` | `Client` | 收不到 | `Url` 上的 HTTP API |

- `Receive` / `Send` 各管一半：关掉 `Send` 就是只收，关掉 `Receive` 就是只发
- 服务端模式用 `Token` 校验 `Authorization: Bearer`；客户端 WebSocket 断线由 `Tick` 按 `ReconnectSeconds` 重连
- 协议版本 `V11` / `V12`：段结构一样，事件字段和 action 不同（V12 用 `type` + `detail_type`，id 是字符串）
- 通知和请求也转成 `EventMessage`，两版只是字段名不同：

| OneBot 11 | OneBot 12 | 统一事件 |
| --- | --- | --- |
| `notice_type: group_increase` | `detail_type: group_increase` | `GroupMemberAddMessage` |
| `group_decrease` | `group_decrease` | `GroupMemberRemoveMessage` |
| `group_admin` | `group_admin` | `GroupAdminMessage`（`IsSet`） |
| `group_ban` | `group_ban` | `GroupBanMessage`（`Lifted` / `Duration`） |
| `friend_add` | `friend_add` | `FriendAddMessage` |
| `group_recall` / `friend_recall` | 同名 | `MessageRecallMessage` |
| `request_type: friend` | `detail_type: friend` | `FriendRequestMessage`（`flag` → `RequestId`） |
| `request_type: group` | `detail_type: group` | `GroupJoinRequestMessage`（`flag` → `RequestId`） |

- 其余通知（`notify` 的戳一戳、`group_upload` 等）转成 `RawEventMessage`，`Name` 是 `notice.<notice_type>.<sub_type>`，`Payload` 是原始 JSON；`meta_event`（心跳 / 生命周期）直接丢掉
- OneBot 专属的段（音乐、位置、名片、戳一戳、骰子、合并转发）用 `OneBotSegment.Raw(...)` 包成 `RawMessage` 发

### KOOK 代理

- 连网关：先 `GET /api/v3/gateway/index?compress=0` 拿地址，握手成功后每 30 秒发 `{ "s": 2, "sn": n }` 心跳，7 秒内没收到 pong 就断开重连
- 断线时带 `resume=1&sn=&session_id=` 续订离线消息；网关发 `s = 5` 要求重连时清空会话重新连
- 收到的事件转成 `ProxyMessage`：频道消息 `SenderType = Group`、`Target` 是频道 id；私聊 `SenderType = User`、`Target` 为空，回复按用户 id 走 `/api/v3/direct-message/create`
- 消息类型映射：`1` 文本、`2` 图片、`3` 视频、`4` 文件、`8` 音频、`9` kmarkdown（拆成文本 + `MentionMessage`）、`10` 卡片
- 系统消息（`type = 255`）转成 `RawEventMessage`，`Name` 是 `kook.<extra.type>`，例如 `kook.joined_guild`
- 发消息走 `/api/v3/message/create`，`quote` 和 `reply_msg_id` 填原消息 id；一条消息只能带一种类型，`ListMessage` 逐条发
- 机器人自己发的消息（`extra.author.bot`）直接丢掉，避免两个机器人来回刷
- 图片 / 视频必须是机器人上传过的资源，直接发外链会返回「找不到资源」

### Discord 代理

- 连网关：`GET /gateway/bot` 拿地址，收到 `op 10`（hello）后按 `heartbeat_interval` 起心跳，第一次发 `op 2` IDENTIFY，断线重连发 `op 6` RESUME
- 心跳是 `op 1`（带最新 `s`），等 `op 11` ack；超时、`op 7`（要求重连）都会断开重连，`op 9` 会话失效时清掉 `session_id` 重新握手
- 事件：`MESSAGE_CREATE` 当普通消息，频道消息 `SenderType = Group`、私信 `SenderType = User`，`Target` 都是子频道 id，`ReplyId` 是消息 id
- 其他事件按类型映射：`GUILD_*` / `CHANNEL_*` / `GUILD_MEMBER_*` / `MESSAGE_DELETE` / `MESSAGE_REACTION_*` 转成对应的 `EventMessage` 子类，剩下的转 `RawEventMessage`（`Name` 是 `discord.<事件名>`）
- 消息内容里的 `<@id>` 拆成 `MentionMessage`，`@everyone` / `@here` 转 `MentionMessage { Everyone = true }`，`<@&角色>` 留成文本；附件按 `content_type` 拆图片 / 文件
- 发消息走 `POST /channels/{channel_id}/messages`，回复带 `message_reference`；`allowed_mentions.parse` 默认是空的，不会误 @ 人
- 单条消息上限 2000 字符，超了会截断并记日志；`ListMessage` 逐条发
- 机器人自己发的消息（`author.bot`）直接丢掉；`Intents` 默认 `37377`（GUILDS + GUILD_MESSAGES + DIRECT_MESSAGES + MESSAGE_CONTENT），要成员事件得在开发者后台开 GUILD_MEMBERS 再把位加上（+2）

### GitHub 代理

不连聊天平台，只收 GitHub 的 webhook：

- 实例启用后 webhook 地址是 `{组件接口地址}/api/githubproxy/{实例uuid}`（默认 `http://127.0.0.1:10001`），在仓库 Settings → Webhooks 里填这个地址，Content type 选 `application/json`
- 配了 `Secret` 就校验 `X-Hub-Signature-256`（HMAC-SHA256，`sha256=` 前缀），校验失败返回 403；没配就跳过验签，只建议内网用
- 收到事件先回 200（GitHub 只看状态码），再解析 `X-GitHub-Event` / `X-GitHub-Delivery` 和报文，转成 `ProxyMessage`：
  - `SenderType = Any`，`Sender` 是 sender.login，`Target` 是 `owner/repo`，`ReplyId` 是 issue / PR 编号（push 这类没有编号的事件为空）
  - `Message` 是 `RawEventMessage`，`Name` 是 `github.<事件名>`（如 `github.push`、`github.issue_comment`），`Payload` 是原始 JSON，`EventId` 是投递 id
- 插件可以直接读 `Payload`，也可以用 `GitHubLib` 的 `GitHubEvent.Parse` 拿到仓库、触发者、action 和编号
- 插件返回的消息默认发成对应 issue / pull request 的评论（`CommentOnReply`，需要配 `Token`）；没有编号的事件只记日志不发送
- `QQLib` 之外，这个 lib 还提供 `GitHubApi.GetRepositoryAsync` 和 `GitHubApi.CreateIssueCommentAsync`

### GsCore 代理

`gsuid_core` 把原神功能跑在独立进程里，这个代理和它双向收发：

```
QQ / OneBot 实例 ──消息 / 事件──▶ GsCore 代理 ──MessageReceive──▶ gsuid_core
                                  GsCore 代理 ◀──MessageSend──── gsuid_core
```

- 连 `{Url}/ws/{BotId}`，有 `Token` 就带 `?token=`；断线由 `Tick` 按 `ReconnectSeconds` 重连
- 发：订阅所有平台的消息事件，转成 `MessageReceive`（文本、@、图片、语音、视频、markdown、引用）
- 事件：`GroupMemberAddMessage` / `GroupMemberRemoveMessage` 和 OneBot 的 poke 转成 core 的 meta 事件，core 会拦下 `meta-` 段交给 `on_meta` 触发器：

| 平台事件 | core 的 meta 段 | `data` |
| --- | --- | --- |
| `GroupMemberAddMessage` | `meta-user_join_group` | `user_id` / `group_id` / `operator_id` |
| `GroupMemberRemoveMessage` | `meta-user_exit_group` | `user_id` / `group_id` / `operator_id` |
| 戳一戳（`RawEventMessage`） | `meta-poke` | `user_id` / `group_id` / `target_id` |

- core 只有这三种标准 meta 事件，其他事件不转；事件也会记路由，core 里插件回的消息能送回发起的实例
- 收：core 下发的报文按 `GsMessageReceive` 解析，段还原成统一消息，再拼 `ProxyMessage` 注入
- 回环保护：`Forward` 只转发别的代理的消息，自己 `Dispatch` 出去的消息不会再转一遍

## 写代理的注意

- `Dispatch` 不要在 UI 线程或锁里调，插件回调可能很慢
- `Tick` 每秒一次，只做重连 / 重试这类轻活，别阻塞
- 禁用实例时把连接、定时器、服务器都停掉；宿主也会帮你关掉 `ComponentApi.StartServer` 起的服务器
- 代理不解析业务，也不查数据库，插件要的数据自己带
- 同一个 `ProxyMessage` 只 `Dispatch` 一次，重复注入会让插件回两遍

