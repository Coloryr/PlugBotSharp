namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 事件类型
/// </summary>
public enum EventType
{
    /// <summary>
    /// 机器人进群
    /// </summary>
    GroupAddRobot,
    /// <summary>
    /// 机器人被移出群
    /// </summary>
    GroupDelRobot,
    /// <summary>
    /// 群里开启机器人消息推送
    /// </summary>
    GroupMsgReceive,
    /// <summary>
    /// 群里关闭机器人消息推送
    /// </summary>
    GroupMsgReject,
    /// <summary>
    /// 群成员加入
    /// </summary>
    GroupMemberAdd,
    /// <summary>
    /// 群成员退出或被移出
    /// </summary>
    GroupMemberRemove,
    /// <summary>
    /// 用户申请加群，一般只有管理员机器人能收到
    /// </summary>
    GroupJoinRequest,
    /// <summary>
    /// 用户添加机器人好友
    /// </summary>
    FriendAdd,
    /// <summary>
    /// 用户删除机器人好友
    /// </summary>
    FriendDelete,
    /// <summary>
    /// 用户开启单聊消息推送
    /// </summary>
    FriendMsgReceive,
    /// <summary>
    /// 用户关闭单聊消息推送
    /// </summary>
    FriendMsgReject,
    /// <summary>
    /// 群管理员设置或取消
    /// </summary>
    GroupAdmin,
    /// <summary>
    /// 群成员被禁言或解除禁言
    /// </summary>
    GroupBan,
    /// <summary>
    /// 消息被撤回
    /// </summary>
    MessageRecall,
    /// <summary>
    /// 别人申请加机器人好友
    /// </summary>
    FriendRequest,
    /// <summary>
    /// 频道创建 / 机器人被加入频道
    /// </summary>
    GuildCreate,
    /// <summary>
    /// 频道信息变更
    /// </summary>
    GuildUpdate,
    /// <summary>
    /// 频道解散 / 机器人被移出频道
    /// </summary>
    GuildDelete,
    /// <summary>
    /// 子频道创建
    /// </summary>
    ChannelCreate,
    /// <summary>
    /// 子频道信息变更
    /// </summary>
    ChannelUpdate,
    /// <summary>
    /// 子频道删除
    /// </summary>
    ChannelDelete,
    /// <summary>
    /// 频道成员加入
    /// </summary>
    GuildMemberAdd,
    /// <summary>
    /// 频道成员信息变更
    /// </summary>
    GuildMemberUpdate,
    /// <summary>
    /// 频道成员退出或被移出
    /// </summary>
    GuildMemberRemove,
    /// <summary>
    /// 频道消息被撤回
    /// </summary>
    MessageDelete,
    /// <summary>
    /// 频道消息被添加表情表态
    /// </summary>
    ReactionAdd,
    /// <summary>
    /// 频道消息被删除表情表态
    /// </summary>
    ReactionRemove,
    /// <summary>
    /// 代理没归类的事件，看 <see cref="RawEventMessage.Name"/>
    /// </summary>
    Raw,
}

/// <summary>
/// 事件消息基类：机器人进群、成员变动、加群申请这类没有正文的消息事件。
/// 具体事件看子类，例如 <c>message.Message is GroupMemberAddMessage add</c>，需要统一处理时看 <see cref="Event"/>。
/// 事件照常走消息分发，但事件一般没有可回复的消息 id，回复不一定发得出去，要主动发消息用 SendHandle
/// </summary>
public abstract record EventMessage : BaseMessage
{
    protected EventMessage(EventType type)
    {
        Type = MessageType.Event;
        Event = type;
    }

    /// <summary>
    /// 事件类型
    /// </summary>
    public EventType Event { get; }

    /// <summary>
    /// 事件 id，需要按事件被动回复时带上
    /// </summary>
    public string EventId { get; init; } = "";

    /// <summary>
    /// 事件时间戳（Unix 秒），代理没给就是 0
    /// </summary>
    public long Timestamp { get; init; }

    /// <summary>
    /// 跨应用统一 OpenID，代理给了才有
    /// </summary>
    public string UnionOpenId { get; init; } = "";
}
