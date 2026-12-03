using System.Text.Json.Serialization;

namespace PlugBotSharp.QQLib;

/// <summary>
/// 获取访问Token
/// </summary>
public record AppAccessTokenObj
{
    /// <summary>
    /// 机器人ID
    /// </summary>
    [JsonPropertyName("appId")]
    public required string AppId { get; set; }
    /// <summary>
    /// 机器人密钥
    /// </summary>
    [JsonPropertyName("clientSecret")]
    public required string Clientecret { get; set; }
}

/// <summary>
/// 访问密钥获取结果
/// </summary>
public record AppAccessTokenResObj
{
    /// <summary>
    /// 访问密钥
    /// </summary>
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }
    /// <summary>
    /// 生效时间
    /// </summary>
    [JsonPropertyName("expires_in")]
    public string? ExpiresIn { get; set; }
    /// <summary>
    /// 错误码
    /// </summary>
    [JsonPropertyName("code")]
    public long? Code { get; set; }
    /// <summary>
    /// 错误消息
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// 网关地址
/// </summary>
public record GatewayResObj
{
    /// <summary>
    /// websocket 地址
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// 机器人详情
/// </summary>
public record BotInfoObj
{
    /// <summary>
    /// 用户 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 用户名
    /// </summary>
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    /// <summary>
    /// 头像地址
    /// </summary>
    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }
    /// <summary>
    /// 是不是机器人
    /// </summary>
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
    /// <summary>
    /// 跨应用统一用户 OpenID，要单独申请
    /// </summary>
    [JsonPropertyName("union_openid")]
    public string? UnionOpenId { get; set; }
    /// <summary>
    /// 跨应用统一用户账号，要单独申请
    /// </summary>
    [JsonPropertyName("union_user_account")]
    public string? UnionUserAccount { get; set; }
    /// <summary>
    /// 机器人分享链接
    /// </summary>
    [JsonPropertyName("share_url")]
    public string? ShareUrl { get; set; }
    /// <summary>
    /// 欢迎语
    /// </summary>
    [JsonPropertyName("welcome_msg")]
    public string? WelcomeMessage { get; set; }
}

/// <summary>
/// 机器人加入的频道
/// </summary>
public record GuildInfoObj
{
    /// <summary>
    /// 频道 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 频道名
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    /// <summary>
    /// 频道头像地址
    /// </summary>
    [JsonPropertyName("icon")]
    public string? Icon { get; set; }
    /// <summary>
    /// 创建者 id
    /// </summary>
    [JsonPropertyName("owner_id")]
    public string? OwnerId { get; set; }
    /// <summary>
    /// 当前用户是不是创建者
    /// </summary>
    [JsonPropertyName("owner")]
    public bool Owner { get; set; }
    /// <summary>
    /// 加入时间，ISO8601
    /// </summary>
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
    /// <summary>
    /// 成员数
    /// </summary>
    [JsonPropertyName("member_count")]
    public int MemberCount { get; set; }
    /// <summary>
    /// 成员上限
    /// </summary>
    [JsonPropertyName("max_members")]
    public int MaxMembers { get; set; }
    /// <summary>
    /// 频道简介
    /// </summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }
}

/// <summary>
/// 机器人频道列表
/// </summary>
public record GuildListObj
{
    /// <summary>
    /// 频道列表
    /// </summary>
    [JsonPropertyName("guilds")]
    public List<GuildInfoObj>? Guilds { get; set; }
}

/// <summary>
/// 生成分享链接的请求
/// </summary>
public record GenerateUrlLinkObj
{
    /// <summary>
    /// 回传给机器人后台的数据，最长 32 字符
    /// </summary>
    [JsonPropertyName("callback_data")]
    public string? CallbackData { get; set; }
}

/// <summary>
/// 分享链接
/// </summary>
public record UrlLinkDataObj
{
    /// <summary>
    /// 生成的分享链接
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// 生成分享链接的结果
/// </summary>
public record GenerateUrlLinkResObj
{
    /// <summary>
    /// 链接数据
    /// </summary>
    [JsonPropertyName("data")]
    public UrlLinkDataObj? Data { get; set; }
}

/// <summary>
/// 用户基本信息
/// </summary>
public record UserInfoObj
{
    /// <summary>
    /// 跨应用关联用户 openid，绑定第三方应用时才有
    /// </summary>
    [JsonPropertyName("union_openid")]
    public string? UnionOpenId { get; set; }
    /// <summary>
    /// 用户名
    /// </summary>
    [JsonPropertyName("username")]
    public string? Username { get; set; }
    /// <summary>
    /// 头像原图地址
    /// </summary>
    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }
    /// <summary>
    /// 是否接收主动推送
    /// </summary>
    [JsonPropertyName("allow_proactive_msg")]
    public bool AllowProactiveMessage { get; set; }
}

/// <summary>
/// 子频道
/// </summary>
public record ChannelInfoObj
{
    /// <summary>
    /// 子频道 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 所属频道 id
    /// </summary>
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    /// <summary>
    /// 子频道名
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    /// <summary>
    /// 子频道类型：0 文字、2 语音、4 分组、10005 直播、10006 应用、10007 论坛
    /// </summary>
    [JsonPropertyName("type")]
    public int Type { get; set; }
    /// <summary>
    /// 子频道子类型
    /// </summary>
    [JsonPropertyName("sub_type")]
    public int SubType { get; set; }
    /// <summary>
    /// 排序值，从 1 开始
    /// </summary>
    [JsonPropertyName("position")]
    public int Position { get; set; }
    /// <summary>
    /// 所属分组 id，分组子频道没有
    /// </summary>
    [JsonPropertyName("parent_id")]
    public string? ParentId { get; set; }
    /// <summary>
    /// 创建者 id
    /// </summary>
    [JsonPropertyName("owner_id")]
    public string? OwnerId { get; set; }
    /// <summary>
    /// 私密类型
    /// </summary>
    [JsonPropertyName("private_type")]
    public int PrivateType { get; set; }
    /// <summary>
    /// 发言权限
    /// </summary>
    [JsonPropertyName("speak_permission")]
    public int SpeakPermission { get; set; }
    /// <summary>
    /// 应用子频道的应用类型
    /// </summary>
    [JsonPropertyName("application_id")]
    public string? ApplicationId { get; set; }
    /// <summary>
    /// 用户拥有的子频道权限
    /// </summary>
    [JsonPropertyName("permissions")]
    public string? Permissions { get; set; }
}

