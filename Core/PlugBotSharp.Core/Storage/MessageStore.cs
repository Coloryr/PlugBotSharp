using System.Globalization;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using NLog;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.Core.Http;

namespace PlugBotSharp.Core.Storage;

/// <summary>
/// 一条消息记录
/// </summary>
internal sealed record MessageRecord
{
    public long Id { get; init; }
    public DateTime Time { get; init; }
    /// <summary>
    /// in 收到，out 发出
    /// </summary>
    public string Direction { get; init; } = "";
    public string Component { get; init; } = "";
    /// <summary>
    /// 目标实例 uuid：消息发到哪个实例
    /// </summary>
    public string Instance { get; init; } = "";
    /// <summary>
    /// 来源实例 uuid：这条消息是哪个代理实例收 / 发的，导入的历史数据里可能是机器人 id
    /// </summary>
    public string SourceInstance { get; init; } = "";
    public string SenderType { get; init; } = "";
    public string Sender { get; init; } = "";
    public string Target { get; init; } = "";
    public string ReplyId { get; init; } = "";
    public string Type { get; init; } = "";
    public string Content { get; init; } = "";
}

/// <summary>
/// 消息查询条件
/// </summary>
internal sealed record MessageQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? Direction { get; init; }
    public string? Component { get; init; }
    public string? Instance { get; init; }
    public string? Type { get; init; }
    public string? Keyword { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
}

/// <summary>
/// 一页消息
/// </summary>
internal sealed record MessagePage(int Total, IReadOnlyList<MessageRecord> Items);

/// <summary>
/// 本地消息库：收到和发出的消息都进 SQLite，面板按条件查。
/// 写入走后台队列，不阻塞分发；读取用独立连接，开 WAL。
/// </summary>
internal static class MessageStore
{
    /// <summary>
    /// 消息内容最多存这么多字符
    /// </summary>
    private const int MaxContent = 4000;

    /// <summary>
    /// 队列上限，满了丢最旧的，避免内存涨爆
    /// </summary>
    private const int QueueLimit = 20000;

    private static readonly Logger Log = LogManager.GetLogger(nameof(MessageStore));

    /// <summary>
    /// 写入队列，每次 Init 重建，方便测试里反复开关
    /// </summary>
    private static Channel<MessageRecord> s_queue = CreateQueue();

    private static string s_connectionString = "";
    private static bool s_enabled;
    private static int s_retentionDays = 7;
    private static int s_pending;

    private static Task? s_writer;
    private static CancellationTokenSource? s_cts;
    private static DateTime s_lastCleanup = DateTime.MinValue;

    /// <summary>
    /// 是否启用
    /// </summary>
    public static bool Enabled => s_enabled;

    /// <summary>
    /// 还没落库的条数，测试用
    /// </summary>
    internal static int Pending => Volatile.Read(ref s_pending);

