using System.Net;
using System.Net.Sockets;
using System.Text;
using McPingPlugin;
using McPingPlugin.Ping;
using McPingPlugin.Render;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Http;
using SkiaSharp;

namespace PlugBotSharp.Tests;

/// <summary>
/// McPing 插件：地址 / 命令解析、Java 和基岩版协议、MOTD 渲染、插件端到端
/// </summary>
public class McPingPluginTests : ComponentTestBase
{
    /// <summary>
    /// 一张 1x1 的 PNG，当服务端图标用
    /// </summary>
    private const string OnePixelPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    /// <summary>
    /// 一份带格式、模组、玩家取样和图标的状态响应
    /// </summary>
    private const string StatusJson = """
        {
          "version": { "name": "1.21.4", "protocol": 769 },
          "players": {
            "max": 20,
            "online": 3,
            "sample": [ { "name": "Alex", "id": "1" }, { "name": "Steve", "id": "2" } ]
          },
          "description": { "text": "Hello ", "extra": [ { "text": "World", "color": "red", "bold": true }, " tail" ] },
          "favicon": "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==",
          "modinfo": { "type": "FML", "modList": [ { "modid": "a", "version": "1" }, { "modid": "b", "version": "2" } ] }
        }
        """;

    [Theory]
    [InlineData("mc.example.com", "mc.example.com", null)]
    [InlineData("mc.example.com:25566", "mc.example.com", 25566)]
    [InlineData("  play.example.com  ", "play.example.com", null)]
    [InlineData("minecraft://mc.example.com:25565", "mc.example.com", 25565)]
    [InlineData("[::1]:25566", "::1", 25566)]
    [InlineData("[::1]", "::1", null)]
    [InlineData("2001:db8::1", "2001:db8::1", null)]
    [InlineData("mc.example.com：25566", "mc.example.com", 25566)]
    [InlineData("mc.example.com：２５５６６", "mc.example.com", 25566)]
    [InlineData("[::1]：25566", "::1", 25566)]
    public void Address_is_parsed(string input, string host, int? port)
    {
        Assert.True(ServerAddress.TryParse(input, out var address));
        Assert.Equal(host, address.Host);
        Assert.Equal(port, address.Port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("mc.example.com:0")]
    [InlineData("mc.example.com:70000")]
    [InlineData("mc.example.com:abc")]
    [InlineData("[::1")]
    [InlineData("bad host")]
    public void Invalid_address_is_rejected(string input)
    {
        Assert.False(ServerAddress.TryParse(input, out _));
    }

    [Fact]
    public void Command_without_argument_uses_default_server()
    {
        var command = McPingCommandParser.Parse("/mc", "/mc", "mc.example.com");

        Assert.Equal(McPingCommandKind.Query, command.Kind);
        Assert.Equal("mc.example.com", command.Address);
    }

    [Fact]
    public async Task Panel_clears_the_cache_and_images()
    {
        var plugin = CreatePlugin();

        try
        {
            Directory.CreateDirectory(plugin.ImageDirectory);

            var file = Path.Combine(plugin.ImageDirectory, "probe.png");

            await File.WriteAllBytesAsync(file, [1, 2, 3]);

            var view = Assert.Single(plugin.GetPanelView());

            Assert.Contains(view.Buttons, item => item.Key == "clear-cache");

            var result = await plugin.InvokePanelAction("clear-cache");

            Assert.True(result.Ok);
            Assert.Contains("已清理", result.Message);
            Assert.False(File.Exists(file));
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Help_text_is_editable()
    {
        var config = new McPingConfig
        {
            Head = "/mc",
            DefaultServer = "play.example.com",
            Help = "自己写：{prefix} / {server} / 默认{default}"
        };

        Assert.Equal("自己写：/mc / play.example.com / 默认\n只发 /mc 时查询默认服务器：play.example.com",
            config.ResolveHelp());
    }

    [Fact]
    public void Custom_help_is_used_in_error_replies()
    {
        var command = McPingCommandParser.Parse("/mc a b c", "/mc", "", "自定义用法");

        Assert.Equal(McPingCommandKind.Invalid, command.Kind);
        Assert.Contains("自定义用法", command.Message);
    }

    [Fact]
    public async Task Plugin_replies_the_configured_help()
    {
        var plugin = CreatePlugin(new() { ["Help"] = "自己的帮助：{prefix}" });

        try
        {
            var replies = await SendAsync(plugin, "/mc");

            Assert.Equal("自己的帮助：/mc", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Fact]
    public void Command_without_argument_and_default_returns_help()
    {
        var command = McPingCommandParser.Parse("/mc", "/mc", "");

        Assert.Equal(McPingCommandKind.Help, command.Kind);
        Assert.Contains("用法", command.Message);
    }

    [Theory]
    [InlineData("/mc mc.example.com", "mc.example.com")]
    [InlineData("/mc mc.example.com 25566", "mc.example.com:25566")]
    [InlineData("/MC play.example.com", "play.example.com")]
    [InlineData("/mc mc.example.com：25566", "mc.example.com:25566")]
    [InlineData("/mc mc.example.com：２５５６６", "mc.example.com:25566")]
    [InlineData("/mc mc.example.com： 25566", "mc.example.com:25566")]
    [InlineData("/mc mc.example.com ２５５６６", "mc.example.com:25566")]
    public void Command_with_address_is_a_query(string text, string address)
    {
        var command = McPingCommandParser.Parse(text, "/mc", "");

        Assert.Equal(McPingCommandKind.Query, command.Kind);
        Assert.Equal(address, command.Address);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("/mcping mc.example.com")]
    [InlineData("/mcx")]
    public void Other_messages_are_ignored(string text)
    {
        Assert.False(McPingCommandParser.Parse(text, "/mc", "").IsCommand);
    }

    [Fact]
    public void Chinese_colon_without_a_port_is_rejected()
    {
        var command = McPingCommandParser.Parse("/mc mc.example.com：", "/mc", "");

        Assert.Equal(McPingCommandKind.Invalid, command.Kind);
        Assert.Contains("不合法", command.Message);
    }

    [Fact]
    public void Command_with_bad_port_reports_an_error()
    {
        var command = McPingCommandParser.Parse("/mc mc.example.com notaport", "/mc", "");

        Assert.Equal(McPingCommandKind.Invalid, command.Kind);
        Assert.Contains("不合法", command.Message);
    }

    [Fact]
    public void Legacy_color_codes_are_parsed()
    {
        var chat = MotdText.FromLegacy("§aHello §lWorld");

        Assert.Equal("Hello World", MotdText.ToPlain(chat));

        var runs = MotdText.Flatten(chat);

        Assert.Equal("#55FF55", runs[0].Style.Color);
        Assert.True(runs[1].Style.Bold);
    }

    [Fact]
    public void Json_description_accepts_string_and_nested_extra()
    {
        var fromString = MotdJson.ParseChat("\"§cRed\"");
        Assert.Equal("Red", MotdText.ToPlain(fromString));

        var fromObject = MotdJson.ParseChat("""
            { "text": "A", "color": "gold", "extra": [ "B", { "text": "C", "bold": true } ] }
            """);

        Assert.Equal("ABC", MotdText.ToPlain(fromObject));

        var runs = MotdText.Flatten(fromObject);

        Assert.Equal("#FFAA00", runs[0].Style.Color);
        Assert.True(runs[^1].Style.Bold);
    }

    [Fact]
    public async Task Java_ping_reads_the_status_response()
    {
        await using var server = new FakeJavaServer(StatusJson);

        var result = await JavaPinger.PingAsync("127.0.0.1", server.Port, "127.0.0.1",
            $"127.0.0.1:{server.Port}", 5000, CancellationToken.None);

        Assert.Equal(PingEdition.Java, result.Edition);
        Assert.Equal(server.Port, server.SeenPort);
        Assert.Equal(754, server.SeenProtocol);
        Assert.Equal("1.21.4", result.VersionName);
        Assert.Equal(769, result.Protocol);
        Assert.Equal(3, result.Online);
        Assert.Equal(20, result.Max);
        Assert.Equal(2, result.ModCount);
        Assert.Equal(new[] { "Alex", "Steve" }, result.PlayerNames);
        Assert.Equal("Hello World tail", MotdText.ToPlain(result.Description));
        Assert.NotNull(result.Favicon);
        Assert.Equal(Convert.FromBase64String(OnePixelPng), result.Favicon);
    }

    [Fact]
    public async Task Bedrock_ping_reads_the_pong()
    {
        const string payload = "MCPE;§aBedrock Server;712;1.21.0;5;20;12345;§bSecond line;Survival;1;19132;19133;";

        await using var server = new FakeBedrockServer(payload);

        var result = await BedrockPinger.PingAsync("127.0.0.1", server.Port, "127.0.0.1", 5000,
            CancellationToken.None);

        Assert.Equal(PingEdition.Bedrock, result.Edition);
        Assert.Equal("1.21.0", result.VersionName);
        Assert.Equal(5, result.Online);
        Assert.Equal(20, result.Max);
        Assert.Equal("Survival", result.GameMode);
        Assert.Contains("Bedrock Server", MotdText.ToPlain(result.Description));
        Assert.Contains("Second line", MotdText.ToPlain(result.Description));
    }

    [Fact]
    public async Task Server_pinger_falls_back_to_bedrock()
    {
        // 同一个端口上只有基岩版服务，Java 连不上会自动往下试
        var port = GetFreeUdpPort();

        await using var bedrock =
            new FakeBedrockServer("MCPE;Fallback;712;1.21.0;1;10;1;;Creative;1;19132;19133;", port);

        var pinger = new ServerPinger();
        var result = await pinger.PingAsync($"127.0.0.1:{bedrock.Port}",
            new PingSettings { TimeoutMs = 2000, EnableSrv = false, EnableBedrock = true, EnableLegacy = false });

        Assert.Equal(PingEdition.Bedrock, result.Edition);
        Assert.Equal("Fallback", MotdText.ToPlain(result.Description));
    }

    [Fact]
    public void Renderer_produces_a_png()
    {
        var result = BuildResult();

        using var renderer = new MotdImageRenderer(new MotdTheme());
        var png = renderer.RenderPng(result);

        Assert.True(png.Length > 500);

        using var bitmap = SKBitmap.Decode(png);

        Assert.NotNull(bitmap);
        Assert.Equal(660, bitmap.Width);
        Assert.True(bitmap.Height >= 84);
    }

    [Fact]
    public void Renderer_grows_for_multi_line_motd()
    {
        var result = BuildResult("§a第一行\n§b第二行\n§c第三行\n§d第四行");

        using var renderer = new MotdImageRenderer(new MotdTheme { MaxMotdLines = 4 });
        using var bitmap = SKBitmap.Decode(renderer.RenderPng(result));

        Assert.NotNull(bitmap);
        Assert.True(bitmap.Height > 84);
    }

    [Fact]
    public async Task Plugin_replies_with_an_image()
    {
        await using var server = new FakeJavaServer(StatusJson);
        var plugin = CreatePlugin();

        try
        {
            var replies = await SendAsync(plugin, $"/mc 127.0.0.1:{server.Port}");

            Assert.Equal(2, replies.Count);
            Assert.StartsWith("正在获取", Assert.IsType<TextMessage>(replies[0]).Text);

            var image = Assert.IsType<ImageFileMessage>(replies[1]);

            Assert.True(File.Exists(image.File));
            Assert.Equal(ImageType.Png, image.ImageType);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(image.File).Take(4).ToArray());
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public async Task Plugin_replies_with_text_when_text_only()
    {
        await using var server = new FakeJavaServer(StatusJson);
        var plugin = CreatePlugin(new() { ["TextOnly"] = true });

        try
        {
            var replies = await SendAsync(plugin, $"/mc 127.0.0.1:{server.Port}");

            Assert.Equal(2, replies.Count);
            Assert.Contains("在线：3/20", Assert.IsType<TextMessage>(replies[1]).Text);
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public async Task Plugin_cooldown_blocks_the_second_query()
    {
        await using var server = new FakeJavaServer(StatusJson);
        var plugin = CreatePlugin();

        try
        {
            // 同一个人、同一个实例再查一次
            var uuid = Guid.NewGuid();
            var first = await SendAsync(plugin, $"/mc 127.0.0.1:{server.Port}", uuid: uuid);
            Assert.Equal(2, first.Count);

            var second = await SendAsync(plugin, $"/mc 127.0.0.1:{server.Port}", uuid: uuid);

            Assert.Contains("查询过于频繁", Assert.IsType<TextMessage>(Assert.Single(second)).Text);
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public async Task Plugin_reads_the_command_from_a_list_message()
    {
        await using var server = new FakeJavaServer(StatusJson);
        var plugin = CreatePlugin();

        try
        {
            // OneBot 群里 @机器人 再发话，消息是列表形式的
            var replies = await SendAsync(plugin,
                new ListMessage(new MentionMessage("bot"), new TextMessage($"/mc 127.0.0.1:{server.Port}")));

            Assert.Equal(2, replies.Count);
            Assert.IsType<ImageFileMessage>(replies[1]);
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public async Task Plugin_reports_usage_when_there_is_no_default_server()
    {
        var plugin = CreatePlugin();

        try
        {
            var replies = await SendAsync(plugin, "/mc");

            Assert.Contains("用法", Assert.IsType<TextMessage>(Assert.Single(replies)).Text);
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public async Task Plugin_reports_a_failure_for_a_closed_port()
    {
        var plugin = CreatePlugin(new()
        {
            ["EnableBedrock"] = false,
            ["EnableLegacy"] = false,
            ["EnableSrv"] = false,
            ["TimeoutMs"] = 1000
        });

        try
        {
            // 本机上一个基本不会有人监听的端口
            var replies = await SendAsync(plugin, "/mc 127.0.0.1:1");

            Assert.Equal(2, replies.Count);
            Assert.Contains("失败", Assert.IsType<TextMessage>(replies[1]).Text);
        }
        finally
        {
            plugin.Unload();
            Cleanup(plugin);
        }
    }

    [Fact]
    public void Plugin_declares_states()
    {
        var plugin = new McPingPlugin.PluginMain();

        plugin.Init(Path.Combine(Root, "mcping-config"));
        plugin.RegisterEventHook(new ComponentRegister(plugin, "mcping"));

        try
        {
            var states = StateRegistry.Get(plugin);

            Assert.True(states.ContainsKey("queries"));
            Assert.True(states.ContainsKey("failures"));
            Assert.True(states.ContainsKey("recent"));
            Assert.Equal(0, Convert.ToInt32(states["queries"].Value));
        }
        finally
        {
            EventManager.Unregister(plugin);
        }
    }

    /// <summary>
    /// 找一个空闲的 UDP 端口
    /// </summary>
    private static int GetFreeUdpPort()
    {
        using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));

        return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
    }

    /// <summary>
    /// 造一个查询结果
    /// </summary>
    private static PingResult BuildResult(string motd = "§aMcPing §lTest §r| §bHello")
    {
        return new PingResult
        {
            Query = "mc.example.com",
            Host = "mc.example.com",
            Port = 25565,
            Edition = PingEdition.Java,
            VersionName = "1.21.4",
            Protocol = 769,
            Online = 12,
            Max = 100,
            ModCount = 3,
            PlayerNames = ["Alex", "Steve"],
            Description = MotdText.FromLegacy(motd),
            PingMs = 23
        };
    }

    /// <summary>
    /// 建一个用临时目录的插件
    /// </summary>
    private McPingPlugin.PluginMain CreatePlugin(Dictionary<string, object>? overrides = null)
    {
        var plugin = new McPingPlugin.PluginMain();

        Assert.True(plugin.Init(Path.Combine(Root, "mcping-" + Guid.NewGuid().ToString("N"))));
        Assert.True(plugin.Enable());

        var map = plugin.ConfigMap();

        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                switch (map[key])
                {
                    case ConfigIntMap item when value is int number:
                        item.Value = number;
                        break;
                    case ConfigBoolMap item when value is bool flag:
                        item.Value = flag;
                        break;
                    case ConfigStringMap item when value is string text:
                        item.Value = text;
                        break;
                }
            }
        }

        plugin.UpdateMap(map);

        return plugin;
    }

    /// <summary>
    /// 发一条消息，收下所有回复
    /// </summary>
    private static Task<List<BaseMessage>> SendAsync(McPingPlugin.PluginMain plugin, string text,
        string sender = "tester", Guid? uuid = null)
    {
        return SendAsync(plugin, new TextMessage(text), sender, uuid);
    }

    /// <summary>
    /// 发一条消息，收下所有回复
    /// </summary>
    private static async Task<List<BaseMessage>> SendAsync(McPingPlugin.PluginMain plugin, BaseMessage content,
        string sender = "tester", Guid? uuid = null)
    {
        var replies = new List<BaseMessage>();
        var message = new ProxyMessage
        {
            Id = "qq",
            Uuid = uuid ?? Guid.NewGuid(),
            SenderType = MessageSenderType.Group,
            Sender = sender,
            Target = "group",
            Message = content
        };

        await plugin.ExecuteAsync(message, reply =>
        {
            lock (replies)
            {
                replies.Add(reply);
            }

            return Task.CompletedTask;
        }).WaitAsync(TimeSpan.FromSeconds(20));

        return replies;
    }

    /// <summary>
    /// 删掉临时目录
    /// </summary>
    private static void Cleanup(McPingPlugin.PluginMain plugin)
    {
        var directory = Path.GetDirectoryName(plugin.ConfigFile);

        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            Directory.Delete(directory, true);
        }
        catch
        {
            // 删不掉不影响测试结果
        }
    }

    /// <summary>
    /// 假 Java 版服务端，只做状态查询，顺手把收到的握手记下来
    /// </summary>
    private sealed class FakeJavaServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        public FakeJavaServer(string json)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _loop = Task.Run(() => LoopAsync(json, _cts.Token));
        }

        public int Port { get; }

        public int SeenPort { get; private set; }

        public int SeenProtocol { get; private set; }

        public string? SeenHost { get; private set; }

        private async Task LoopAsync(string json, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;

                try
                {
                    client = await _listener.AcceptTcpClientAsync(token);
                }
                catch
                {
                    return;
                }

                _ = Task.Run(() => ServeAsync(client, json, token), CancellationToken.None);
            }
        }

        private async Task ServeAsync(TcpClient client, string json, CancellationToken token)
        {
            try
            {
                using (client)
                {
                    var stream = client.GetStream();
                    var handshake = await MinecraftProtocol.ReadPacketAsync(stream, token);
                    var offset = 0;

                    Assert.Equal(0x00, MinecraftProtocol.ReadVarInt(handshake, ref offset));
                    SeenProtocol = MinecraftProtocol.ReadVarInt(handshake, ref offset);
                    SeenHost = MinecraftProtocol.ReadString(handshake, ref offset);
                    SeenPort = (handshake[offset] << 8) | handshake[offset + 1];

                    var request = await MinecraftProtocol.ReadPacketAsync(stream, token);
                    var requestOffset = 0;

                    Assert.Equal(0x00, MinecraftProtocol.ReadVarInt(request, ref requestOffset));

                    var body = Encoding.UTF8.GetBytes(json);

                    using var payload = new MemoryStream();
                    MinecraftProtocol.WriteVarInt(payload, 0x00);
                    MinecraftProtocol.WriteVarInt(payload, body.Length);
                    payload.Write(body);

                    var bytes = payload.ToArray();

                    using var packet = new MemoryStream();
                    MinecraftProtocol.WriteVarInt(packet, bytes.Length);
                    packet.Write(bytes);

                    await stream.WriteAsync(packet.ToArray(), token);
                    await stream.FlushAsync(token);
                }
            }
            catch
            {
                // 客户端提前断开之类，忽略
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            _listener.Stop();

            try
            {
                await _loop;
            }
            catch
            {
                // 退出时的异常不用管
            }

            _cts.Dispose();
        }
    }

    /// <summary>
    /// 假基岩版服务端，收到 unconnected ping 就回 pong
    /// </summary>
    private sealed class FakeBedrockServer : IAsyncDisposable
    {
        private readonly UdpClient _udp;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        public FakeBedrockServer(string payload, int? port = null)
        {
            _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port ?? 0));
            Port = ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;
            _loop = Task.Run(() => LoopAsync(payload, _cts.Token));
        }

        public int Port { get; }

        private async Task LoopAsync(string payload, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                IPEndPoint remote;

                try
                {
                    var received = await _udp.ReceiveAsync(token);
                    remote = received.RemoteEndPoint;
                }
                catch
                {
                    return;
                }

                var text = Encoding.UTF8.GetBytes(payload);
                var buffer = new byte[35 + text.Length];

                buffer[0] = 0x1C;
                BitConverter.TryWriteBytes(buffer.AsSpan(1, 8),
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                buffer[33] = (byte)(text.Length >> 8);
                buffer[34] = (byte)(text.Length & 0xFF);
                text.CopyTo(buffer, 35);

                try
                {
                    await _udp.SendAsync(buffer, buffer.Length, remote);
                }
                catch
                {
                    return;
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            _udp.Dispose();

            try
            {
                await _loop;
            }
            catch
            {
                // 退出时的异常不用管
            }

            _cts.Dispose();
        }
    }
}