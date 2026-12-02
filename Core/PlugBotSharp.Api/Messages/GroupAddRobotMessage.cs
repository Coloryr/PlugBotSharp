namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 机器人进群
/// </summary>
public record GroupAddRobotMessage : GroupEventMessage
{
    public GroupAddRobotMessage() : base(EventType.GroupAddRobot)
    {
    }
}
