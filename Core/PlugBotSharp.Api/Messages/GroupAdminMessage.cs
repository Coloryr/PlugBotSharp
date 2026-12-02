namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 群管理员设置或取消
/// </summary>
public record GroupAdminMessage : GroupMemberEventMessage
{
    public GroupAdminMessage() : base(EventType.GroupAdmin)
    {
    }

    /// <summary>
    /// true 设为管理员，false 取消管理员
    /// </summary>
    public bool IsSet { get; init; }
}
