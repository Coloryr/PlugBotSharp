using System.Text.Json.Nodes;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.GsCoreProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// 平台事件转 gsuid_core 的 meta 事件
/// </summary>
public class GenshinEventTests
{
    private readonly GenshinInstance _instance = new("gscoreproxy");

    [Fact]
    public void Member_add_becomes_a_join_meta_event()
    {
        var receive = _instance.ToMetaReceive(new GroupMemberAddMessage
        {
            EventId = "event-1",
            GroupOpenId = "GROUP",
            MemberOpenId = "MEMBER",
            OperatorOpenId = "OPERATOR"
        })!;

        Assert.Equal("group", receive.UserType);
        Assert.Equal("GROUP", receive.GroupId);
        Assert.Equal("MEMBER", receive.UserId);
        Assert.Equal("event-1", receive.MsgId);

        var segment = Assert.Single(receive.Content);
        Assert.Equal("meta-user_join_group", segment.Type);
        Assert.Equal("MEMBER", segment.Data!["user_id"]!.GetValue<string>());
        Assert.Equal("GROUP", segment.Data!["group_id"]!.GetValue<string>());
        Assert.Equal("OPERATOR", segment.Data!["operator_id"]!.GetValue<string>());
    }

    [Fact]
    public void Member_remove_becomes_an_exit_meta_event()
    {
        var receive = _instance.ToMetaReceive(new GroupMemberRemoveMessage
        {
            GroupOpenId = "GROUP",
            MemberOpenId = "MEMBER",
            OperatorOpenId = "OPERATOR"
        })!;

        var segment = Assert.Single(receive.Content);
        Assert.Equal("meta-user_exit_group", segment.Type);
        Assert.Equal("MEMBER", segment.Data!["user_id"]!.GetValue<string>());
        Assert.Equal("OPERATOR", segment.Data!["operator_id"]!.GetValue<string>());
    }

    [Fact]
    public void Poke_becomes_a_poke_meta_event()
    {
        var receive = _instance.ToMetaReceive(new RawEventMessage
        {
            Name = "notice.notify.poke",
            Payload = JsonNode.Parse("""
                { "group_id": 30000, "user_id": 20002, "target_id": 10000 }
                """)!
        })!;

        Assert.Equal("group", receive.UserType);
        Assert.Equal("30000", receive.GroupId);
        Assert.Equal("20002", receive.UserId);

        var segment = Assert.Single(receive.Content);
        Assert.Equal("meta-poke", segment.Type);
        Assert.Equal("10000", segment.Data!["target_id"]!.GetValue<string>());
    }

    [Fact]
    public void Events_without_a_gs_counterpart_are_not_forwarded()
    {
        Assert.Null(_instance.ToMetaReceive(new FriendAddMessage { UserOpenId = "USER" }));

        Assert.Null(_instance.ToMetaReceive(new RawEventMessage
        {
            Name = "notice.group_upload",
            Payload = JsonNode.Parse("""{ "group_id": 30000 }""")!
        }));
    }
}
