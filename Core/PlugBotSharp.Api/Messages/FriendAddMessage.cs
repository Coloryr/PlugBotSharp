namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 用户添加机器人好友
/// </summary>
public record FriendAddMessage : FriendEventMessage
{
    public FriendAddMessage() : base(EventType.FriendAdd)
    {
    }

    /// <summary>
    /// 加好友场景值，取值由代理定义，没给就是 0
    /// </summary>
    public int Scene { get; init; }

    /// <summary>
    /// 场景附带的自定义数据
    /// </summary>
    public string SceneParam { get; init; } = "";

    /// <summary>
    /// 分享链接的短码，代理给了才有
    /// </summary>
    public string ShortCode { get; init; } = "";
}
