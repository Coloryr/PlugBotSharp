namespace PlugBotSharp.Api.Messages;

/// <summary>
/// 机器人被移出群
/// </summary>
public record GroupDelRobotMessage : GroupEventMessage
{
    public GroupDelRobotMessage() : base(EventType.GroupDelRobot)
    {
    }
}