    /// <summary>
    /// 初始化消息库
    /// </summary>
    /// <param name="file">数据库文件</param>
    /// <param name="enabled">是否记录</param>
    /// <param name="retentionDays">保留天数</param>
    public static void Init(string file, bool enabled, int retentionDays)
    {
        s_enabled = enabled;
        // 0 表示永久保留，迁移进来的历史消息不会被清理
        s_retentionDays = retentionDays <= 0 ? 0 : Math.Clamp(retentionDays, 1, 3650);

        if (!enabled)
        {
            return;
        }

        try
        {
            var folder = Path.GetDirectoryName(file);

            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            s_connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = file,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared
            }.ToString();

            using (var conn = Open())
            {
                Exec(conn, "PRAGMA journal_mode=WAL;");
                Exec(conn, "PRAGMA synchronous=NORMAL;");
                Exec(conn, """
                    CREATE TABLE IF NOT EXISTS Messages (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Time TEXT NOT NULL,
                        Direction TEXT NOT NULL,
                        Component TEXT NOT NULL DEFAULT '',
                        Instance TEXT NOT NULL DEFAULT '',
                        SourceInstance TEXT NOT NULL DEFAULT '',
                        SenderType TEXT NOT NULL DEFAULT '',
                        Sender TEXT NOT NULL DEFAULT '',
                        Target TEXT NOT NULL DEFAULT '',
                        ReplyId TEXT NOT NULL DEFAULT '',
                        Type TEXT NOT NULL DEFAULT '',
                        Content TEXT NOT NULL DEFAULT ''
                    );
                    CREATE INDEX IF NOT EXISTS IX_Messages_Time ON Messages(Time);
                    CREATE INDEX IF NOT EXISTS IX_Messages_Component ON Messages(Component);
                    CREATE INDEX IF NOT EXISTS IX_Messages_Direction ON Messages(Direction);
                    CREATE INDEX IF NOT EXISTS IX_Messages_ReplyId ON Messages(ReplyId);
                    """);

                // 旧库没有来源实例列，补上并把以前塞在 Component 里的后缀拆出来
                EnsureSourceInstance(conn);
                Exec(conn, "CREATE INDEX IF NOT EXISTS IX_Messages_SourceInstance ON Messages(SourceInstance);");
            }

            s_queue = CreateQueue();
            Interlocked.Exchange(ref s_pending, 0);

            s_cts = new CancellationTokenSource();
            s_writer = Task.Run(() => WriteLoopAsync(s_queue, s_cts.Token));

            Log.Info(s_retentionDays == 0
                ? $"消息库已启用：{file}，永久保留"
                : $"消息库已启用：{file}，保留 {s_retentionDays} 天");
        }
        catch (Exception e)
        {
            s_enabled = false;
            Log.Error(e, "消息库初始化失败，本次不记录消息");
        }
    }

    /// <summary>
    /// 旧库补上 SourceInstance 列，并把以前拼在 Component 里的 /实例 拆开
    /// </summary>
    private static void EnsureSourceInstance(SqliteConnection conn)
    {
        var exists = false;

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info(Messages)";

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), "SourceInstance", StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }

        if (exists)
        {
            return;
        }

        Exec(conn, "ALTER TABLE Messages ADD COLUMN SourceInstance TEXT NOT NULL DEFAULT ''");
        Exec(conn, """
            UPDATE Messages
            SET SourceInstance = substr(Component, instr(Component, '/') + 1)
            WHERE instr(Component, '/') > 0
            """);
        Exec(conn, """
            UPDATE Messages
            SET Component = substr(Component, 1, instr(Component, '/') - 1)
            WHERE instr(Component, '/') > 0
            """);
        Exec(conn, "UPDATE Messages SET SourceInstance = Instance WHERE SourceInstance = ''");
    }

    /// <summary>
    /// 记一条收到的消息
    /// </summary>
    public static void RecordIncoming(ProxyMessage message)
    {
        Record("in", message.Id, message.Uuid.ToString(), message, message.Message);
    }

    /// <summary>
    /// 记一条发出的消息
    /// </summary>
    /// <param name="source">发起组件，插件 id 或 代理id/实例uuid</param>
    public static void RecordOutgoing(ProxyMessage context, BaseMessage message, string source)
    {
        var (component, instance) = SplitSource(source);

        if (string.IsNullOrEmpty(component))
        {
            component = context.Id;
        }

        if (string.IsNullOrEmpty(instance))
        {
            instance = context.Uuid.ToString();
        }

        Record("out", component, instance, context, message);
    }

    /// <summary>
    /// 把 source 拆成组件 id 和实例 uuid，插件发起的没有实例，返回空
    /// </summary>
    private static (string Component, string Instance) SplitSource(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return ("", "");
        }

        var index = source.IndexOf('/');

        return index > 0
            ? (source[..index], source[(index + 1)..])
            : (source, "");
    }

    /// <summary>
    /// 写队列
    /// </summary>
    private static void Record(string direction, string component, string sourceInstance,
        ProxyMessage message, BaseMessage content)
    {
        if (!s_enabled)
        {
            return;
        }

        try
        {
            var text = DebugSink.Describe(content);

            if (text.Length > MaxContent)
            {
                text = text[..MaxContent];
            }

            var record = new MessageRecord
            {
                Time = DateTime.Now,
                Direction = direction,
                Component = component ?? "",
                Instance = message.Uuid.ToString(),
                SourceInstance = sourceInstance ?? "",
                SenderType = message.SenderType.ToString(),
                Sender = message.Sender ?? "",
                Target = message.Target ?? "",
                ReplyId = message.ReplyId ?? "",
                Type = content.Type.ToString(),
                Content = text
            };

            Interlocked.Increment(ref s_pending);
            s_queue.Writer.TryWrite(record);
        }
        catch (Exception e)
        {
            Log.Warn(e, "消息记录失败");
        }
    }

    /// <summary>
    /// 后台写入，批量提交
    /// </summary>
    private static async Task WriteLoopAsync(Channel<MessageRecord> queue, CancellationToken token)
    {
        SqliteConnection conn;

        try
        {
            conn = Open();
        }
        catch (Exception e)
        {
            Log.Error(e, "消息库连接失败");
            s_enabled = false;

            return;
        }

        using (conn)
        {
            var reader = queue.Reader;

            while (!token.IsCancellationRequested)
            {
                MessageRecord first;

                try
                {
                    first = await reader.ReadAsync(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ChannelClosedException)
                {
                    break;
                }

                var batch = new List<MessageRecord>(200) { first };

                while (batch.Count < 200 && reader.TryRead(out var next))
                {
                    batch.Add(next);
                }

                try
                {
                    Insert(conn, batch);
                }
                catch (Exception e)
                {
                    Log.Error(e, "消息写入失败");
                }

                Interlocked.Add(ref s_pending, -batch.Count);

                CleanupIfNeeded(conn);
            }
        }
    }

    /// <summary>
    /// 一批插入，一个事务
    /// </summary>
    private static void Insert(SqliteConnection conn, List<MessageRecord> batch)
    {
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();

        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO Messages (Time, Direction, Component, Instance, SourceInstance, SenderType, Sender, Target, ReplyId, Type, Content)
            VALUES ($time, $direction, $component, $instance, $sourceInstance, $senderType, $sender, $target, $replyId, $type, $content)
            """;

        var time = cmd.Parameters.Add("$time", SqliteType.Text);
        var direction = cmd.Parameters.Add("$direction", SqliteType.Text);
        var component = cmd.Parameters.Add("$component", SqliteType.Text);
        var instance = cmd.Parameters.Add("$instance", SqliteType.Text);
        var sourceInstance = cmd.Parameters.Add("$sourceInstance", SqliteType.Text);
        var senderType = cmd.Parameters.Add("$senderType", SqliteType.Text);
        var sender = cmd.Parameters.Add("$sender", SqliteType.Text);
        var target = cmd.Parameters.Add("$target", SqliteType.Text);
        var replyId = cmd.Parameters.Add("$replyId", SqliteType.Text);
        var type = cmd.Parameters.Add("$type", SqliteType.Text);
        var content = cmd.Parameters.Add("$content", SqliteType.Text);

        foreach (var item in batch)
        {
            // 同一条消息被转发到别的代理、或者两个代理同时收到时，只记一条
            if (IsDuplicate(conn, tx, item))
            {
                continue;
            }

            time.Value = Format(item.Time);
            direction.Value = item.Direction;
            component.Value = item.Component;
            instance.Value = item.Instance;
            sourceInstance.Value = item.SourceInstance;
            senderType.Value = item.SenderType;
            sender.Value = item.Sender;
            target.Value = item.Target;
            replyId.Value = item.ReplyId;
            type.Value = item.Type;
            content.Value = item.Content;

            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    /// <summary>
    /// 判断这条记录是不是重复的：
    /// 1. 同方向、同会话、同内容、同平台消息 id，两个代理同时收到时只记一条
    /// 2. 收到的消息被原样转发到另一个代理时，不再记一条发出
    /// </summary>
    private static bool IsDuplicate(SqliteConnection conn, SqliteTransaction tx, MessageRecord item)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;

        // 有平台消息 id 的，十分钟内都算同一条；没有 id 的只合并极短时间内重复的
        var window = string.IsNullOrEmpty(item.ReplyId) ? TimeSpan.FromSeconds(3) : TimeSpan.FromMinutes(10);

        cmd.Parameters.AddWithValue("$direction", item.Direction);
        cmd.Parameters.AddWithValue("$sender", item.Sender);
        cmd.Parameters.AddWithValue("$target", item.Target);
        cmd.Parameters.AddWithValue("$replyId", item.ReplyId);
        cmd.Parameters.AddWithValue("$content", item.Content);
        cmd.Parameters.AddWithValue("$since", Format(item.Time - window));

        // 平台消息 id 是唯一的：同一个 id 再收到一次，不管内容有没有被处理过，都算同一条
        if (string.Equals(item.Direction, "in", StringComparison.Ordinal) && !string.IsNullOrEmpty(item.ReplyId))
        {
            cmd.CommandText = """
                SELECT 1 FROM Messages
                WHERE Direction = 'in'
                  AND ReplyId = $replyId
                  AND Time >= $since
                LIMIT 1
                """;

            if (cmd.ExecuteScalar() is not null)
            {
                return true;
            }
        }

        cmd.CommandText = """
            SELECT 1 FROM Messages
            WHERE Direction = $direction
              AND Sender = $sender
              AND Target = $target
              AND ReplyId = $replyId
              AND Content = $content
              AND Time >= $since
            LIMIT 1
            """;

        if (cmd.ExecuteScalar() is not null)
        {
            return true;
        }

        // 另一个代理几乎同时收到同一条消息，平台消息 id 可能对不上，按内容和会话再兜一次
        if (string.Equals(item.Direction, "in", StringComparison.Ordinal))
        {
            cmd.Parameters.AddWithValue("$component", item.Component);
            cmd.Parameters["$since"].Value = Format(item.Time - TimeSpan.FromSeconds(5));

            cmd.CommandText = """
                SELECT 1 FROM Messages
                WHERE Direction = 'in'
                  AND Component <> $component
                  AND Sender = $sender
                  AND Target = $target
                  AND Content = $content
                  AND Time >= $since
                LIMIT 1
                """;

            return cmd.ExecuteScalar() is not null;
        }

        if (!string.Equals(item.Direction, "out", StringComparison.Ordinal))
        {
            return false;
        }

        // 转发：收到的消息被原样发出去，发出这条不再单独占一行
        cmd.Parameters["$since"].Value = Format(item.Time - TimeSpan.FromSeconds(5));

        cmd.CommandText = """
            SELECT 1 FROM Messages
            WHERE Direction = 'in'
              AND Sender = $sender
              AND Target = $target
              AND ReplyId = $replyId
              AND Content = $content
              AND Time >= $since
            LIMIT 1
            """;

        return cmd.ExecuteScalar() is not null;
    }

    /// <summary>
    /// 每小时清一次过期消息
    /// </summary>
    private static void CleanupIfNeeded(SqliteConnection conn)
    {
        // 永久保留模式不做清理
        if (s_retentionDays <= 0)
        {
            return;
        }

        if ((DateTime.Now - s_lastCleanup).TotalHours < 1)
        {
            return;
        }

        s_lastCleanup = DateTime.Now;

        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM Messages WHERE Time < $limit";
            cmd.Parameters.AddWithValue("$limit", Format(DateTime.Now.AddDays(-s_retentionDays)));
            cmd.ExecuteNonQuery();

            // 清完让文件别一直虚大
            Exec(conn, "PRAGMA wal_checkpoint(TRUNCATE);");
        }
        catch (Exception e)
        {
            Log.Warn(e, "清理过期消息失败");
        }
    }

    /// <summary>
    /// 分页查询
    /// </summary>
    public static MessagePage Query(MessageQuery query)
    {
        if (!s_enabled)
        {
            return new MessagePage(0, []);
        }

        using var conn = Open();
        using var cmd = conn.CreateCommand();

        var where = new List<string>();

        if (!string.IsNullOrWhiteSpace(query.Direction))
        {
            where.Add("Direction = $direction");
            cmd.Parameters.AddWithValue("$direction", query.Direction);
        }

        if (!string.IsNullOrWhiteSpace(query.Component))
        {
            where.Add("Component = $component");
            cmd.Parameters.AddWithValue("$component", query.Component);
        }

        if (!string.IsNullOrWhiteSpace(query.Instance))
        {
            where.Add("Instance = $instance");
            cmd.Parameters.AddWithValue("$instance", query.Instance);
        }

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            where.Add("Type = $type");
            cmd.Parameters.AddWithValue("$type", query.Type);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("(Content LIKE $keyword ESCAPE '\\' OR Sender LIKE $keyword ESCAPE '\\' OR Target LIKE $keyword ESCAPE '\\')");
            cmd.Parameters.AddWithValue("$keyword", "%" + EscapeLike(query.Keyword) + "%");
        }

        if (query.From is { } from)
        {
            where.Add("Time >= $from");
            cmd.Parameters.AddWithValue("$from", Format(from));
        }

        if (query.To is { } to)
        {
            where.Add("Time <= $to");
            cmd.Parameters.AddWithValue("$to", Format(to));
        }

        var filter = where.Count == 0 ? "" : " WHERE " + string.Join(" AND ", where);

        cmd.CommandText = "SELECT COUNT(*) FROM Messages" + filter;

        var total = Convert.ToInt32(cmd.ExecuteScalar());

        cmd.CommandText = "SELECT Id, Time, Direction, Component, Instance, SourceInstance, SenderType, Sender, Target, ReplyId, Type, Content FROM Messages"
            + filter + " ORDER BY Id DESC LIMIT $limit OFFSET $offset";

        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 200);

        cmd.Parameters.AddWithValue("$limit", size);
        cmd.Parameters.AddWithValue("$offset", (page - 1) * size);

        var items = new List<MessageRecord>();

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            items.Add(new MessageRecord
            {
                Id = reader.GetInt64(0),
                Time = DateTime.ParseExact(reader.GetString(1), "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                Direction = reader.GetString(2),
                Component = reader.GetString(3),
                Instance = reader.GetString(4),
                SourceInstance = reader.GetString(5),
                SenderType = reader.GetString(6),
                Sender = reader.GetString(7),
                Target = reader.GetString(8),
                ReplyId = reader.GetString(9),
                Type = reader.GetString(10),
                Content = reader.GetString(11)
            });
        }

        return new MessagePage(total, items);
    }

    /// <summary>
    /// 停止写入，尽量把队列里的落完
    /// </summary>
    public static void Stop()
    {
        if (!s_enabled && s_writer is null)
        {
            return;
        }

        s_enabled = false;
        s_queue.Writer.TryComplete();

        try
        {
            s_writer?.Wait(TimeSpan.FromSeconds(3));
        }
        catch
        {
            // 停止时的等待失败不影响退出
        }

        s_cts?.Cancel();
        s_cts?.Dispose();
        s_cts = null;
        s_writer = null;
    }

    /// <summary>
    /// LIKE 里的通配符转义
    /// </summary>
    private static string EscapeLike(string value)
    {
        return value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
    }

    /// <summary>
    /// 建写入队列
    /// </summary>
    private static Channel<MessageRecord> CreateQueue()
    {
        return Channel.CreateBounded<MessageRecord>(new BoundedChannelOptions(QueueLimit)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
    }

    /// <summary>
    /// 打开连接
    /// </summary>
    private static SqliteConnection Open()
    {
        var conn = new SqliteConnection(s_connectionString);
        conn.Open();

        return conn;
    }

    /// <summary>
    /// 执行一段不需要参数的 sql
    /// </summary>
    private static void Exec(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 时间统一格式，字符串比较就是时间比较
    /// </summary>
    private static string Format(DateTime time)
    {
        return time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }
}