/// <summary>
/// 创建子频道的请求，只传要设置的字段
/// </summary>
public record CreateChannelObj
{
    /// <summary>
    /// 子频道名
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
    /// <summary>
    /// 子频道类型：0 文字、2 语音、4 分组、10005 直播、10006 应用、10007 论坛
    /// </summary>
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Type { get; set; }
    /// <summary>
    /// 子频道子类型
    /// </summary>
    [JsonPropertyName("sub_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SubType { get; set; }
    /// <summary>
    /// 排序值，分组类型必须 >= 2
    /// </summary>
    [JsonPropertyName("position")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Position { get; set; }
    /// <summary>
    /// 所属分组 id
    /// </summary>
    [JsonPropertyName("parent_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ParentId { get; set; }
    /// <summary>
    /// 私密类型
    /// </summary>
    [JsonPropertyName("private_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PrivateType { get; set; }
    /// <summary>
    /// 私密成员 id 列表
    /// </summary>
    [JsonPropertyName("private_user_ids")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? PrivateUserIds { get; set; }
    /// <summary>
    /// 发言权限
    /// </summary>
    [JsonPropertyName("speak_permission")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SpeakPermission { get; set; }
    /// <summary>
    /// 应用子频道 AppID
    /// </summary>
    [JsonPropertyName("application_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApplicationId { get; set; }
}

/// <summary>
/// 修改子频道的请求，只传要改的字段
/// </summary>
public record UpdateChannelObj
{
    /// <summary>
    /// 子频道名
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
    /// <summary>
    /// 排序
    /// </summary>
    [JsonPropertyName("position")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Position { get; set; }
    /// <summary>
    /// 所属分组 id
    /// </summary>
    [JsonPropertyName("parent_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ParentId { get; set; }
    /// <summary>
    /// 私密类型
    /// </summary>
    [JsonPropertyName("private_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PrivateType { get; set; }
    /// <summary>
    /// 发言权限
    /// </summary>
    [JsonPropertyName("speak_permission")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SpeakPermission { get; set; }
}

/// <summary>
/// 频道成员
/// </summary>
public record GuildMemberObj
{
    /// <summary>
    /// 用户信息，只有成员相关接口会填
    /// </summary>
    [JsonPropertyName("user")]
    public QQGuildUserObj? User { get; set; }
    /// <summary>
    /// 频道内昵称
    /// </summary>
    [JsonPropertyName("nick")]
    public string? Nick { get; set; }
    /// <summary>
    /// 身份组 id
    /// </summary>
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }
    /// <summary>
    /// 加入时间，ISO8601
    /// </summary>
    [JsonPropertyName("joined_at")]
    public string? JoinedAt { get; set; }
    /// <summary>
    /// 是否被禁言
    /// </summary>
    [JsonPropertyName("mute")]
    public bool Mute { get; set; }
    /// <summary>
    /// 是否被闭麦
    /// </summary>
    [JsonPropertyName("deaf")]
    public bool Deaf { get; set; }
    /// <summary>
    /// 是否待审核
    /// </summary>
    [JsonPropertyName("pending")]
    public bool Pending { get; set; }
}

/// <summary>
/// 发送子频道消息
/// </summary>
public record SendGuildMessageObj
{
    /// <summary>
    /// 文本内容
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    /// <summary>
    /// 要回复的消息 id
    /// </summary>
    [JsonPropertyName("msg_id")]
    public string? MsgId { get; set; }
    /// <summary>
    /// 要回复的事件 id
    /// </summary>
    [JsonPropertyName("event_id")]
    public string? EventId { get; set; }
    /// <summary>
    /// 引用消息
    /// </summary>
    [JsonPropertyName("message_reference")]
    public MessageReferenceObj? MessageReference { get; set; }
}

/// <summary>
/// 删除频道成员的参数
/// </summary>
public record DeleteGuildMemberObj
{
    /// <summary>
    /// 删除的同时加入黑名单
    /// </summary>
    [JsonPropertyName("add_blacklist")]
    public bool AddBlacklist { get; set; }
    /// <summary>
    /// 删除的同时撤回该成员的消息，只能是 0 / 3 / 7 / 15 / 30 / -1（全部）
    /// </summary>
    [JsonPropertyName("delete_history_msg_days")]
    public int DeleteHistoryMsgDays { get; set; }
}

/// <summary>
/// 子频道消息发送结果
/// </summary>
public record SendGuildMessageResObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }
}

public record MessageMarkdownObj
{
    /// <summary>
    /// Markdown 内容
    /// </summary>
    [JsonPropertyName("content")]
    public string Content { get; set; }
    /// <summary>
    /// 是否校验图片转存结果
    /// </summary>
    [JsonPropertyName("force_verify_image_resource")]
    public bool ForceVerifyImageResource { get; set; }
}

public enum RenderDataStyle : int
{
    /// <summary>
    /// 灰色线框
    /// </summary>
    GrayBorder = 0,
    /// <summary>
    /// 蓝色线框
    /// </summary>
    BlueBorder = 1,
    /// <summary>
    /// 白色背景+红色字体
    /// </summary>
    WhiteBGRedFont = 2,
    /// <summary>
    /// 蓝色背景+白色字体
    /// </summary>
    BlueBGWhiteFont = 3
}

public record RenderDataObj
{
    /// <summary>
    /// 按钮文字，最多 10 字符
    /// </summary>
    [JsonPropertyName("label")]
    public string Label { get; set; }
    /// <summary>
    /// 点击后文字，不传则保持不变
    /// </summary>
    [JsonPropertyName("visited_label")]
    public string? VisitedLabel { get; set; }
    /// <summary>
    /// 按钮样式
    /// </summary>
    [JsonPropertyName("style")]
    public RenderDataStyle Style { get; set; }
}

public enum ActionType : int
{
    /// <summary>
    /// 跳转按钮：http 或 小程序
    /// </summary>
    JumpHttp = 0,
    /// <summary>
    /// 回调按钮：回调后台接口, data 传给后台
    /// </summary>
    CallBack = 1,
    /// <summary>
    /// 指令按钮：自动在输入框插入 @bot data
    /// </summary>
    Command = 2,
}

public enum PermissionType : int
{
    /// <summary>
    /// 指定用户
    /// </summary>
    User = 0,
    /// <summary>
    /// 管理员
    /// </summary>
    Admin = 1,
    /// <summary>
    /// 所有人
    /// </summary>
    All = 2,
}

public record PermissionObj
{
    /// <summary>
    /// 权限类型
    /// </summary>
    [JsonPropertyName("type")]
    public PermissionType Type { get; set; }
    /// <summary>
    /// 有权限的用户 id 的列表
    /// </summary>
    [JsonPropertyName("specify_user_ids")]
    public List<string>? SpecifyUserIds { get; set; }
    /// <summary>
    /// 有权限的身份组 id 的列表（仅频道可用）
    /// </summary>
    [JsonPropertyName("specify_role_ids")]
    public List<string>? SpecifyRoleIds { get; set; }
}

public record ModalObj
{
    /// <summary>
    /// 二次确认的提示文本,如果不为空则会进行二次确认. 注意:最多40个字符, 不能有URL
    /// </summary>
    [JsonPropertyName("content")]
    public string Content { get; set; }
    /// <summary>
    /// 二次确认提示确认按钮中展示的文字,可以为空, 默认为"确认" 注意:最多4个字符
    /// </summary>
    [JsonPropertyName("confirm_text")]
    public string ConfirmText { get; set; }
    /// <summary>
    /// 二次确认提示取消按钮中的文字,可以为空,默认为"取消" 注意:最多4个字符
    /// </summary>
    [JsonPropertyName("cancel_text")]
    public string CancelText { get; set; }
}

public record ActionObj
{
    /// <summary>
    /// 指令类型。QQ 的字段名是 type，写成 style 会被当成跳转按钮
    /// </summary>
    [JsonPropertyName("type")]
    public ActionType Type { get; set; }
    /// <summary>
    /// 操作权限
    /// </summary>
    [JsonPropertyName("permission")]
    public PermissionObj? Permission { get; set; }
    /// <summary>
    /// 回调数据
    /// </summary>
    [JsonPropertyName("data")]
    public string? Data { get; set; }
    /// <summary>
    /// 版本过低时提示文案
    /// </summary>
    [JsonPropertyName("unsupport_tips")]
    public string? UnsupportTips { get; set; }
    /// <summary>
    /// 指令按钮可用，点击按钮后直接自动发送 data，仅单聊可用
    /// </summary>
    [JsonPropertyName("enter")]
    public bool Enter { get; set; }
    /// <summary>
    /// 指令按钮可用，指令是否带引用回复本消息
    /// </summary>
    [JsonPropertyName("reply")]
    public bool Reply { get; set; }
    /// <summary>
    /// 本字段仅在指令按钮下有效，设置后后会忽略 action.enter 配置。 设置为 1 时 ，点击按钮自动唤起启手Q选图器，其他值暂无效果。
    /// </summary>
    [JsonPropertyName("anchor")]
    public int Anchor { get; set; }
    /// <summary>
    /// 用户点击二次确认操作
    /// </summary>
    [JsonPropertyName("modal")]
    public ModalObj Modal { get; set; }
}

public record ButtonObj
{
    /// <summary>
    /// 按钮 ID
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }
    /// <summary>
    /// 分组ID
    /// </summary>
    [JsonPropertyName("group_id")]
    public string GroupId { get; set; }
    /// <summary>
    /// 按钮渲染
    /// </summary>
    [JsonPropertyName("render_data")]
    public RenderDataObj RenderData { get; set; }
    /// <summary>
    /// 按钮点击行为
    /// </summary>
    [JsonPropertyName("action")]
    public ActionObj Action { get; set; }
}

public record RowObj
{
    /// <summary>
    /// 行内按钮，从左到右排列
    /// </summary>
    [JsonPropertyName("buttons")]
    public List<ButtonObj> Buttons { get; set; }
}

public record KeyboardContentObj
{
    /// <summary>
    /// 按钮行列表
    /// </summary>
    [JsonPropertyName("rows")]
    public List<RowObj> Rows { get; set; }
}

public record KeyboardObj
{
    /// <summary>
    /// 内嵌键盘模板 ID
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 自定义键盘布局
    /// </summary>
    [JsonPropertyName("content")]
    public KeyboardContentObj? Content { get; set; }
}
public record MediaInfoObj
{
    /// <summary>
    /// 文件数据
    /// </summary>
    [JsonPropertyName("file_info")]
    public string FileInfo { get; set; }
}

/// <summary>
/// 上传富媒体文件的请求
/// </summary>
public record QQFileUploadObj
{
    /// <summary>
    /// 文件类型，1 是图片
    /// </summary>
    [JsonPropertyName("file_type")]
    public int FileType { get; set; } = 1;
    /// <summary>
    /// 只上传不直接发送
    /// </summary>
    [JsonPropertyName("srv_send_msg")]
    public bool SrvSendMsg { get; set; }
    /// <summary>
    /// 文件内容，base64
    /// </summary>
    [JsonPropertyName("file_data")]
    public string? FileData { get; set; }
    /// <summary>
    /// 文件地址，和 file_data 二选一
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// 上传富媒体文件的结果
/// </summary>
public record QQFileUploadResObj
{
    /// <summary>
    /// 文件信息，发消息时用
    /// </summary>
    [JsonPropertyName("file_info")]
    public string? FileInfo { get; set; }
    /// <summary>
    /// 过期时间
    /// </summary>
    [JsonPropertyName("ttl")]
    public int Ttl { get; set; }
    /// <summary>
    /// 文件 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 错误码
    /// </summary>
    [JsonPropertyName("code")]
    public long? Code { get; set; }
    /// <summary>
    /// 错误信息
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// 申请上传 Markdown 素材图片的请求
/// </summary>
public record QQMediaPrepareObj
{
    /// <summary>
    /// 文件名，带扩展名，和 content_type 要对得上
    /// </summary>
    [JsonPropertyName("file_name")]
    public string FileName { get; set; }
    /// <summary>
    /// 文件大小，字节
    /// </summary>
    [JsonPropertyName("file_size")]
    public long FileSize { get; set; }
    /// <summary>
    /// 图片 MIME 类型
    /// </summary>
    [JsonPropertyName("content_type")]
    public string ContentType { get; set; }
    /// <summary>
    /// 文件内容 MD5，32 位十六进制
    /// </summary>
    [JsonPropertyName("md5")]
    public string Md5 { get; set; }
    /// <summary>
    /// 文件内容 SHA1，40 位十六进制
    /// </summary>
    [JsonPropertyName("sha1")]
    public string Sha1 { get; set; }
}

/// <summary>
/// 申请上传 Markdown 素材图片的结果
/// </summary>
public record QQMediaPrepareResObj
{
    /// <summary>
    /// 上传任务 id，4 小时内有效
    /// </summary>
    [JsonPropertyName("upload_id")]
    public string? UploadId { get; set; }
    /// <summary>
    /// 预签名地址，PUT 二进制上去
    /// </summary>
    [JsonPropertyName("presigned_url")]
    public string? PresignedUrl { get; set; }
    /// <summary>
    /// 预签名地址有效期，秒
    /// </summary>
    [JsonPropertyName("expires_in")]
    public uint ExpiresIn { get; set; }
    /// <summary>
    /// 错误码
    /// </summary>
    [JsonPropertyName("code")]
    public long? Code { get; set; }
    /// <summary>
    /// 错误信息
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// 完成 Markdown 素材图片上传的请求
/// </summary>
public record QQMediaCompleteObj
{
    /// <summary>
    /// 申请上传时拿到的任务 id
    /// </summary>
    [JsonPropertyName("upload_id")]
    public string UploadId { get; set; }
    /// <summary>
    /// 上传返回的 ETag，也就是文件 MD5
    /// </summary>
    [JsonPropertyName("md5")]
    public string Md5 { get; set; }
}

/// <summary>
/// 素材库里的一张图
/// </summary>
public record QQMediaImageObj
{
    /// <summary>
    /// 图片 id，删除时用
    /// </summary>
    [JsonPropertyName("image_id")]
    public string? ImageId { get; set; }
    /// <summary>
    /// Markdown 引用链接
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    /// <summary>
    /// 上传时的文件名
    /// </summary>
    [JsonPropertyName("file_name")]
    public string? FileName { get; set; }
    /// <summary>
    /// 上传时间（Unix 秒）
    /// </summary>
    [JsonPropertyName("created_at")]
    public long CreatedAt { get; set; }
    /// <summary>
    /// 过期时间（Unix 秒）
    /// </summary>
    [JsonPropertyName("expires_at")]
    public long ExpiresAt { get; set; }
}

/// <summary>
/// 素材图片列表
/// </summary>
public record QQMediaListObj
{
    /// <summary>
    /// 本页图片
    /// </summary>
    [JsonPropertyName("images")]
    public List<QQMediaImageObj>? Images { get; set; }
    /// <summary>
    /// 下一页游标，空表示末页
    /// </summary>
    [JsonPropertyName("next_cursor")]
    public string? NextCursor { get; set; }
    /// <summary>
    /// 当前有效图片总数
    /// </summary>
    [JsonPropertyName("total")]
    public long Total { get; set; }
}

/// <summary>
/// 完成 Markdown 素材图片上传的结果
/// </summary>
public record QQMediaCompleteResObj
{
    /// <summary>
    /// 图片 id，删除时用
    /// </summary>
    [JsonPropertyName("image_id")]
    public string? ImageId { get; set; }
    /// <summary>
    /// Markdown 引用链接，qqbot-media://image/v1/xxx
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    /// <summary>
    /// 滑动有效期，秒
    /// </summary>
    [JsonPropertyName("ttl")]
    public uint Ttl { get; set; }
    /// <summary>
    /// 临时预览地址
    /// </summary>
    [JsonPropertyName("preview_url")]
    public string? PreviewUrl { get; set; }
    /// <summary>
    /// 错误码
    /// </summary>
    [JsonPropertyName("code")]
    public long? Code { get; set; }
    /// <summary>
    /// 错误信息
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public record MessageReferenceObj
{
    /// <summary>
    /// 被引用消息 ID
    /// </summary>
    [JsonPropertyName("message_id")]
    public string MessageId { get; set; }
}

public record CardObj
{
    /// <summary>
    /// 标题 1-50字符
    /// </summary>
    [JsonPropertyName("title")]
    public string Title { get; set; }
    /// <summary>
    /// 描述 1-200字符
    /// </summary>
    [JsonPropertyName("description")]
    public string Description { get; set; }
    /// <summary>
    /// 链接 https开头 不超过1024字符
    /// </summary>
    [JsonPropertyName("url")]
    public string Url { get; set; }
    /// <summary>
    /// 图片链接 https开头 不超过1024字符
    /// </summary>
    [JsonPropertyName("pic_url")]
    public string PicUrl { get; set; }
}

public record MessageCardObj
{
    /// <summary>
    /// 卡片类型
    /// tuwen： 图文卡片
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "tuwen";
    [JsonPropertyName("content")]
    public CardObj Content { get; set; }
}

public record SendGroupMessageObj
{
    /// <summary>
    /// 消息类型
    /// </summary>
    [JsonPropertyName("msg_type")]
    public int MsgType { get; set; }
    /// <summary>
    /// 被动回复的消息 ID
    /// </summary>
    [JsonPropertyName("msg_id")]
    public string? MsgId { get; set; }
    /// <summary>
    /// 被动回复的事件 ID
    /// </summary>
    [JsonPropertyName("event_id")]
    public string? EventId { get; set; }
    /// <summary>
    /// 回复消息的序号
    /// </summary>
    [JsonPropertyName("msg_seq")]
    public int MsgSeq { get; set; }
    /// <summary>
    /// 引用回复
    /// </summary>
    [JsonPropertyName("message_reference")]
    public MessageReferenceObj? MessageReference { get; set; }
    /// <summary>
    /// 富媒体消息
    /// </summary>
    [JsonPropertyName("media")]
    public MediaInfoObj? Media { get; set; }
    /// <summary>
    /// 图文卡片
    /// </summary>
    [JsonPropertyName("card")]
    public MessageCardObj? Card { get; set; }
    /// <summary>
    /// 文本内容
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    /// <summary>
    /// Markdown 消息
    /// </summary>
    [JsonPropertyName("markdown")]
    public MessageMarkdownObj? Markdown { get; set; }
    /// <summary>
    /// 内嵌键盘
    /// </summary>
    [JsonPropertyName("keyboard")]
    public KeyboardObj? Keyboard { get; set; }
}

public record SendGroupMessageResObj
{
    public record MessageExtInfoObj
    {
        [JsonPropertyName("ext_info")]
        public string RefIdx { get; set; }
    }

    [JsonPropertyName("id")]
    public string Id { get; set; }
    [JsonPropertyName("timestamp")]
    public string TimeStamp { get; set; }
    [JsonPropertyName("ext_info")]
    public MessageExtInfoObj ExtInfo { get; set; }
}

public record GroupInfoObj
{
    /// <summary>
    /// 群 OpenID
    /// </summary>
    [JsonPropertyName("group_openid")]
    public string GroupOpenId { get; set; }
    /// <summary>
    /// 群名称
    /// </summary>
    [JsonPropertyName("group_name")]
    public string GroupName { get; set; }
    /// <summary>
    /// 群简介
    /// </summary>
    [JsonPropertyName("group_finger_memo")]
    public string GroupFingerMemo { get; set; }
    /// <summary>
    /// 群分类
    /// </summary>
    [JsonPropertyName("group_class_text")]
    public string GroupClassText { get; set; }
    /// <summary>
    /// 群标签列表
    /// </summary>
    [JsonPropertyName("group_tags")]
    public List<string> GroupTags { get; set; }
    /// <summary>
    /// 群成员人数
    /// </summary>
    [JsonPropertyName("group_member_num")]
    public string GroupMemberNum { get; set; }
    /// <summary>
    /// 跨应用关联群openid，当绑定了3方应用时有效
    /// </summary>
    [JsonPropertyName("union_group_openid")]
    public List<string> UnionGroupOpenid { get; set; }
}

public record GroupBotInfoObj
{
    /// <summary>
    /// 机器人的 openid
    /// </summary>
    [JsonPropertyName("member_openid")]
    public string MemberOpenid { get; set; }
    /// <summary>
    /// 入群时间戳（RFC3339格式）
    /// </summary>
    [JsonPropertyName("joined_at")]
    public string JoinedAt { get; set; }
    /// <summary>
    /// 是否接收主动推送
    /// </summary>
    [JsonPropertyName("allow_proactive_msg")]
    public bool AllowProactiveMsg { get; set; }
    /// <summary>
    /// 接受消息的类型：群内接收消息的设置<br\>
    /// all、only_mention、mention_and_context
    /// </summary>
    [JsonPropertyName("recv_msg_setting")]
    public string RecvMsgSetting { get; set; }
    /// <summary>
    /// 群成员角色 <br\>
    /// member-普通成员，owner-群主，admin-管理员
    /// </summary>
    [JsonPropertyName("member_role")]
    public string MemberRole { get; set; }
}

public record GroupJoinRequestListObj
{
    /// <summary>
    /// 下一页游标，空串表示已到末页
    /// </summary>
    [JsonPropertyName("next_cursor")]
    public string NextCursor { get; set; }
    /// <summary>
    /// 入群申请列表
    /// </summary>
    [JsonPropertyName("list")]
    public List<JoinRequestObj> List { get; set; }
}

public record ReviewQAObj
{
    /// <summary>
    /// 管理员设置的问题
    /// </summary>
    [JsonPropertyName("question")]
    public string Question { get; set; }
    /// <summary>
    /// 申请人填写的答案
    /// </summary>
    [JsonPropertyName("answer")]
    public string Answer { get; set; }
}

public record VerifyInfoObj
{
    /// <summary>
    /// 入群验证方式<br/>
    /// verify_message / admin_review_qa
    /// </summary>
    [JsonPropertyName("method")]
    public string Method { get; set; }
    /// <summary>
    /// 验证消息内容；仅 auth_type=verify_message 时可能携带
    /// </summary>
    [JsonPropertyName("verify_message")]
    public string VerifyMessage { get; set; }
    /// <summary>
    /// 问答列表；仅 auth_type=admin_review_qa 时可能携带
    /// </summary>
    [JsonPropertyName("review_qa_list")]
    public List<ReviewQAObj> ReviewQaList { get; set; }
}

public record JoinRequestObj
{
    /// <summary>
    /// 申请ID,需要在申请接口回传
    /// </summary>
    [JsonPropertyName("join_request_id")]
    public string JoinRequestId { get; set; }
    /// <summary>
    /// 安全提示语<br/>
    /// 可疑消息直接返回 warning_tips<br/>
    /// 普通消息命中 sec_risk_rules 时返回 top_tips<br/>
    /// </summary>
    [JsonPropertyName("risk_tips")]
    public string RiskTips { get; set; }
    /// <summary>
    /// 用户在应用/开放平台下的统一标识
    /// </summary>
    [JsonPropertyName("union_openid")]
    public string UnionOpenid { get; set; }
    /// <summary>
    /// 申请人 openid
    /// </summary>
    [JsonPropertyName("member_openid")]
    public string MemberOpenid { get; set; }
    /// <summary>
    /// 申请人 openid
    /// </summary>
    [JsonPropertyName("username")]
    public string Username { get; set; }
    /// <summary>
    /// 申请时间戳（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("apply_at")]
    public string ApplyAt { get; set; }
    /// <summary>
    /// 申请来源<br/>
    /// self_apply 主动申请，invited 被邀请
    /// </summary>
    [JsonPropertyName("apply_source")]
    public string ApplySource { get; set; }
    /// <summary>
    /// 邀请人 openid（apply_source=invited 时有效）
    /// </summary>
    [JsonPropertyName("invited_by")]
    public string InvitedBy { get; set; }
    /// <summary>
    /// 是否为机器人账号
    /// </summary>
    [JsonPropertyName("bot")]
    public bool Bot { get; set; }
    /// <summary>
    /// 用户入群验证方式
    /// </summary>
    [JsonPropertyName("verify_info")]
    public VerifyInfoObj VerifyInfo { get; set; }
}

public record ApprovalJoinRequestObj
{
    /// <summary>
    /// 审批动作：approve 通过，decline 拒绝
    /// </summary>
    [JsonPropertyName("op")]
    public string Op { get; set; }
    /// <summary>
    /// 申请ID
    /// </summary>
    [JsonPropertyName("join_request_id")]
    public string? JoinRequestId { get; set; }
    /// <summary>
    /// 拒绝理由，op=decline 时可填
    /// </summary>
    [JsonPropertyName("reject_reason")]
    public string? RejectReason { get; set; }
    /// <summary>
    /// 是否同时加入群黑名单，默认 false, action=decline 时可填
    /// </summary>
    [JsonPropertyName("add_to_member_blacklist")]
    public bool? AddToMemberBlacklist { get; set; }
}

public record MuteScheduleRuleObj
{
    /// <summary>
    /// 任务ID，用于标记此定时禁言任务
    /// </summary>
    [JsonPropertyName("task_id")]
    public string TaskId { get; set; }
    /// <summary>
    /// 禁言开始时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("start_at")]
    public string StartAt { get; set; }
    /// <summary>
    /// 禁言结束时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("end_at")]
    public string EndAt { get; set; }
    /// <summary>
    /// 此规则是否启用
    /// </summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }
}

public record MuteRecurringRuleObj
{
    /// <summary>
    /// 任务ID，用于标记此周期禁言规则
    /// </summary>
    [JsonPropertyName("task_id")]
    public string TaskId { get; set; }
    /// <summary>
    /// 生效星期几列表，取值 1~7（1=周一，7=周日），可多选
    /// </summary>
    [JsonPropertyName("weekdays")]
    public List<int> Weekdays { get; set; }
    /// <summary>
    /// 时段开始时间，格式 HH:mm（北京时间）
    /// </summary>
    [JsonPropertyName("start_time")]
    public string StartTime { get; set; }
    /// <summary>
    /// 时段结束时间，格式 HH:mm（北京时间）；若小于 start_time 表示跨天到次日
    /// </summary>
    [JsonPropertyName("end_time")]
    public string EndTime { get; set; }
    /// <summary>
    /// 此规则是否启用
    /// </summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }
}

public record GlobalMuteRuleObj
{
    /// <summary>
    /// 全员禁言模式<br/>
    /// none 未开启，always 始终禁言，schedule 定时禁言(定时和周期性)
    /// </summary>
    [JsonPropertyName("mode")]
    public string Mode { get; set; }
    /// <summary>
    /// 定时禁言规则列表（可包含多条）
    /// </summary>
    [JsonPropertyName("schedule_rules")]
    public List<MuteScheduleRuleObj> ScheduleRules { get; set; }
    /// <summary>
    /// 周期禁言规则列表（可包含多条）
    /// </summary>
    [JsonPropertyName("recurring_rules")]
    public List<MuteRecurringRuleObj> RecurringRules { get; set; }
}

public record MemberMuteStateObj
{
    /// <summary>
    /// 被禁言成员的 openid
    /// </summary>
    [JsonPropertyName("member_openid")]
    public string MemberOpenid { get; set; }
    /// <summary>
    /// 禁言到期时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("mute_expire_at")]
    public string MuteExpireAt { get; set; }
    /// <summary>
    /// 被禁言成员的昵称
    /// </summary>
    [JsonPropertyName("username")]
    public string Username { get; set; }
    /// <summary>
    /// 用户在应用/开放平台下的统一标识（如有）
    /// </summary>
    [JsonPropertyName("union_openid")]
    public string? UnionOpenid { get; set; }
}

public record GroupRestrictChatSettingObj
{
    /// <summary>
    /// 群级禁言规则（全员禁言配置）
    /// </summary>
    [JsonPropertyName("global_rule")]
    public GlobalMuteRuleObj GlobalRule { get; set; }
    /// <summary>
    /// 当前处于禁言中的用户列表（不含已过期）
    /// </summary>
    [JsonPropertyName("members")]
    public List<MemberMuteStateObj> Members { get; set; }
}

public record SetMemberMuteStateObj
{
    /// <summary>
    /// 操作类型：add 增加禁言，update 更新禁言到期时间，del 解除禁言
    /// </summary>
    [JsonPropertyName("op")]
    public string Op { get; set; }
    /// <summary>
    /// 注意：增加/更新时，只能操作普通成员，不能操作群主，管理员，机器人 被禁言成员的 openid
    /// </summary>
    [JsonPropertyName("member_openid")]
    public string MemberOpenid { get; set; }
    /// <summary>
    /// 禁言到期时间（RFC3339 格式）；op=del 时可传空串表示立即解除禁言
    /// </summary>
    [JsonPropertyName("mute_expire_at")]
    public string MuteExpireAt { get; set; }
}

public record SendGroupRestrictChatSettingObj
{
    /// <summary>
    /// 用户禁言列表；每项通过 op 控制增/改/删， 单次设置不能超过 20 个
    /// </summary>
    [JsonPropertyName("members")]
    public List<SetMemberMuteStateObj> Members { get; set; }
}

public record JoinApprovalStrategyObj
{
    /// <summary>
    /// 策略 ID
    /// </summary>
    [JsonPropertyName("strategy_id")]
    public string StrategyId { get; set; }
    /// <summary>
    /// 关联的群 openid 列表（创建时使用 group_openids 时返回）
    /// </summary>
    [JsonPropertyName("group_openids")]
    public List<string> GroupOpenids { get; set; }
    /// <summary>
    /// 关联的 QQ 群号列表（创建时使用 group_ids 时返回）
    /// </summary>
    [JsonPropertyName("group_ids")]
    public List<ulong> GroupIds { get; set; }
    /// <summary>
    /// 白名单中的号码数量（估算，可能存在少量误差）
    /// </summary>
    [JsonPropertyName("whitelist_user_count")]
    public int WhitelistUserCount { get; set; }
    /// <summary>
    /// 策略是否启用<br/>
    /// on-启用 off-关闭
    /// </summary>
    [JsonPropertyName("is_enable")]
    public string IsEnable { get; set; }
    /// <summary>
    /// 过期时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("expire_at")]
    public string ExpireAt { get; set; }
    /// <summary>
    /// 创建时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; }
    /// <summary>
    /// 最近更新时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("updated_at")]
    public string UpdatedAt { get; set; }
    /// <summary>
    /// 策略备注
    /// </summary>
    [JsonPropertyName("remark")]
    public string Remark { get; set; }
}

public record JoinApprovalStrategyListObj
{
    /// <summary>
    /// 下一页游标，空串表示已到末页
    /// </summary>
    [JsonPropertyName("next_cursor")]
    public string NextCursor { get; set; }
    /// <summary>
    /// 生效中的策略列表
    /// </summary>
    [JsonPropertyName("strategies")]
    public List<JoinApprovalStrategyObj> Strategies { get; set; }
}

public record CreateJoinApprovalStrategyObj
{
    /// <summary>
    /// 是否启用策略<br/>
    /// on-启用 off-关闭，默认 on
    /// </summary>
    [JsonPropertyName("is_enable")]
    public string IsEnable { get; set; }
    /// <summary>
    /// group_openids 与 group_ids 二选一必填，同时传入或均未传入均返回错误 关联的群 openid 列表，最多 100 个；与 group_ids 互斥
    /// </summary>
    [JsonPropertyName("group_openids")]
    public List<string> GroupOpenids { get; set; }
    /// <summary>
    /// 关联的 QQ 群号列表（uint64），最多 100 个；与 group_openids 互斥
    /// </summary>
    [JsonPropertyName("group_ids")]
    public List<ulong> GroupIds { get; set; }
    /// <summary>
    /// 过期时间（RFC3339 格式）；不传默认一年过期
    /// </summary>
    [JsonPropertyName("expire_at")]
    public string ExpireAt { get; set; }
    /// <summary>
    /// 策略备注，最多 255 个汉字，不必填
    /// </summary>
    [JsonPropertyName("remark")]
    public string Remark { get; set; }
}

public record JoinApprovalStrategyArg
{
    /// <summary>
    /// 分页游标，首次请求可不传或传空串
    /// </summary>
    [JsonPropertyName("cursor")]
    public string Cursor { get; set; }
    /// <summary>
    /// 单页数量，默认 20，最大 50
    /// </summary>
    [JsonPropertyName("limit")]
    public int Limit { get; set; }
}

public record CreateJoinApprovalStrategyResObj
{
    /// <summary>
    /// 服务端生成的策略 ID
    /// </summary>
    [JsonPropertyName("strategy_id")]
    public string StrategyId { get; set; }
    /// <summary>
    /// 是否启用策略<br/>
    /// on-启用 off-关闭，默认 on
    /// </summary>
    [JsonPropertyName("is_enable")]
    public string IsEnable { get; set; }
    /// <summary>
    /// 过期时间（RFC3339 格式）；不传默认一年过期
    /// </summary>
    [JsonPropertyName("expire_at")]
    public string ExpireAt { get; set; }
}

public record GroupActionObj
{
    /// <summary>
    /// 操作类型：add 新增关联群，del 删除关联群
    /// </summary>
    [JsonPropertyName("op")]
    public string Op { get; set; }
    /// <summary>
    /// 待操作的群 openid 列表；与 group_ids 互斥
    /// </summary>
    [JsonPropertyName("group_openids")]
    public List<string> GroupOpenids { get; set; }
    /// <summary>
    /// 待操作的 QQ 群号列表（uint64）；与 group_openids 互斥
    /// </summary>
    [JsonPropertyName("group_ids")]
    public List<ulong> GroupIds { get; set; }
}

public record EditJoinApprovalStrategyObj
{
    /// <summary>
    /// 是否启用策略<br/>
    /// on-启用 off-关闭，默认 on
    /// </summary>
    [JsonPropertyName("is_enable")]
    public string? IsEnable { get; set; }
    /// <summary>
    /// 过期时间（RFC3339 格式）；不传默认一年过期
    /// </summary>
    [JsonPropertyName("expire_at")]
    public string? ExpireAt { get; set; }
    /// <summary>
    /// 策略备注，最多 255 个汉字，不必填
    /// </summary>
    [JsonPropertyName("remark")]
    public string? Remark { get; set; }
    /// <summary>
    /// 关联群增删操作；群标识形式须与创建时一致
    /// </summary>
    public GroupActionObj? GroupAction { get; set; }
}

public record EditJoinApprovalStrategyResObj
{
    /// <summary>
    /// 是否启用策略<br/>
    /// on-启用 off-关闭，默认 on
    /// </summary>
    [JsonPropertyName("is_enable")]
    public string IsEnable { get; set; }
    /// <summary>
    /// 过期时间（RFC3339 格式）；不传默认一年过期
    /// </summary>
    [JsonPropertyName("expire_at")]
    public string ExpireAt { get; set; }
}

public record EditJoinApprovalStrategyWhitelistObj
{
    /// <summary>
    /// 操作类型：add 新增号码，del 删除号码
    /// </summary>
    [JsonPropertyName("op")]
    public string Op { get; set; }
    /// <summary>
    /// QQ 号码列表，单次最多 10000 个；使用字符串类型避免 JS 精度问题
    /// </summary>
    public List<string> WhitelistUsers { get; set; }
}

public record EditJoinApprovalStrategyWhitelistResObj
{
    /// <summary>
    /// 策略 ID
    /// </summary>
    [JsonPropertyName("strategy_id")]
    public string StrategyId { get; set; }
    /// <summary>
    /// 操作后策略当前白名单号码数（估算）
    /// </summary>
    [JsonPropertyName("whitelist_user_count")]
    public int WhitelistUserCount { get; set; }
    /// <summary>
    /// 策略更新时间（RFC3339 格式）
    /// </summary>
    [JsonPropertyName("updated_at")]
    public string UpdatedAt { get; set; }
}

/// <summary>
/// 频道身份组
/// </summary>
public record RoleObj
{
    /// <summary>
    /// 身份组 id
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    /// <summary>
    /// 名称
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    /// <summary>
    /// ARGB 颜色值转换后的十进制数
    /// </summary>
    [JsonPropertyName("color")]
    public uint Color { get; set; }
    /// <summary>
    /// 是否在成员列表中单独展示：0 否，1 是
    /// </summary>
    [JsonPropertyName("hoist")]
    public uint Hoist { get; set; }
    /// <summary>
    /// 人数
    /// </summary>
    [JsonPropertyName("number")]
    public uint Number { get; set; }
    /// <summary>
    /// 成员上限
    /// </summary>
    [JsonPropertyName("member_limit")]
    public uint MemberLimit { get; set; }
}

/// <summary>
/// 频道身份组列表
/// </summary>
public record GuildRolesResObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("roles")]
    public List<RoleObj>? Roles { get; set; }
    /// <summary>
    /// 身份组数量上限
    /// </summary>
    [JsonPropertyName("role_num_limit")]
    public string? RoleNumLimit { get; set; }
}

/// <summary>
/// 创建 / 修改身份组
/// </summary>
public record RoleEditObj
{
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
    [JsonPropertyName("color")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public uint? Color { get; set; }
    [JsonPropertyName("hoist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Hoist { get; set; }
}

/// <summary>
/// 创建身份组的结果
/// </summary>
public record CreateRoleResObj
{
    [JsonPropertyName("role_id")]
    public string? RoleId { get; set; }
    [JsonPropertyName("role")]
    public RoleObj? Role { get; set; }
}

/// <summary>
/// 修改身份组的结果
/// </summary>
public record UpdateRoleResObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("role_id")]
    public string? RoleId { get; set; }
    [JsonPropertyName("role")]
    public RoleObj? Role { get; set; }
}

/// <summary>
/// 只带子频道 id 的对象
/// </summary>
public record ChannelIdObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

/// <summary>
/// 身份组成员操作里的子频道
/// </summary>
public record RoleChannelObj
{
    [JsonPropertyName("channel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChannelIdObj? Channel { get; set; }
}

/// <summary>
/// 子频道权限
/// </summary>
public record ChannelPermissionsObj
{
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
    [JsonPropertyName("role_id")]
    public string? RoleId { get; set; }
    /// <summary>
    /// 字符串形式的权限位图
    /// </summary>
    [JsonPropertyName("permissions")]
    public string? Permissions { get; set; }
}

/// <summary>
/// 修改子频道权限
/// </summary>
public record ChannelPermissionEditObj
{
    /// <summary>
    /// 要赋予的权限位图
    /// </summary>
    [JsonPropertyName("add")]
    public string Add { get; set; } = "0";
    /// <summary>
    /// 要删除的权限位图
    /// </summary>
    [JsonPropertyName("remove")]
    public string Remove { get; set; } = "0";
}

/// <summary>
/// 频道禁言
/// </summary>
public record GuildMuteObj
{
    /// <summary>
    /// 禁言到期时间戳（秒），和 mute_seconds 同时赋值时以它为准
    /// </summary>
    [JsonPropertyName("mute_end_timestamp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MuteEndTimestamp { get; set; }
    /// <summary>
    /// 禁言多少秒
    /// </summary>
    [JsonPropertyName("mute_seconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MuteSeconds { get; set; }
}

/// <summary>
/// 批量禁言
/// </summary>
public record GuildMultiMuteObj
{
    [JsonPropertyName("mute_end_timestamp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MuteEndTimestamp { get; set; }
    [JsonPropertyName("mute_seconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MuteSeconds { get; set; }
    /// <summary>
    /// 要禁言的成员 id 列表
    /// </summary>
    [JsonPropertyName("user_ids")]
    public List<string> UserIds { get; set; } = [];
}

/// <summary>
/// 频道消息设置
/// </summary>
public record MessageSettingObj
{
    [JsonPropertyName("disable_create_dm")]
    public string? DisableCreateDm { get; set; }
    [JsonPropertyName("disable_push_msg")]
    public string? DisablePushMsg { get; set; }
    [JsonPropertyName("channel_ids")]
    public List<string>? ChannelIds { get; set; }
    [JsonPropertyName("channel_push_max_num")]
    public uint ChannelPushMaxNum { get; set; }
}

/// <summary>
/// 接口权限
/// </summary>
public record ApiPermissionObj
{
    [JsonPropertyName("path")]
    public string? Path { get; set; }
    [JsonPropertyName("method")]
    public string? Method { get; set; }
    [JsonPropertyName("desc")]
    public string? Desc { get; set; }
    [JsonPropertyName("auth_status")]
    public int AuthStatus { get; set; }
}

/// <summary>
/// 接口权限列表
/// </summary>
public record ApiPermissionListObj
{
    [JsonPropertyName("apis")]
    public List<ApiPermissionObj>? Apis { get; set; }
}

/// <summary>
/// 接口权限需求标识
/// </summary>
public record ApiPermissionDemandIdentifyObj
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = "";
    [JsonPropertyName("method")]
    public string Method { get; set; } = "";
}

/// <summary>
/// 申请接口权限
/// </summary>
public record ApiPermissionDemandObj
{
    /// <summary>
    /// 授权链接发送的子频道 id
    /// </summary>
    [JsonPropertyName("channel_id")]
    public string ChannelId { get; set; } = "";
    [JsonPropertyName("api_identify")]
    public ApiPermissionDemandIdentifyObj ApiIdentify { get; set; } = new();
    /// <summary>
    /// 申请理由
    /// </summary>
    [JsonPropertyName("desc")]
    public string Desc { get; set; } = "";
}

/// <summary>
/// 推荐子频道
/// </summary>
public record RecommendChannelObj
{
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("introduce")]
    public string? Introduce { get; set; }
}

/// <summary>
/// 频道公告
/// </summary>
public record AnnounceObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("message_id")]
    public string? MessageId { get; set; }
    /// <summary>
    /// 0 成员公告，1 欢迎公告
    /// </summary>
    [JsonPropertyName("announces_type")]
    public uint AnnouncesType { get; set; }
    [JsonPropertyName("recommend_channels")]
    public List<RecommendChannelObj>? RecommendChannels { get; set; }
}

/// <summary>
/// 创建频道公告
/// </summary>
public record AnnounceCreateObj
{
    [JsonPropertyName("message_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MessageId { get; set; }
    [JsonPropertyName("channel_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChannelId { get; set; }
    [JsonPropertyName("announces_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public uint? AnnouncesType { get; set; }
    [JsonPropertyName("recommend_channels")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RecommendChannelObj>? RecommendChannels { get; set; }
}

/// <summary>
/// 创建子频道公告
/// </summary>
public record ChannelAnnounceCreateObj
{
    [JsonPropertyName("message_id")]
    public string MessageId { get; set; } = "";
}

/// <summary>
/// 精华消息
/// </summary>
public record PinsMessageObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("message_ids")]
    public List<string>? MessageIds { get; set; }
}

/// <summary>
/// 日程
/// </summary>
public record ScheduleObj
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("description")]
    public string? Description { get; set; }
    /// <summary>
    /// 开始时间戳（毫秒）
    /// </summary>
    [JsonPropertyName("start_timestamp")]
    public string? StartTimestamp { get; set; }
    /// <summary>
    /// 结束时间戳（毫秒）
    /// </summary>
    [JsonPropertyName("end_timestamp")]
    public string? EndTimestamp { get; set; }
    [JsonPropertyName("creator")]
    public GuildMemberObj? Creator { get; set; }
    /// <summary>
    /// 日程开始时跳转到的子频道 id
    /// </summary>
    [JsonPropertyName("jump_channel_id")]
    public string? JumpChannelId { get; set; }
    /// <summary>
    /// 提醒类型：0 不提醒、1 开始提醒、2 提前 5 分钟、3 提前 15、4 提前 30、5 提前 60
    /// </summary>
    [JsonPropertyName("remind_type")]
    public string? RemindType { get; set; }
}

/// <summary>
/// 创建 / 修改日程的请求
/// </summary>
public record ScheduleWrapObj
{
    [JsonPropertyName("schedule")]
    public ScheduleObj Schedule { get; set; } = new();
}

/// <summary>
/// 子频道在线人数
/// </summary>
public record OnlineNumsObj
{
    [JsonPropertyName("online_nums")]
    public int OnlineNums { get; set; }
}

/// <summary>
/// 论坛主帖
/// </summary>
public record ThreadInfoObj
{
    [JsonPropertyName("thread_id")]
    public string? ThreadId { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("content")]
    public string? Content { get; set; }
    [JsonPropertyName("date_time")]
    public string? DateTime { get; set; }
}

/// <summary>
/// 论坛帖子
/// </summary>
public record ThreadObj
{
    [JsonPropertyName("guild_id")]
    public string? GuildId { get; set; }
    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }
    [JsonPropertyName("author_id")]
    public string? AuthorId { get; set; }
    [JsonPropertyName("thread_info")]
    public ThreadInfoObj? ThreadInfo { get; set; }
}

/// <summary>
/// 帖子列表
/// </summary>
public record ThreadListObj
{
    [JsonPropertyName("threads")]
    public List<ThreadObj>? Threads { get; set; }
    /// <summary>
    /// 是否拉取完毕：0 否，1 是
    /// </summary>
    [JsonPropertyName("is_finish")]
    public uint IsFinish { get; set; }
}

/// <summary>
/// 帖子详情
/// </summary>
public record ThreadDetailObj
{
    [JsonPropertyName("thread")]
    public ThreadInfoObj? Thread { get; set; }
}

/// <summary>
/// 发帖
/// </summary>
public record CreateThreadObj
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = "";
    [JsonPropertyName("content")]
    public string Content { get; set; } = "";
    /// <summary>
    /// 1 普通文本，2 HTML，3 Markdown，4 JSON
    /// </summary>
    [JsonPropertyName("format")]
    public uint Format { get; set; } = 1;
}

/// <summary>
/// 发帖结果
/// </summary>
public record CreateThreadResObj
{
    [JsonPropertyName("task_id")]
    public string? TaskId { get; set; }
    [JsonPropertyName("create_time")]
    public string? CreateTime { get; set; }
}

/// <summary>
/// 音频控制
/// </summary>
public record AudioControlObj
{
    [JsonPropertyName("audio_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AudioUrl { get; set; }
    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }
    /// <summary>
    /// 0 开始、1 暂停、2 继续、3 停止
    /// </summary>
    [JsonPropertyName("status")]
    public int Status { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppAccessTokenObj))]
[JsonSerializable(typeof(AppAccessTokenResObj))]
[JsonSerializable(typeof(SendGroupMessageObj))]
[JsonSerializable(typeof(SendGroupMessageResObj))]
[JsonSerializable(typeof(QQGroupMessageObj))]
[JsonSerializable(typeof(QQFileUploadObj))]
[JsonSerializable(typeof(QQFileUploadResObj))]
[JsonSerializable(typeof(QQMediaPrepareObj))]
[JsonSerializable(typeof(QQMediaPrepareResObj))]
[JsonSerializable(typeof(QQMediaCompleteObj))]
[JsonSerializable(typeof(QQMediaCompleteResObj))]
[JsonSerializable(typeof(QQMediaImageObj))]
[JsonSerializable(typeof(QQMediaListObj))]
[JsonSerializable(typeof(KeyboardObj))]
[JsonSerializable(typeof(QQC2CMessageObj))]
[JsonSerializable(typeof(QQGroupEventObj))]
[JsonSerializable(typeof(QQFriendEventObj))]
[JsonSerializable(typeof(QQGuildEventObj))]
[JsonSerializable(typeof(QQGuildMessageObj))]
[JsonSerializable(typeof(BotInfoObj))]
[JsonSerializable(typeof(GatewayResObj))]
[JsonSerializable(typeof(GuildListObj))]
[JsonSerializable(typeof(List<GuildInfoObj>))]
[JsonSerializable(typeof(GenerateUrlLinkObj))]
[JsonSerializable(typeof(GenerateUrlLinkResObj))]
[JsonSerializable(typeof(UserInfoObj))]
[JsonSerializable(typeof(ChannelInfoObj))]
[JsonSerializable(typeof(CreateChannelObj))]
[JsonSerializable(typeof(UpdateChannelObj))]
[JsonSerializable(typeof(List<ChannelInfoObj>))]
[JsonSerializable(typeof(GuildMemberObj))]
[JsonSerializable(typeof(List<GuildMemberObj>))]
[JsonSerializable(typeof(SendGuildMessageObj))]
[JsonSerializable(typeof(DeleteGuildMemberObj))]
[JsonSerializable(typeof(SendGuildMessageResObj))]
[JsonSerializable(typeof(GuildRolesResObj))]
[JsonSerializable(typeof(RoleEditObj))]
[JsonSerializable(typeof(CreateRoleResObj))]
[JsonSerializable(typeof(UpdateRoleResObj))]
[JsonSerializable(typeof(RoleChannelObj))]
[JsonSerializable(typeof(ChannelPermissionsObj))]
[JsonSerializable(typeof(ChannelPermissionEditObj))]
[JsonSerializable(typeof(GuildMuteObj))]
[JsonSerializable(typeof(GuildMultiMuteObj))]
[JsonSerializable(typeof(MessageSettingObj))]
[JsonSerializable(typeof(ApiPermissionListObj))]
[JsonSerializable(typeof(ApiPermissionDemandObj))]
[JsonSerializable(typeof(AnnounceObj))]
[JsonSerializable(typeof(AnnounceCreateObj))]
[JsonSerializable(typeof(ChannelAnnounceCreateObj))]
[JsonSerializable(typeof(PinsMessageObj))]
[JsonSerializable(typeof(ScheduleObj))]
[JsonSerializable(typeof(ScheduleWrapObj))]
[JsonSerializable(typeof(List<ScheduleObj>))]
[JsonSerializable(typeof(ThreadListObj))]
[JsonSerializable(typeof(ThreadDetailObj))]
[JsonSerializable(typeof(CreateThreadObj))]
[JsonSerializable(typeof(CreateThreadResObj))]
[JsonSerializable(typeof(AudioControlObj))]
[JsonSerializable(typeof(OnlineNumsObj))]
[JsonSerializable(typeof(GroupInfoObj))]
[JsonSerializable(typeof(GroupBotInfoObj))]
[JsonSerializable(typeof(GroupJoinRequestListObj))]
[JsonSerializable(typeof(ApprovalJoinRequestObj))]
[JsonSerializable(typeof(GroupRestrictChatSettingObj))]
[JsonSerializable(typeof(SendGroupRestrictChatSettingObj))]
[JsonSerializable(typeof(JoinApprovalStrategyListObj))]
[JsonSerializable(typeof(JoinApprovalStrategyArg))]
[JsonSerializable(typeof(CreateJoinApprovalStrategyObj))]
[JsonSerializable(typeof(CreateJoinApprovalStrategyResObj))]
[JsonSerializable(typeof(EditJoinApprovalStrategyObj))]
[JsonSerializable(typeof(EditJoinApprovalStrategyResObj))]
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(EditJoinApprovalStrategyWhitelistObj))]
[JsonSerializable(typeof(EditJoinApprovalStrategyWhitelistResObj))]
[JsonSerializable(typeof(PanelItemObj))]
[JsonSerializable(typeof(PanelObj))]
[JsonSerializable(typeof(PanelRecordObj))]
[JsonSerializable(typeof(PanelListObj))]
[JsonSerializable(typeof(CreatePanelObj))]
[JsonSerializable(typeof(CreatePanelResObj))]
[JsonSerializable(typeof(UpdatePanelObj))]
public partial class QQJsonContext : JsonSerializerContext
{

}

public static class EventNames
{
    /// <summary>
    /// 当机器人加入新guild时
    /// </summary>
    public const string GuildCreate = "GUILD_CREATE";
    /// <summary>
    /// 当guild资料发生变更时
    /// </summary>
    public const string GuildUpdate = "GUILD_UPDATE";
    /// <summary>
    /// 当机器人退出guild时
    /// </summary>
    public const string GuildDelete = "GUILD_DELETE";
    /// <summary>
    /// 当channel被创建时
    /// </summary>
    public const string GuildChannelCreate = "CHANNEL_CREATE";
    /// <summary>
    /// 当channel被更新时
    /// </summary>
    public const string GuildChannelUpdate = "CHANNEL_UPDATE";
    /// <summary>
    /// 当channel被删除时
    /// </summary>
    public const string GuildChannelDelete = "CHANNEL_DELETE";

    /// <summary>
    /// 当成员加入时
    /// </summary>
    public const string GuildMemberAdd = "GUILD_MEMBER_ADD";
    /// <summary>
    /// 当成员资料变更时
    /// </summary>
    public const string GuildMemberUpdate = "GUILD_MEMBER_UPDATE";
    /// <summary>
    /// 当成员被移除时
    /// </summary>
    public const string GuildMemberRemove = "GUILD_MEMBER_REMOVE";

    /// <summary>
    /// 发送消息事件，代表频道内的全部消息，而不只是 at 机器人的消息。内容与 AT_MESSAGE_CREATE 相同
    /// </summary>
    public const string GuildMessageCreate = "MESSAGE_CREATE";
    /// <summary>
    /// 删除（撤回）消息事件
    /// </summary>
    public const string GuildMessageDelete = "MESSAGE_DELETE";

    /// <summary>
    /// 为消息添加表情表态
    /// </summary>
    public const string GuildMessageReactionAdd = "MESSAGE_REACTION_ADD";
    /// <summary>
    /// 为消息删除表情表态
    /// </summary>
    public const string GuildMessageReactionRemove = "MESSAGE_REACTION_REMOVE";

    /// <summary>
    /// 当收到用户发给机器人的私信消息时
    /// </summary>
    public const string UserMessageCreate = "DIRECT_MESSAGE_CREATE";
    /// <summary>
    /// 删除（撤回）消息事件
    /// </summary>
    public const string UserMessageDelete = "DIRECT_MESSAGE_DELETE";

    /// <summary>
    /// 用户单聊发消息给机器人时候
    /// </summary>
    public const string GroupMessageCreate = "C2C_MESSAGE_CREATE";
    /// <summary>
    /// 用户添加使用机器人
    /// </summary>
    public const string FriendAdd = "FRIEND_ADD";
    /// <summary>
    /// 用户删除机器人
    /// </summary>
    public const string FriendDelete = "FRIEND_DEL";
    /// <summary>
    /// 用户在机器人资料卡手动关闭"主动消息"推送
    /// </summary>
    public const string FriendMessageOff = "C2C_MSG_REJECT";
    /// <summary>
    /// 用户在机器人资料卡手动开启"主动消息"推送开关
    /// </summary>
    public const string FriendMessageOn = "C2C_MSG_RECEIVE";
    /// <summary>
    /// 用户在群里@机器人时收到的消息
    /// </summary>
    public const string GroupAtMessageCreate = "GROUP_AT_MESSAGE_CREATE";
    /// <summary>
    /// 机器人被添加到群聊
    /// </summary>
    public const string GroupAdd = "GROUP_ADD_ROBOT";
    /// <summary>
    /// 机器人被移出群聊
    /// </summary>
    public const string GroupRemove = "GROUP_DEL_ROBOT";
    /// <summary>
    /// 群管理员主动在机器人资料页操作关闭通知
    /// </summary>
    public const string GroupMessageOff = "GROUP_MSG_REJECT";
    /// <summary>
    /// 群管理员主动在机器人资料页操作开启通知
    /// </summary>
    public const string GroupMessageOn = "GROUP_MSG_RECEIVE";
    /// <summary>
    /// 群成员加入
    /// </summary>
    public const string GroupMemberAdd = "GROUP_MEMBER_ADD";
    /// <summary>
    /// 群成员退出
    /// </summary>
    public const string GroupMemberRemove = "GROUP_MEMBER_REMOVE";
    /// <summary>
    /// 用户申请加群，只有管理员机器人能收到
    /// </summary>
    public const string GroupJoinRequest = "GROUP_JOIN_REQUEST";
    /// <summary>
    /// 群内消息，不要求 @ 机器人
    /// </summary>
    public const string GroupMessage = "GROUP_MESSAGE_CREATE";

    /// <summary>
    /// 互动事件创建时
    /// </summary>
    public const string InteractionCreate = "INTERACTION_CREATE";

    /// <summary>
    /// 消息审核通过
    /// </summary>
    public const string MessageAuditPass = "MESSAGE_AUDIT_PASS";
    /// <summary>
    /// 消息审核通过
    /// </summary>
    public const string MessageAuditReject = "MESSAGE_AUDIT_REJECT";

    /// <summary>
    /// 当用户创建主题时
    /// </summary>
    public const string ForumThreadCreate = "FORUM_THREAD_CREATE";
    /// <summary>
    /// 当用户更新主题时
    /// </summary>
    public const string ForumThreadUpdate = "FORUM_THREAD_UPDATE";
    /// <summary>
    /// 当用户删除主题时
    /// </summary>
    public const string ForumThreadDelete = "FORUM_THREAD_DELETE";
    /// <summary>
    /// 当用户创建帖子时
    /// </summary>
    public const string ForumPostCreate = "FORUM_POST_CREATE";
    /// <summary>
    /// 当用户删除帖子时
    /// </summary>
    public const string ForumPostDelete = "FORUM_POST_DELETE";
    /// <summary>
    /// 当用户回复评论时
    /// </summary>
    public const string ForumReplyCreate = "FORUM_REPLY_CREATE";
    /// <summary>
    /// 当用户回复评论时
    /// </summary>
    public const string ForumReplyDelete = "FORUM_REPLY_DELETE";
    /// <summary>
    /// 当用户发表审核通过时
    /// </summary>
    public const string ForumPublishAuditResult = "FORUM_PUBLISH_AUDIT_RESULT";

    /// <summary>
    /// 音频开始播放时
    /// </summary>
    public const string AudioStart = "AUDIO_START";
    /// <summary>
    /// 音频播放结束时
    /// </summary>
    public const string AudioFinish = "AUDIO_FINISH";
    /// <summary>
    /// 上麦时
    /// </summary>
    public const string AudioMicOn = "AUDIO_ON_MIC";
    /// <summary>
    /// 下麦时
    /// </summary>
    public const string AudioMicOff = "AUDIO_OFF_MIC";

    /// <summary>
    /// 当收到@机器人的消息时
    /// </summary>
    public const string AtMessageCreate = "AT_MESSAGE_CREATE";
    /// <summary>
    /// 当频道的消息被删除时
    /// </summary>
    public const string MessageDelete = "PUBLIC_MESSAGE_DELETE";
}
