# QaPlugin（问答组件）

命令对上就回配置的内容：文本、图片，或者一组按钮矩阵。

- **配置只有 5 项**：`Head`、`Match`、`IgnoreCase`、`CooldownSeconds`、`MenuKeyboard`
- 内容不进配置，用两个面板视图分别管理：
  - **文本 / 图片问答**：命令 → 文本或图片
  - **按钮矩阵**：命令 → 一段文本 / 图片 + 一组按钮
- 按钮矩阵在 QQ 群聊 / 单聊里发内嵌键盘，其它平台自动退化成文字按钮列表

## 安装

```bash
dotnet build Plugin/QaPlugin/QaPlugin.csproj
```

把 `bin/Debug/net10.0/QaPlugin.zip` 传到面板，「组件」页加载、启用即可。依赖 `qqlib`（键盘模型在里面），组件清单里已经声明。

## 配置（5 项）

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Head` | 空 | 全局指令头，填了之后命令都自动带上，比如 `/` 时「帮助」实际匹配 `/帮助` |
| `Match` | `exact` | `exact` 完全一致、`prefix` 以命令开头（可带参数）、`contains` 消息里包含命令 |
| `IgnoreCase` | 开 | 匹配时忽略大小写 |
| `CooldownSeconds` | `0` | 同一个人触发回复的冷却，`0` 不限制 |
| `MenuKeyboard` | 开 | 按钮矩阵是否带按键；关掉就只回矩阵里配置的文本 / 图片 |

命令和内容都不在这里，配置保存后立即生效。

## 界面

设置页里除了宿主的「配置」页，还有两个自定义面板（标题和说明由宿主渲染，面板里不再重复）：

![文本 / 图片问答](docs/panel-answers.png)

![按钮矩阵](docs/panel-matrices.png)

## 面板一：文本 / 图片问答

「组件设置 → 文本 / 图片问答」：

1. 点「添加一条」
2. 填命令（比如 `/帮助`）
3. 选类型：`文本` 或 `图片`
4. 填内容：文本可以多行；图片填 http(s) 地址，或相对 `Configs/qa` 的路径（比如 `pic/a.png`）
5. 点「保存」

数据存在 `Configs/qa/Answers.json`：

```json
[
  { "command": "/帮助", "kind": "text", "content": "这里是帮助……" },
  { "command": "/首页", "kind": "image", "content": "https://example.com/home.png" }
]
```

- 保存时会跳过不完整的条目，并**指出是哪一条、为什么**：没填命令 / 没填内容 / 没有按钮 / 命令和前面的重复
- 被跳过的卡片会留在面板上，照提示改完再点保存；没被跳过的一律存盘
- 图片文件不存在时，回复会变成一句「图片不存在：xxx」，不会把报错发给用户

## 面板二：按钮矩阵

「组件设置 → 按钮矩阵」里，**一个命令一张卡片**，行和每行的按钮都自己排：

1. 点「新建矩阵」加一张卡片
2. 填命令（比如 `/qa`），选内容类型并填内容（和键盘一起发）——**命令和按钮必填，文本内容可以留空**（留空就只发按钮）；图片矩阵必须填地址
   - 文本留空时，QQ 那条 markdown 正文会用一句「请选择」顶上（QQ 不接受空正文），按钮照常显示
3. 点「+ 添加一行」加一行，行里点「+ 按钮」加按钮
4. **每行的按钮数可以不一样**：比如第一行 2 个、第二行 1 个、第三行 3 个，预览会按你排的样子显示
5. 每个按钮先选动作：`发指令` 或 `打开网页`
   - 发指令：填命令（比如 `/ww帮助`）
   - 打开网页：填 http(s) 地址，点了直接开浏览器
   - 两种动作都可以选权限 `所有人` / `管理员` / `指定用户`（指定用户时按钮下面会多一行填 openid，逗号分隔）
6. 行头的 `↑` `↓` 调整整行的位置，「删除行」去掉一行；按钮自己的 `↑` `↓` 调行内顺序
7. 卡片头部显示「命令 N · X 行 · Y 个按钮」
8. 点底部的「保存」写盘生效

数据存在 `Configs/qa/Keyboards.json`：

```json
[
  {
    "command": "/qa",
    "kind": "text",
    "content": "点下面的按钮挑问题",
    "rows": [
      [ { "label": "开服", "command": "/开服" }, { "label": "报错", "command": "/报错" } ],
      [ { "label": "看文档", "command": "https://github.com/Coloryr/PlugBotSharp", "action": "url" } ],
      [ { "label": "重启", "command": "/restart", "permission": "admin" } ],
      [ { "label": "清缓存", "command": "/flush", "permission": "users", "users": [ "u1", "u2" ] } ]
    ]
  }
]
```

`rows` 是二维数组：外层一行，内层这一行的按钮，每行的个数互不影响。

限制（QQ 内嵌键盘的规矩）：

- 行数最多 5 行，每行最多 5 个按钮；每行几个完全按你的配置来，不要求对齐
- `content` 可以是空字符串（只发按钮）；`kind` 是 `image` 时必须有地址
- 超了保存会报错，并指出是哪个矩阵的第几行
- 按钮文字超过 10 个字会截断成 `……`
- 按钮动作有两种，映射到 QQ 的 `action.type`：
  - `发指令`：`type = 2`，点下去把命令填进输入框，群聊里还要用户自己发送，单聊里直接发送
  - `打开网页`：`type = 0`，`data` 是地址，点了直接打开浏览器，填什么就发什么，宿主和插件都不校验协议
- 按钮权限可以单独配，发指令和打开网页都支持：`所有人` / `管理员` / `指定用户`
  - 映射到 QQ 的 `action.permission`：所有人 `type = 2`、管理员 `type = 1`、指定用户 `type = 0` + `specify_user_ids`
  - 不写权限时 QQ 会按默认权限处理，点了提示「无权限操作」，所以默认就是所有人
  - 选了「指定用户」但没填 openid，保存会报错并指出是哪个按钮
- 旧版 `buttons` + `columns` 的配置还能读：会按 `columns` 自动切成行，下次保存后写成 `rows`

### 回复长什么样

| 平台 / 内容 | 回复 |
| --- | --- |
| QQ + 文本内容 | `markdown` + 键盘（一条消息） |
| QQ + 文本内容留空 | `markdown` 正文用「请选择」+ 键盘，只显示按钮 |
| QQ + 图片内容 | 图片内嵌进带键盘的 markdown（qqproxy 合成一条消息） |
| 非 QQ + 文本内容 | 文本，后面附 `按钮：· 开服 → /开服`；文本为空就只发按钮列表 |
| 非 QQ + 图片内容 | 先发图片，再发文字按钮列表 |
| `MenuKeyboard` 关掉 | 只回内容，不带键盘也不附按钮列表；内容为空时改回按钮列表，不会发空消息 |

命令对得上时，**问答优先于矩阵**；多个都能对上时取更长的命令（更具体）。

## 面板接口

面板走宿主的组件面板接口，两个视图各用一个 key：

| 接口 | 作用 |
| --- | --- |
| `GET /api/admin/components/qa/panel` | 返回两个视图 |
| `POST /api/admin/components/qa/panel/answers` | `{action:"load"}` 读，`{action:"save", items:[...]}` 存 |
| `POST /api/admin/components/qa/panel/keyboards` | 同上，存按钮矩阵 |

保存会立刻写 json 并生效，不用重载组件。

## 目录

```
QaPlugin.csproj    工程，引用 PlugBotSharp.Api 和 qqlib
Meta.cs            组件清单（id = qa，依赖 qqlib）
QaConfig.cs        5 项配置和面板配置项
QaData.cs          问答 / 矩阵的数据结构、json 存取和校验
QaKeyboards.cs     按键矩阵拼装、qq.send 直通消息、文字按钮列表
QaPanels.cs        两个面板视图（HTML + panelAction）
QaText.cs          消息摊成文本
PluginMain.cs      插件本体：匹配、冷却、回复
```

## 开发

```bash
dotnet build Plugin/QaPlugin/QaPlugin.csproj
dotnet test PlugBotSharp.Tests --filter "FullyQualifiedName~QaPluginTests"
```

测试覆盖：5 项配置的集合、文本 / 图片回复、指令头与大小写、三种匹配方式、最长命令优先、矩阵排版（列数、行数、按钮命令补指令头、单聊 enter）、`MenuKeyboard` 关闭、非 QQ 的文字按钮列表、图片内嵌进带键盘的 markdown、问答优先于矩阵、冷却、禁用静默、两个面板的存取与校验、重启后数据还在。QQ 键盘是把 `qq.send` 的 payload 用 qqlib 反序列化回来断言的，不依赖真实平台。
