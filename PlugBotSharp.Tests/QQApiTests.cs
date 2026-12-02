using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.Tests;

/// <summary>
/// 机器人信息、频道列表、用户信息、分享链接的报文
/// </summary>
public class QQApiTests
{
    [Fact]
    public void Bot_info_is_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "id": "5777414462219517083",
              "username": "阳光小助手",
              "avatar": "https://thirdqq.qlogo.cn/g?b=oidb&k=AbCdEf",
              "bot": true,
              "union_openid": "9F2E872045CCCC5948BEAF5B5FCCDF22",
              "union_user_account": "",
              "share_url": "https://qun.qq.com/qunpro/robot/qunshare?robot_uin=3889007780",
              "welcome_msg": "欢迎加入我们的群聊"
            }
            """, QQJsonContext.Default.BotInfoObj)!;

        Assert.Equal("5777414462219517083", obj.Id);
        Assert.Equal("阳光小助手", obj.Username);
        Assert.True(obj.Bot);
        Assert.Equal("9F2E872045CCCC5948BEAF5B5FCCDF22", obj.UnionOpenId);
        Assert.Equal("", obj.UnionUserAccount);
        Assert.Equal("https://qun.qq.com/qunpro/robot/qunshare?robot_uin=3889007780", obj.ShareUrl);
        Assert.Equal("欢迎加入我们的群聊", obj.WelcomeMessage);
    }

    [Fact]
    public void Guild_list_is_parsed_with_the_wrapper()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "guilds": [
                {
                  "id": "2452178231489345741",
                  "name": "读书分享会",
                  "icon": "https://groupprohead.gtimg.cn/11259151665662004/40",
                  "owner_id": "17481532452010052342",
                  "owner": false,
                  "joined_at": "2025-01-09T15:17:23+08:00",
                  "member_count": 6,
                  "max_members": 5000000,
                  "description": "一起读书，共同成长"
                }
              ]
            }
            """, QQJsonContext.Default.GuildListObj)!;

        var guild = Assert.Single(obj.Guilds!)!;
        Assert.Equal("读书分享会", guild.Name);
        Assert.Equal(6, guild.MemberCount);
        Assert.Equal(5000000, guild.MaxMembers);
        Assert.Equal("2025-01-09T15:17:23+08:00", guild.JoinedAt);
        Assert.False(guild.Owner);
    }

    [Fact]
    public void Guild_list_also_accepts_the_bare_array_from_the_example()
    {
        var guilds = JsonSerializer.Deserialize("""
            [
              { "id": "1", "name": "英语学习角", "owner": true, "member_count": 35 }
            ]
            """, QQJsonContext.Default.ListGuildInfoObj)!;

        var guild = Assert.Single(guilds)!;
        Assert.Equal("英语学习角", guild.Name);
        Assert.True(guild.Owner);
    }

    [Fact]
    public void User_info_without_union_openid_is_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "username": "笑心",
              "allow_proactive_msg": false,
              "avatar": "https://thirdqq.qlogo.cn/bqqthird?key=AwviarjcoNVXmyUAEwW0xtGErhFibuWOzWYdUST20wEvz"
            }
            """, QQJsonContext.Default.UserInfoObj)!;

        Assert.Null(obj.UnionOpenId);
        Assert.Equal("笑心", obj.Username);
        Assert.False(obj.AllowProactiveMessage);
    }

    [Fact]
    public void Channel_info_is_parsed_with_permissions()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "id": "123458",
              "guild_id": "123456789012345678",
              "name": "公告区",
              "type": 0,
              "sub_type": 1,
              "position": 3,
              "parent_id": "0",
              "owner_id": "123456789012345678",
              "private_type": 0,
              "speak_permission": 1,
              "permissions": "1"
            }
            """, QQJsonContext.Default.ChannelInfoObj)!;

        Assert.Equal("123458", obj.Id);
        Assert.Equal("123456789012345678", obj.GuildId);
        Assert.Equal(1, obj.SubType);
        Assert.Equal(3, obj.Position);
        Assert.Equal("1", obj.Permissions);
    }

    [Fact]
    public void Create_channel_only_serializes_the_fields_that_are_set()
    {
        var json = JsonSerializer.Serialize(new CreateChannelObj
        {
            Name = "公告区",
            Type = 0,
            SubType = 1,
            Position = 3,
            ParentId = "0",
            SpeakPermission = 1
        }, QQJsonContext.Default.CreateChannelObj);

        Assert.Contains("\"name\"", json);
        Assert.Contains("\"speak_permission\"", json);
        Assert.DoesNotContain("private_type", json);
        Assert.DoesNotContain("application_id", json);
    }

    [Fact]
    public void Update_channel_only_sends_the_changed_fields()
    {
        var json = JsonSerializer.Serialize(new UpdateChannelObj { Name = "公告区（已改名）", Position = 5 },
            QQJsonContext.Default.UpdateChannelObj);

        var node = JsonNode.Parse(json)!;

        Assert.Equal(5, node["position"]!.GetValue<int>());
        Assert.False(string.IsNullOrEmpty(node["name"]?.GetValue<string>()));
        Assert.Null(node["parent_id"]);
    }

    [Fact]
    public void Guild_roles_are_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "guild_id": "123456",
              "roles": [
                { "id": "1", "name": "全体成员", "color": 0, "hoist": 0, "number": 10, "member_limit": 100 }
              ],
              "role_num_limit": "30"
            }
            """, QQJsonContext.Default.GuildRolesResObj)!;

        var role = Assert.Single(obj.Roles!)!;

        Assert.Equal("1", role.Id);
        Assert.Equal("全体成员", role.Name);
        Assert.Equal(10U, role.Number);
        Assert.Equal("30", obj.RoleNumLimit);
    }

    [Fact]
    public void Channel_permissions_are_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            { "channel_id": "channel-1", "user_id": "user-1", "permissions": "5" }
            """, QQJsonContext.Default.ChannelPermissionsObj)!;

        Assert.Equal("channel-1", obj.ChannelId);
        Assert.Equal("user-1", obj.UserId);
        Assert.Equal("5", obj.Permissions);
    }

    [Fact]
    public void Schedule_list_is_a_bare_array()
    {
        var list = JsonSerializer.Deserialize("""
            [
              {
                "id": "schedule-1",
                "name": "上王者",
                "start_timestamp": "1642076400000",
                "end_timestamp": "1642083600000",
                "creator": { "user": { "id": "user-1" }, "nick": "", "joined_at": "2022-01-11T10:24:13+08:00" },
                "jump_channel_id": "0",
                "remind_type": "0"
              }
            ]
            """, QQJsonContext.Default.ListScheduleObj)!;

        var schedule = Assert.Single(list)!;

        Assert.Equal("上王者", schedule.Name);
        Assert.Equal("user-1", schedule.Creator!.User!.Id);
        Assert.Equal("0", schedule.RemindType);
    }

    [Fact]
    public void Thread_list_and_pins_are_parsed()
    {
        var threads = JsonSerializer.Deserialize("""
            {
              "threads": [
                { "guild_id": "guild-1", "channel_id": "channel-1", "author_id": "user-1",
                  "thread_info": { "thread_id": "thread-1", "title": "标题", "content": "内容", "date_time": "2022-02-21T12:08:57+08:00" } }
              ],
              "is_finish": 1
            }
            """, QQJsonContext.Default.ThreadListObj)!;

        var pins = JsonSerializer.Deserialize("""
            { "guild_id": "guild-1", "channel_id": "channel-1", "message_ids": [ "msg-1" ] }
            """, QQJsonContext.Default.PinsMessageObj)!;

        Assert.Equal(1U, threads.IsFinish);
        Assert.Equal("thread-1", Assert.Single(threads.Threads!)!.ThreadInfo!.ThreadId);
        Assert.Equal("msg-1", Assert.Single(pins.MessageIds!));
    }

    [Fact]
    public void Message_setting_and_api_permissions_are_parsed()
    {
        var setting = JsonSerializer.Deserialize("""
            { "disable_create_dm": "1", "disable_push_msg": "0", "channel_ids": [ "channel-1" ], "channel_push_max_num": 3 }
            """, QQJsonContext.Default.MessageSettingObj)!;

        var apis = JsonSerializer.Deserialize("""
            { "apis": [ { "path": "/guilds/{guild_id}/members/{user_id}", "method": "GET", "desc": "获取成员", "auth_status": 1 } ] }
            """, QQJsonContext.Default.ApiPermissionListObj)!;

        Assert.Equal("1", setting.DisableCreateDm);
        Assert.Equal(3U, setting.ChannelPushMaxNum);

        var api = Assert.Single(apis.Apis!)!;

        Assert.Equal("GET", api.Method);
        Assert.Equal(1, api.AuthStatus);
    }

    [Fact]
    public void Gateway_url_is_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            { "url": "wss://api.bot.qq.com/websocket/" }
            """, QQJsonContext.Default.GatewayResObj)!;

        Assert.Equal("wss://api.bot.qq.com/websocket/", obj.Url);
    }

    [Fact]
    public void Websocket_intents_default_covers_group_and_guild_events()
    {
        var obj = new PlugBotSharp.QQProxy.InstanceDataObj();

        Assert.Equal(33554433, obj.Intents);
    }

    [Fact]
    public void Share_link_result_is_parsed()
    {
        var obj = JsonSerializer.Deserialize("""
            {
              "data": {
                "url": "https://qun.qq.com/qunpro/robot/qunshare?robot_appid=1234567890&data=xxx"
              }
            }
            """, QQJsonContext.Default.GenerateUrlLinkResObj)!;

        Assert.Equal("https://qun.qq.com/qunpro/robot/qunshare?robot_appid=1234567890&data=xxx", obj.Data!.Url);
    }
}