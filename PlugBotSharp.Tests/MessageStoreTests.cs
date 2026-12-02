using Microsoft.Data.Sqlite;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core.Storage;

namespace PlugBotSharp.Tests;

/// <summary>
/// 消息库：写入、方向过滤、关键字过滤
/// </summary>
public class MessageStoreTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), "pbs-msg-" + Guid.NewGuid().ToString("N") + ".db");

    public MessageStoreTests()
    {
        MessageStore.Init(_file, true, 7);
    }

    [Fact]
    public void Incoming_and_outgoing_messages_are_stored()
    {
        Assert.True(MessageStore.Enabled);

        var uuid = Guid.NewGuid();

        MessageStore.RecordIncoming(new ProxyMessage
        {
            Id = "test-msg-store",
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            Sender = "alice",
            Target = "group-1",
            ReplyId = "m1",
            Message = new TextMessage("hello world")
        });

        MessageStore.RecordOutgoing(new ProxyMessage
        {
            Id = "test-msg-store",
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            Sender = "alice",
            Target = "group-1",
            Message = new TextMessage("")
        }, new TextMessage("pong"), "demo");

        WaitIdle();

        var incoming = MessageStore.Query(new MessageQuery { Component = "test-msg-store" });
        var outgoing = MessageStore.Query(new MessageQuery { Component = "demo", Direction = "out" });

        Assert.Equal(1, incoming.Total);
        Assert.Equal("hello world", incoming.Items[0].Content);
        Assert.Equal("in", incoming.Items[0].Direction);
        Assert.Equal("alice", incoming.Items[0].Sender);
        Assert.Equal("m1", incoming.Items[0].ReplyId);
        Assert.Equal(uuid.ToString(), incoming.Items[0].SourceInstance);

        Assert.Equal(1, outgoing.Total);
        Assert.Equal("pong", outgoing.Items[0].Content);
        Assert.Equal("out", outgoing.Items[0].Direction);
        Assert.Equal(uuid.ToString(), outgoing.Items[0].SourceInstance);
    }

    [Fact]
    public void Proxy_source_is_split_into_component_and_instance()
    {
        var target = Guid.NewGuid();
        var source = Guid.NewGuid();

        var context = new ProxyMessage
        {
            Id = "qqproxy",
            Uuid = target,
            SenderType = MessageSenderType.Group,
            Sender = "alice",
            Target = "group-1",
            Message = new TextMessage("hello")
        };

        MessageStore.RecordOutgoing(context, new TextMessage("reply"), "gscoreproxy/" + source);

        WaitIdle();

        var page = MessageStore.Query(new MessageQuery { Direction = "out" });

        Assert.Equal(1, page.Total);
        Assert.Equal("gscoreproxy", page.Items[0].Component);
        Assert.Equal(source.ToString(), page.Items[0].SourceInstance);
        Assert.Equal(target.ToString(), page.Items[0].Instance);
    }

    [Fact]
    public void Duplicate_incoming_from_two_proxies_is_recorded_once()
    {
        var uuid = Guid.NewGuid();
        var context = new ProxyMessage
        {
            Id = "qqproxy",
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            Sender = "alice",
            Target = "group-1",
            ReplyId = "dup-1",
            Message = new TextMessage("same message")
        };

        // 桥接场景：同一个平台消息被两个代理各收到一次
        MessageStore.RecordIncoming(context);
        MessageStore.RecordIncoming(context with
        {
            Id = "gscoreproxy",
            Uuid = Guid.NewGuid(),
            ReplyId = "dup-2"
        });

        WaitIdle();

        Assert.Equal(1, MessageStore.Query(new MessageQuery { Direction = "in" }).Total);
    }

    [Fact]
    public void Forwarded_message_is_not_recorded_as_outgoing()
    {
        var uuid = Guid.NewGuid();
        var context = new ProxyMessage
        {
            Id = "qqproxy",
            Uuid = uuid,
            SenderType = MessageSenderType.Group,
            Sender = "alice",
            Target = "group-1",
            ReplyId = "fwd-1",
            Message = new TextMessage("forward me")
        };

        MessageStore.RecordIncoming(context);

        // 原样转发给另一个代理，不应该再记一条 out
        MessageStore.RecordOutgoing(context, new TextMessage("forward me"), "bridge");

        WaitIdle();

        Assert.Equal(1, MessageStore.Query(new MessageQuery()).Total);
        Assert.Equal(1, MessageStore.Query(new MessageQuery { Direction = "in" }).Total);
        Assert.Equal(0, MessageStore.Query(new MessageQuery { Direction = "out" }).Total);
    }

    [Fact]
    public void Old_database_is_migrated_with_source_instance()
    {
        MessageStore.Stop();

        var file = Path.Combine(Path.GetTempPath(), "pbs-old-" + Guid.NewGuid().ToString("N") + ".db");

        try
        {
            using (var conn = new SqliteConnection($"Data Source={file}"))
            {
                conn.Open();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE Messages (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Time TEXT NOT NULL,
                        Direction TEXT NOT NULL,
                        Component TEXT NOT NULL DEFAULT '',
                        Instance TEXT NOT NULL DEFAULT '',
                        SenderType TEXT NOT NULL DEFAULT '',
                        Sender TEXT NOT NULL DEFAULT '',
                        Target TEXT NOT NULL DEFAULT '',
                        ReplyId TEXT NOT NULL DEFAULT '',
                        Type TEXT NOT NULL DEFAULT '',
                        Content TEXT NOT NULL DEFAULT ''
                    );

                    INSERT INTO Messages (Time, Direction, Component, Instance, SenderType, Sender, Target, ReplyId, Type, Content)
                    VALUES ('2026-01-01 00:00:00.000', 'out', 'gscoreproxy/98c0f03f', 'target-uuid',
                            'Group', 'alice', 'group-1', '', 'Text', 'hello');
                    """;
                cmd.ExecuteNonQuery();
            }

            MessageStore.Init(file, true, 7);
            WaitIdle();

            var page = MessageStore.Query(new MessageQuery { Direction = "out" });

            Assert.Equal(1, page.Total);
            Assert.Equal("gscoreproxy", page.Items[0].Component);
            Assert.Equal("98c0f03f", page.Items[0].SourceInstance);
            Assert.Equal("target-uuid", page.Items[0].Instance);
        }
        finally
        {
            MessageStore.Stop();

            try
            {
                File.Delete(file);
                File.Delete(file + "-wal");
                File.Delete(file + "-shm");
            }
            catch
            {
                // 临时文件删不掉不影响测试结果
            }
        }
    }

    [Fact]
    public void Keyword_filters_content()
    {
        MessageStore.RecordIncoming(new ProxyMessage
        {
            Id = "test-msg-keyword",
            Uuid = Guid.NewGuid(),
            SenderType = MessageSenderType.User,
            Sender = "bob",
            Message = new TextMessage("找一下这个词 alpha")
        });

        WaitIdle();

        Assert.Equal(1, MessageStore.Query(new MessageQuery { Component = "test-msg-keyword", Keyword = "alpha" }).Total);
        Assert.Equal(0, MessageStore.Query(new MessageQuery { Component = "test-msg-keyword", Keyword = "beta" }).Total);
    }

    [Fact]
    public void Time_range_filters_rows()
    {
        MessageStore.RecordIncoming(new ProxyMessage
        {
            Id = "test-msg-time",
            Uuid = Guid.NewGuid(),
            SenderType = MessageSenderType.User,
            Sender = "carol",
            Message = new TextMessage("timed")
        });

        WaitIdle();

        var future = MessageStore.Query(new MessageQuery { Component = "test-msg-time", From = DateTime.Now.AddMinutes(1) });
        var past = MessageStore.Query(new MessageQuery { Component = "test-msg-time", From = DateTime.Now.AddMinutes(-1) });

        Assert.Equal(0, future.Total);
        Assert.Equal(1, past.Total);
    }

    /// <summary>
    /// 等后台写入把队列清空
    /// </summary>
    private static void WaitIdle()
    {
        var deadline = DateTime.Now.AddSeconds(5);

        while (MessageStore.Pending > 0 && DateTime.Now < deadline)
        {
            Thread.Sleep(20);
        }

        Assert.Equal(0, MessageStore.Pending);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        MessageStore.Stop();

        try
        {
            File.Delete(_file);
            File.Delete(_file + "-wal");
            File.Delete(_file + "-shm");
        }
        catch
        {
            // 临时文件删不掉不影响测试结果
        }
    }
}
