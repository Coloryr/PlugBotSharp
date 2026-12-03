using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;
using QaPlugin;

namespace PlugBotSharp.Tests;

/// <summary>
/// QaPlugin：5 项配置、文本 / 图片问答、按钮矩阵、两个面板的读写
/// </summary>
public class QaPluginTests : ComponentTestBase
{
    private const string Qq = "qqproxy";

    [Fact]
    public void Config_only_has_the_five_items()
    {
        var plugin = CreatePlugin();

        Assert.Equal(
            new[] { "CooldownSeconds", "Head", "IgnoreCase", "Match", "MenuKeyboard" },
            plugin.ConfigMap().Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Answer_replies_with_the_configured_text()
    {
        var plugin = CreatePlugin(answers: [("/帮助", "这是帮助内容")]);

        Assert.Equal("这是帮助内容",
            Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助"))).Text);
        Assert.Empty(Send(plugin, "/帮助我"));
    }

    [Fact]
    public void Answer_respects_head_and_case()
    {
        var plugin = CreatePlugin(map => SetString(map, "Head", "/"), answers: [("帮助", "带头了")]);

        Assert.Equal("带头了", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助"))).Text);
        Assert.Empty(Send(plugin, "帮助"));
    }

    [Fact]
    public void Answer_ignores_case_by_default()
    {
        var plugin = CreatePlugin(answers: [("Hello", "world")]);

        Assert.Equal("world", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "hello"))).Text);
    }

    [Fact]
    public void Prefix_mode_matches_with_arguments()
    {
        var plugin = CreatePlugin(map => SetEnum(map, "Match", "prefix"), answers: [("/查", "查到了")]);

        Assert.Equal("查到了", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/查 玩家"))).Text);
        Assert.Empty(Send(plugin, "/查x"));
    }

    [Fact]
    public void Contains_mode_matches_inside_a_sentence()
    {
        var plugin = CreatePlugin(map => SetEnum(map, "Match", "contains"), answers: [("开服", "看这篇教程")]);

        Assert.Equal("看这篇教程",
            Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "请问怎么开服啊"))).Text);
    }

    [Fact]
    public void Longest_command_wins()
    {
        var plugin = CreatePlugin(answers: [("/帮助", "短的"), ("/帮助开服", "长的")]);

        Assert.Equal("长的", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助开服"))).Text);
        Assert.Equal("短的", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助"))).Text);
    }

    [Fact]
    public void Image_answer_sends_an_image()
    {
        var plugin = CreatePlugin();

        Assert.True(plugin.SaveAnswers(
        [
            new QaAnswer { Command = "/截图", Kind = QaContentKind.Image, Content = "https://example.com/a.png" },
            new QaAnswer { Command = "/本地图", Kind = QaContentKind.Image, Content = "pic/b.jpg" }
        ]).Ok);

        var remote = Assert.IsType<ImageUrlMessage>(Assert.Single(Send(plugin, "/截图")));

        Assert.Equal("https://example.com/a.png", remote.Url);
        Assert.Equal(ImageType.Png, remote.ImageType);

        var directory = Path.GetDirectoryName(plugin.ConfigFile)!;
        Directory.CreateDirectory(Path.Combine(directory, "pic"));
        File.WriteAllBytes(Path.Combine(directory, "pic", "b.jpg"), [0xFF, 0xD8, 0xFF]);

        var local = Assert.IsType<ImageFileMessage>(Assert.Single(Send(plugin, "/本地图")));

        Assert.Equal(Path.Combine(directory, "pic", "b.jpg"), local.File);
        Assert.Equal(ImageType.Jpeg, local.ImageType);
    }

    [Fact]
    public void Missing_image_file_reports_it()
    {
        var plugin = CreatePlugin();

        Assert.True(plugin.SaveAnswers(
        [
            new QaAnswer { Command = "/缺图", Kind = QaContentKind.Image, Content = "nope.png" }
        ]).Ok);

        Assert.Contains("图片不存在", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/缺图"))).Text);
    }

    [Fact]
    public void Matrix_on_qq_is_markdown_with_a_button_matrix()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 3, 3, 1));

        var payload = ToQQ(Assert.Single(Send(plugin, "/qa")));

        Assert.Equal(2, payload.MsgType);
        Assert.Equal("选一个", payload.Markdown!.Content);

        var rows = payload.Keyboard!.Content!.Rows;

        // 行由配置决定：3 + 3 + 1
        Assert.Equal(3, rows.Count);
        Assert.Equal(3, rows[0].Buttons.Count);
        Assert.Equal(3, rows[1].Buttons.Count);
        Assert.Single(rows[2].Buttons);

        var first = rows[0].Buttons[0];

        Assert.Equal("按钮1", first.RenderData.Label);
        Assert.Equal(ActionType.Command, first.Action.Type);
        Assert.Equal("/按钮1", first.Action.Data);
        Assert.False(first.Action.Enter);

        // 按钮要对所有人开放，否则 QQ 点下去提示「无权限操作」
        Assert.Equal(PermissionType.All, first.Action.Permission!.Type);
    }

    [Fact]
    public void Matrix_button_can_open_a_url()
    {
        var plugin = CreatePlugin(matrices:
        [
            new QaMatrix
            {
                Command = "/qa",
                Content = "选一个",
                Rows =
                [
                    [
                        new QaMatrixButton
                        {
                            Label = "官网",
                            Command = "https://example.com/docs",
                            Action = QaButtonAction.Url
                        },
                        new QaMatrixButton { Label = "帮助", Command = "/help" }
                    ]
                ]
            }
        ]);

        var buttons = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows[0].Buttons;

        // 网页按钮：type = 0，data 是网址，权限也能配
        Assert.Equal(ActionType.JumpHttp, buttons[0].Action.Type);
        Assert.Equal("https://example.com/docs", buttons[0].Action.Data);
        Assert.Equal(PermissionType.All, buttons[0].Action.Permission!.Type);

        // 指令按钮：type = 2
        Assert.Equal(ActionType.Command, buttons[1].Action.Type);
        Assert.Equal("/help", buttons[1].Action.Data);
    }

    [Fact]
    public void Url_button_can_restrict_permission()
    {
        var plugin = CreatePlugin(matrices:
        [
            new QaMatrix
            {
                Command = "/qa",
                Content = "选一个",
                Rows =
                [
                    [
                        new QaMatrixButton
                        {
                            Label = "管理文档",
                            Command = "https://example.com/admin",
                            Action = QaButtonAction.Url,
                            Permission = QaButtonPermission.Admin
                        },
                        new QaMatrixButton
                        {
                            Label = "内部文档",
                            Command = "https://example.com/internal",
                            Action = QaButtonAction.Url,
                            Permission = QaButtonPermission.Users,
                            Users = ["u1"]
                        }
                    ]
                ]
            }
        ]);

        var buttons = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows[0].Buttons;

        Assert.Equal(ActionType.JumpHttp, buttons[0].Action.Type);
        Assert.Equal(PermissionType.Admin, buttons[0].Action.Permission!.Type);

        Assert.Equal(ActionType.JumpHttp, buttons[1].Action.Type);
        Assert.Equal(PermissionType.User, buttons[1].Action.Permission!.Type);
        Assert.Equal(new[] { "u1" }, buttons[1].Action.Permission!.SpecifyUserIds);
    }

    [Fact]
    public void Url_button_accepts_any_address()
    {
        var plugin = CreatePlugin();

        var saved = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                new JsonObject
                {
                    ["command"] = "/qa",
                    ["kind"] = "text",
                    ["content"] = "内容",
                    ["rows"] = new JsonArray
                    {
                        new JsonArray
                        {
                            new JsonObject
                            {
                                ["label"] = "打开",
                                ["action"] = "url",
                                ["command"] = "mqqapi://card/show_pslcard?uin=123",
                                ["permission"] = "all",
                                ["users"] = new JsonArray()
                            }
                        }
                    }
                }
            }
        });

        Assert.True(saved.Ok);

        var button = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows[0].Buttons[0];

        Assert.Equal(ActionType.JumpHttp, button.Action.Type);
        Assert.Equal("mqqapi://card/show_pslcard?uin=123", button.Action.Data);
    }

    [Fact]
    public void Matrices_panel_keeps_button_action()
    {
        var plugin = CreatePlugin();

        var saved = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                new JsonObject
                {
                    ["command"] = "/qa",
                    ["kind"] = "text",
                    ["content"] = "内容",
                    ["rows"] = new JsonArray
                    {
                        new JsonArray
                        {
                            new JsonObject
                            {
                                ["label"] = "官网",
                                ["action"] = "url",
                                ["command"] = "https://example.com",
                                ["permission"] = "all",
                                ["users"] = new JsonArray()
                            }
                        }
                    }
                }
            }
        });

        Assert.True(saved.Ok);

        var button = Assert.IsType<JsonObject>(saved.Data)["items"]!.AsArray()[0]!["rows"]!.AsArray()[0]!.AsArray()[0]!;

        Assert.Equal("url", button["action"]!.GetValue<string>());
    }

    [Fact]
    public void Keyboard_action_uses_type_instead_of_style()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 2));

        var raw = Assert.IsType<RawMessage>(Assert.Single(Send(plugin, "/qa")));
        var action = JsonNode.Parse(raw.Payload!.ToJsonString())!
            ["keyboard"]!["content"]!["rows"]![0]!["buttons"]![0]!["action"]!;

        // 指令按钮必须是 type = 2，写成 style 会被 QQ 当成跳转按钮，点了打开浏览器
        Assert.Equal(2, action["type"]!.GetValue<int>());
        Assert.Null(action["style"]);
    }

    [Fact]
    public void Matrix_buttons_allow_everyone()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 2, 1));

        var rows = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows;

        Assert.All(rows, row => Assert.All(row.Buttons,
            button => Assert.Equal(PermissionType.All, button.Action.Permission!.Type)));
    }

    [Fact]
    public void Matrix_button_permission_is_configurable()
    {
        var plugin = CreatePlugin(matrices:
        [
            new QaMatrix
            {
                Command = "/qa",
                Content = "选一个",
                Rows =
                [
                    [
                        new QaMatrixButton { Label = "所有人", Command = "/a" },
                        new QaMatrixButton { Label = "管理员", Command = "/b", Permission = QaButtonPermission.Admin },
                        new QaMatrixButton
                        {
                            Label = "指定人",
                            Command = "/c",
                            Permission = QaButtonPermission.Users,
                            Users = ["u1", "u2"]
                        }
                    ]
                ]
            }
        ]);

        var buttons = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows[0].Buttons;

        Assert.Equal(PermissionType.All, buttons[0].Action.Permission!.Type);
        Assert.Equal(PermissionType.Admin, buttons[1].Action.Permission!.Type);
        Assert.Equal(PermissionType.User, buttons[2].Action.Permission!.Type);
        Assert.Equal(new[] { "u1", "u2" }, buttons[2].Action.Permission!.SpecifyUserIds);
    }

    [Fact]
    public void Matrices_panel_rejects_users_permission_without_ids()
    {
        var plugin = CreatePlugin();

        var failed = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                new JsonObject
                {
                    ["command"] = "/qa",
                    ["kind"] = "text",
                    ["content"] = "内容",
                    ["rows"] = new JsonArray
                    {
                        new JsonArray
                        {
                            new JsonObject
                            {
                                ["label"] = "重启",
                                ["command"] = "/restart",
                                ["permission"] = "users",
                                ["users"] = new JsonArray()
                            }
                        }
                    }
                }
            }
        });

        Assert.False(failed.Ok);
        Assert.Contains("没有填用户 id", failed.Message);
    }

    [Fact]
    public void Matrices_panel_keeps_button_permission()
    {
        var plugin = CreatePlugin();

        var saved = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                new JsonObject
                {
                    ["command"] = "/qa",
                    ["kind"] = "text",
                    ["content"] = "内容",
                    ["rows"] = new JsonArray
                    {
                        new JsonArray
                        {
                            new JsonObject
                            {
                                ["label"] = "重启",
                                ["command"] = "/restart",
                                ["permission"] = "admin",
                                ["users"] = new JsonArray()
                            }
                        }
                    }
                }
            }
        });

        Assert.True(saved.Ok);

        var button = Assert.IsType<JsonObject>(saved.Data)["items"]!.AsArray()[0]!["rows"]!.AsArray()[0]!.AsArray()[0]!;

        Assert.Equal("admin", button["permission"]!.GetValue<string>());
    }

    [Fact]
    public void Matrix_rows_can_have_different_button_counts()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 2, 1, 4));

        var rows = ToQQ(Assert.Single(Send(plugin, "/qa"))).Keyboard!.Content!.Rows;

        Assert.Equal(3, rows.Count);
        Assert.Equal(2, rows[0].Buttons.Count);
        Assert.Single(rows[1].Buttons);
        Assert.Equal(4, rows[2].Buttons.Count);
    }

    [Fact]
    public void Matrix_buttons_get_the_head_prefix()
    {
        var plugin = CreatePlugin(
            map => SetString(map, "Head", "/"),
            matrices:
            [
                new QaMatrix
                {
                    Command = "qa",
                    Content = "选一个",
                    Rows = [[new QaMatrixButton { Label = "开服", Command = "开服" }]]
                }
            ]);

        var payload = ToQQ(Assert.Single(Send(plugin, "/qa")));

        Assert.Equal("/开服", payload.Keyboard!.Content!.Rows[0].Buttons[0].Action.Data);
    }

    [Fact]
    public void Each_matrix_keeps_its_own_row_layout()
    {
        var plugin = CreatePlugin(matrices:
        [
            new QaMatrix
            {
                Command = "/三加一",
                Content = "内容",
                Rows =
                [
                    [
                        new QaMatrixButton { Label = "A", Command = "/a" },
                        new QaMatrixButton { Label = "B", Command = "/b" },
                        new QaMatrixButton { Label = "C", Command = "/c" }
                    ],
                    [new QaMatrixButton { Label = "D", Command = "/d" }]
                ]
            },
            new QaMatrix
            {
                Command = "/二一二",
                Content = "内容",
                Rows =
                [
                    [new QaMatrixButton { Label = "A", Command = "/a" }, new QaMatrixButton { Label = "B", Command = "/b" }],
                    [new QaMatrixButton { Label = "C", Command = "/c" }],
                    [new QaMatrixButton { Label = "D", Command = "/d" }, new QaMatrixButton { Label = "E", Command = "/e" }]
                ]
            }
        ]);

        var first = ToQQ(Assert.Single(Send(plugin, "/三加一"))).Keyboard!.Content!.Rows;

        Assert.Equal(2, first.Count);
        Assert.Equal(3, first[0].Buttons.Count);
        Assert.Single(first[1].Buttons);

        var second = ToQQ(Assert.Single(Send(plugin, "/二一二"))).Keyboard!.Content!.Rows;

        Assert.Equal(3, second.Count);
        Assert.Equal(2, second[0].Buttons.Count);
        Assert.Single(second[1].Buttons);
        Assert.Equal(2, second[2].Buttons.Count);
    }

    [Fact]
    public void Matrix_buttons_enter_directly_in_single_chat()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 2));

        var payload = ToQQ(Assert.Single(Send(plugin, "/qa", senderType: MessageSenderType.User)));

        Assert.True(payload.Keyboard!.Content!.Rows[0].Buttons[0].Action.Enter);
    }

    [Fact]
    public void Matrix_without_content_still_sends_the_keyboard_with_a_caption()
    {
        var plugin = CreatePlugin(matrices:
        [
            new QaMatrix
            {
                Command = "/qa",
                Content = "",
                Rows = [[new QaMatrixButton { Label = "开服", Command = "/开服" }]]
            }
        ]);

        var payload = ToQQ(Assert.Single(Send(plugin, "/qa")));

        // QQ 的 markdown 不能是空的，正文空就顶一句提示，键盘照发
        Assert.Equal("请选择", payload.Markdown!.Content);
        Assert.NotNull(payload.Keyboard);
        Assert.Equal("开服", payload.Keyboard!.Content!.Rows[0].Buttons[0].RenderData.Label);
    }

    [Fact]
    public void Matrix_without_content_or_keyboard_lists_the_buttons()
    {
        var plugin = CreatePlugin(map => SetBool(map, "MenuKeyboard", false), matrices:
        [
            new QaMatrix
            {
                Command = "/qa",
                Content = "",
                Rows = [[new QaMatrixButton { Label = "开服", Command = "/开服" }]]
            }
        ]);

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/qa"))).Text;

        Assert.Contains("按钮：", text);
        Assert.Contains("· 开服 → /开服", text);
    }

    [Fact]
    public void Matrix_without_keyboard_only_sends_content()
    {
        var plugin = CreatePlugin(map => SetBool(map, "MenuKeyboard", false), matrices: Matrix("/qa", "选一个", 2));

        Assert.Equal("选一个", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/qa"))).Text);
    }

    [Fact]
    public void Matrix_on_other_platforms_lists_the_buttons()
    {
        var plugin = CreatePlugin(matrices: Matrix("/qa", "选一个", 2));

        var text = Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/qa", proxyId: "onebot"))).Text;

        Assert.Contains("选一个", text);
        Assert.Contains("按钮：", text);
        Assert.Contains("· 按钮1 → /按钮1", text);
    }

    [Fact]
    public void Matrix_with_image_on_qq_sends_image_then_keyboard()
    {
        var plugin = CreatePlugin();

        Assert.True(plugin.SaveMatrices(
        [
            new QaMatrix
            {
                Command = "/菜单",
                Kind = QaContentKind.Image,
                Content = "https://example.com/menu.png",
                Rows =
                [
                    [
                        new QaMatrixButton { Label = "开服", Command = "/开服" },
                        new QaMatrixButton { Label = "报错", Command = "/报错" }
                    ]
                ]
            }
        ]).Ok);

        var list = Assert.IsType<ListMessage>(Assert.Single(Send(plugin, "/菜单")));

        Assert.Equal(2, list.Messages.Count);
        Assert.Equal("https://example.com/menu.png", Assert.IsType<ImageUrlMessage>(list.Messages[0]).Url);

        var keyboard = ToQQ(list.Messages[1]);

        Assert.Equal(2, keyboard.MsgType);
        Assert.NotNull(keyboard.Keyboard);
    }

    [Fact]
    public void Matrix_with_image_on_other_platforms_lists_the_buttons()
    {
        var plugin = CreatePlugin();

        Assert.True(plugin.SaveMatrices(
        [
            new QaMatrix
            {
                Command = "/菜单",
                Kind = QaContentKind.Image,
                Content = "https://example.com/menu.png",
                Rows = [[new QaMatrixButton { Label = "开服", Command = "/开服" }]]
            }
        ]).Ok);

        var list = Assert.IsType<ListMessage>(Assert.Single(Send(plugin, "/菜单", proxyId: "onebot")));

        Assert.IsType<ImageUrlMessage>(list.Messages[0]);
        Assert.Contains("· 开服 → /开服", Assert.IsType<TextMessage>(list.Messages[1]).Text);
    }

    [Fact]
    public void Answer_wins_when_a_matrix_uses_the_same_command()
    {
        var plugin = CreatePlugin(
            answers: [("/冲突", "问答优先")],
            matrices: Matrix("/冲突", "矩阵", 2, 1));

        Assert.Equal("问答优先", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/冲突"))).Text);
    }

    [Fact]
    public void Cooldown_blocks_repeated_triggers()
    {
        var plugin = CreatePlugin(map => SetInt(map, "CooldownSeconds", 60), answers: [("/帮助", "内容")]);
        var uuid = Guid.NewGuid();

        Assert.Equal("内容", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助", uuid: uuid))).Text);
        Assert.Contains("太频繁", Assert.IsType<TextMessage>(Assert.Single(Send(plugin, "/帮助", uuid: uuid))).Text);
    }

    [Fact]
    public void Disabled_plugin_stays_silent()
    {
        var plugin = CreatePlugin(answers: [("/帮助", "内容")]);

        plugin.Disable();

        Assert.Empty(Send(plugin, "/帮助"));
    }

    [Fact]
    public void Panels_expose_two_views()
    {
        var plugin = CreatePlugin();

        var views = plugin.GetPanelView();

        Assert.Equal(2, views.Count);
        Assert.Equal("文本 / 图片问答", views[0].Title);
        Assert.Equal("按钮矩阵", views[1].Title);
        Assert.Contains("panelAction", views[0].Html);
        Assert.Contains("panelAction", views[1].Html);
    }

    [Fact]
    public void Answers_panel_saves_and_drops_invalid_rows()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "answers", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                new JsonObject { ["command"] = "/帮助", ["kind"] = "text", ["content"] = "帮助内容" },
                new JsonObject { ["command"] = "  ", ["kind"] = "text", ["content"] = "没有命令" },
                new JsonObject { ["command"] = "/空", ["kind"] = "text", ["content"] = "  " }
            }
        });

        Assert.True(result.Ok);
        Assert.Contains("已跳过 2 条", result.Message);
        Assert.Contains("没有填命令", result.Message);
        Assert.Contains("「/空」没有填内容", result.Message);

        var items = Assert.IsType<JsonObject>(result.Data)["items"]!.AsArray();

        Assert.Single(items);
        Assert.Equal("/帮助", items[0]!["command"]!.GetValue<string>());
        Assert.True(File.Exists(plugin.AnswersFile));
    }

    [Fact]
    public void Matrices_panel_saves_rows_and_rejects_overflow()
    {
        var plugin = CreatePlugin();

        JsonArray Row(int count)
        {
            var row = new JsonArray();

            for (var i = 1; i <= count; i++)
            {
                row.Add(new JsonObject { ["label"] = $"按钮{i}", ["command"] = $"/{i}" });
            }

            return row;
        }

        JsonObject MatrixItem(string command, params int[] rows)
        {
            var array = new JsonArray();

            foreach (var size in rows)
            {
                array.Add(Row(size));
            }

            return new JsonObject
            {
                ["command"] = command,
                ["kind"] = "text",
                ["content"] = "内容",
                ["rows"] = array
            };
        }

        // 一行 6 个：超过 QQ 的 5 个
        var tooWide = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixItem("/太宽", 6) }
        });

        Assert.False(tooWide.Ok);
        Assert.Contains("第 1 行有 6 个按钮", tooWide.Message);

        // 6 行：超过 QQ 的 5 行
        var tooTall = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixItem("/太高", 1, 1, 1, 1, 1, 1) }
        });

        Assert.False(tooTall.Ok);
        Assert.Contains("最多 5 行", tooTall.Message);

        // 每行数量不一样也能存
        var saved = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixItem("/菜单", 2, 1, 3) }
        });

        Assert.True(saved.Ok);

        var rows = Assert.IsType<JsonObject>(saved.Data)["items"]!.AsArray()[0]!["rows"]!.AsArray();

        Assert.Equal(3, rows.Count);
        Assert.Equal(2, rows[0]!.AsArray().Count);
        Assert.Single(rows[1]!.AsArray());
        Assert.Equal(3, rows[2]!.AsArray().Count);
        Assert.True(File.Exists(plugin.MatricesFile));
    }

    [Fact]
    public void Two_matrices_with_different_commands_are_both_kept()
    {
        var plugin = CreatePlugin();

        var saved = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                MatrixJson("help", "第一个矩阵", 1),
                MatrixJson("help2", "第二个矩阵", 1)
            }
        });

        Assert.True(saved.Ok);
        Assert.Equal("", saved.Message);

        var items = Assert.IsType<JsonObject>(saved.Data)["items"]!.AsArray();

        Assert.Equal(2, items.Count);
        Assert.Equal("help", items[0]!["command"]!.GetValue<string>());
        Assert.Equal("help2", items[1]!["command"]!.GetValue<string>());
        Assert.Equal(2, plugin.Matrices.Count);
        Assert.Equal("help2", plugin.Matrices[1].Command);
    }

    [Fact]
    public void Matrix_without_buttons_says_which_one_and_why()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixJson("help2", "只有命令和内容", 0) }
        });

        Assert.True(result.Ok);
        Assert.Contains("已跳过 1 条", result.Message);
        Assert.Contains("「help2」还没有按钮", result.Message);

        // 没通过校验的一条不会写进去，也不该被说成「重复」
        Assert.DoesNotContain("重复", result.Message);
        Assert.Empty(plugin.Matrices);
    }

    [Fact]
    public void Matrix_without_content_is_saved_for_text_kind()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixJson("help2", "", 2) }
        });

        Assert.True(result.Ok);
        Assert.Equal("", result.Message);
        Assert.Equal("", Assert.Single(plugin.Matrices).Content);
    }

    [Fact]
    public void Image_matrix_without_a_url_says_which_one_and_why()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray { MatrixJson("help2", "", 1, "image") }
        });

        Assert.True(result.Ok);
        Assert.Contains("「help2」选了图片，但没有填图片地址", result.Message);
        Assert.Empty(plugin.Matrices);
    }

    [Fact]
    public void Incomplete_matrix_does_not_block_a_later_valid_one()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                MatrixJson("help", "", 0),
                MatrixJson("help", "补全之后的内容", 1)
            }
        });

        Assert.True(result.Ok);
        Assert.Contains("「help」还没有按钮", result.Message);
        Assert.Equal("补全之后的内容", Assert.Single(plugin.Matrices).Content);
    }

    [Fact]
    public void Duplicate_matrix_command_is_reported_as_duplicate()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "keyboards", new JsonObject
        {
            ["action"] = "save",
            ["items"] = new JsonArray
            {
                MatrixJson("help", "第一个", 1),
                MatrixJson("help", "和第一个重名", 1)
            }
        });

        Assert.True(result.Ok);
        Assert.Contains("已跳过 1 条", result.Message);
        Assert.Contains("命令和前面重复", result.Message);
        Assert.Single(plugin.Matrices);
    }

    [Fact]
    public void Legacy_flat_buttons_are_migrated_to_rows()
    {
        var directory = Path.Combine(Root, "qa-legacy-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "Keyboards.json"), """
            [
              {
                "command": "/qa",
                "kind": "text",
                "content": "选一个",
                "columns": 3,
                "buttons": [
                  { "label": "A", "command": "/a" },
                  { "label": "B", "command": "/b" },
                  { "label": "C", "command": "/c" },
                  { "label": "D", "command": "/d" }
                ]
              }
            ]
            """);

        var plugin = new QaPlugin.PluginMain();

        Assert.True(plugin.Init(directory));
        Assert.True(plugin.Enable());

        // 老格式按 columns 切成 3 + 1，两行
        Assert.Equal(2, plugin.Matrices[0].Rows.Count);
        Assert.Equal(3, plugin.Matrices[0].Rows[0].Count);
        Assert.Single(plugin.Matrices[0].Rows[1]);

        var payload = ToQQ(Assert.Single(Send(plugin, "/qa")));

        Assert.Equal(2, payload.Keyboard!.Content!.Rows.Count);
    }

    [Fact]
    public void Panels_load_what_was_saved_before()
    {
        var directory = Path.Combine(Root, "qa-reload-" + Guid.NewGuid().ToString("N"));
        var first = new QaPlugin.PluginMain();

        Assert.True(first.Init(directory));
        Assert.True(first.SaveAnswers([new QaAnswer { Command = "/帮助", Content = "内容" }]).Ok);
        Assert.True(first.SaveMatrices(Matrix("/qa", "选一个", 2, 1)).Ok);

        var second = new QaPlugin.PluginMain();

        Assert.True(second.Init(directory));

        Assert.Single(second.Answers);
        Assert.Single(second.Matrices);

        var data = Assert.IsType<JsonObject>(Invoke(second, "answers", null).Data);

        Assert.Single(data["items"]!.AsArray());
    }

    [Fact]
    public void Unknown_panel_action_fails()
    {
        var plugin = CreatePlugin();

        var result = Invoke(plugin, "nope", null);

        Assert.False(result.Ok);
        Assert.Contains("未知操作", result.Message);
    }

    /// <summary>
    /// 造一个用临时目录的插件
    /// </summary>
    private QaPlugin.PluginMain CreatePlugin(Action<Dictionary<string, ConfigMap>>? configure = null,
        (string Command, string Content)[]? answers = null, QaMatrix[]? matrices = null)
    {
        var plugin = new QaPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "qa-" + Guid.NewGuid().ToString("N"))));
        Assert.True(plugin.Enable());

        var map = plugin.ConfigMap();

        configure?.Invoke(map);
        plugin.UpdateMap(map);

        if (answers is { Length: > 0 })
        {
            Assert.True(plugin.SaveAnswers(
                answers.Select(item => new QaAnswer { Command = item.Command, Content = item.Content }).ToList()).Ok);
        }

        if (matrices is { Length: > 0 })
        {
            Assert.True(plugin.SaveMatrices(matrices.ToList()).Ok);
        }

        return plugin;
    }

    /// <summary>
    /// 拼一个面板提交用的矩阵，buttonCount 是每行放几个（0 表示没有按钮）
    /// </summary>
    private static JsonObject MatrixJson(string command, string content, int buttonCount, string kind = "text")
    {
        var rows = new JsonArray();

        if (buttonCount > 0)
        {
            var row = new JsonArray();

            for (var i = 1; i <= buttonCount; i++)
            {
                row.Add(new JsonObject { ["label"] = $"按钮{i}", ["command"] = $"/{i}" });
            }

            rows.Add(row);
        }

        return new JsonObject
        {
            ["command"] = command,
            ["kind"] = kind,
            ["content"] = content,
            ["rows"] = rows
        };
    }

    /// <summary>
    /// 造一个按钮矩阵，rowSizes 是每一行放几个按钮
    /// </summary>
    private static QaMatrix[] Matrix(string command, string content, params int[] rowSizes)
    {
        var index = 1;
        var rows = new List<List<QaMatrixButton>>();

        foreach (var size in rowSizes)
        {
            var row = new List<QaMatrixButton>();

            for (var i = 0; i < size; i++)
            {
                row.Add(new QaMatrixButton { Label = $"按钮{index}", Command = $"/按钮{index}" });
                index++;
            }

            rows.Add(row);
        }

        return [new QaMatrix { Command = command, Content = content, Rows = rows }];
    }

    /// <summary>
    /// 调一下面板接口
    /// </summary>
    private static PanelResult Invoke(QaPlugin.PluginMain plugin, string key, JsonNode? argument)
    {
        return plugin.InvokePanelAction(key, argument).GetAwaiter().GetResult();
    }

    /// <summary>
    /// 发一条消息，拿回复
    /// </summary>
    private static List<BaseMessage> Send(QaPlugin.PluginMain plugin, string text,
        string proxyId = Qq, MessageSenderType senderType = MessageSenderType.Group,
        string sender = "tester", Guid? uuid = null)
    {
        return plugin.Handle(new ProxyMessage
        {
            Id = proxyId,
            Uuid = uuid ?? Guid.Empty,
            SenderType = senderType,
            Sender = sender,
            Target = "target",
            Message = new TextMessage(text)
        });
    }

    /// <summary>
    /// 按 QQ 代理的方式解开直通消息
    /// </summary>
    private static SendGroupMessageObj ToQQ(BaseMessage message)
    {
        var raw = Assert.IsType<RawMessage>(message);

        Assert.Equal(QQMessage.SendName, raw.Name);

        return raw.Payload.Deserialize(QQJsonContext.Default.SendGroupMessageObj)!;
    }

    private static void SetString(Dictionary<string, ConfigMap> map, string key, string value)
    {
        ((ConfigStringMap)map[key]).Value = value;
    }

    private static void SetBool(Dictionary<string, ConfigMap> map, string key, bool value)
    {
        ((ConfigBoolMap)map[key]).Value = value;
    }

    private static void SetInt(Dictionary<string, ConfigMap> map, string key, int value)
    {
        ((ConfigIntMap)map[key]).Value = value;
    }

    private static void SetEnum(Dictionary<string, ConfigMap> map, string key, string value)
    {
        ((ConfigEnumMap)map[key]).Value = value;
    }
}