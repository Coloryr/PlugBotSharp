using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using Microsoft.AspNetCore.Http;
using PlugBotSharp.QQLib;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Messages;

namespace PlugBotSharp.QQProxy;

public class ProxyInstance : IProxyInstasnce, IPanelView
{
    /// <summary>
    /// 日志
    /// </summary>
    internal static Logger Logger;

    /// <summary>
    /// 配置文件
    /// </summary>
    private string _configFile;
    /// <summary>
    /// 实例配置
    /// </summary>
    private InstanceDataObj _data = new();

    /// <summary>
    /// 实例ID
    /// </summary>
    private Guid _uuid;

    /// <summary>
    /// 所属代理组件 id
    /// </summary>
    private readonly string _proxyId;

    /// <summary>
    /// 凭证
    /// </summary>
    private string? _token;
    /// <summary>
    /// 有效期
    /// </summary>
    private double _expires;
    /// <summary>
    /// 上次更新时间
    /// </summary>
    private DateTime _lastDateTime;

    private bool _update;

    /// <summary>
    /// 拿不到凭证时下次重试的时间，避免每秒刷一次日志
    /// </summary>
    private DateTime _tokenRetryAt;

    private IProxy? _proxy;

    /// <summary>
    /// 内嵌图片用的素材图缓存，落在实例目录的 media.json
    /// </summary>
    private MediaCache? _media;

    /// <summary>
    /// 素材图的外网预览地址，短时效，只放内存不写盘
    /// </summary>
    private readonly ConcurrentDictionary<string, (string Url, long At)> _previews = new();

    /// <summary>
    /// 分发句柄，注册阶段拿到
    /// </summary>
    private ProxyEventHandle? _dispatch;

    /// <summary>
    /// 发送句柄，回复走它，先过插件的拦截器再真正发出去
    /// </summary>
    private SendHandle? _send;

    /// <summary>
    /// 被动回复的序号，按消息 id 各自从 1 开始递增，平台要求同一条消息的多条回复序号递增
    /// </summary>
    private readonly ConcurrentDictionary<string, ReplySeq> _replySeqs = new();

    /// <summary>
    /// 回复序号超过这个数量就清理一次
    /// </summary>
    private const int ReplySeqLimit = 256;

    /// <summary>
    /// 回复序号保留多久（分钟），被动回复窗口是 60 分钟
    /// </summary>
    private const int ReplySeqLifetime = 60;

    /// <summary>
    /// 回复序号的记录，用来定期清理过期的被动回复窗口
    /// </summary>
    /// <param name="Seq">当前序号</param>
    /// <param name="Created">第一次回复的时间</param>
    private sealed record ReplySeq(int Seq, DateTime Created);

    /// <summary>
    /// 被动回复最多 5 条，到 5 之后不再带 msg_id
    /// </summary>
    private const int PassiveLimit = 5;

    /// <summary>
    /// 每条消息的回复状态：已经转主动 / 停止发送
    /// </summary>
    private sealed class ReplyState
    {
        public bool Active;
        public bool Blocked;
        public DateTime Last = DateTime.Now;
    }

    /// <summary>
    /// 消息 id 到回复状态的映射
    /// </summary>
    private readonly ConcurrentDictionary<string, ReplyState> _replyStates = new();

    /// <summary>
    /// 每个群每天主动消息的配额
    /// </summary>
    private ActiveQuota? _quota;

    /// <summary>
    /// 主动消息配额的状态句柄，面板上显示成 群 -> 已发条数
    /// </summary>
    private StateKvHandle? _quotaState;

    /// <summary>
    /// 创建实例
    /// </summary>
    /// <param name="proxyId">所属代理组件 id</param>
    public ProxyInstance(string proxyId)
    {
        _proxyId = proxyId;
    }

    /// <summary>
    /// 所属代理组件 id
    /// </summary>
    internal string ProxyId => _proxyId;

    /// <summary>
    /// 机器人密钥
    /// </summary>
    internal string BotSecret => _data.AppSecret ?? "";

    /// <summary>
    /// 实例 uuid
    /// </summary>
    internal Guid Uuid => _uuid;

    /// <inheritdoc/>
    public void Init(string path, Guid uuid)
    {
        _configFile = Path.Combine(path, "config.json");
        _quota = new ActiveQuota(path);
        _media = new MediaCache(path);
        _uuid = uuid;
        Logger = LogManager.GetLogger($"QQBot[{uuid.ToString()[0..8]}]");
        Logger.Info(ProxyLang.GetLang(ProxyLangKey.InstanceInit));
    }

    /// <inheritdoc/>
    public bool Load()
    {
        Logger.Info(ProxyLang.GetLang(ProxyLangKey.StartLoad));

        return ReadConfig();
    }

    /// <inheritdoc/>
    public void Reload()
    {
        Logger.Info(ProxyLang.GetLang(ProxyLangKey.Reload));

        ReadConfig();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        // 收到消息后交给插件
        _dispatch = register.RegisterProxyEvent();

        // 回复先走发送句柄，拦截器放行才真正发
        _send = register.RegisterSend();


        // WebHook 模式把回调挂到宿主上，WebHost 模式自己监听端口
        register.RegisterHttpPath(HandleCallback);

        // 每天各群已发的主动消息条数，面板上是只读键值状态
        _quotaState = register.RegisterKvState("quota", "主动配额", "今天各群已经发出去的主动消息条数，每群每天上限 1000 条");
        PublishQuota();
    }

    /// <summary>
    /// 处理平台回调，实例没启用时不响应
    /// </summary>
    private Task HandleCallback(HttpContext ctx)
    {
        if (_proxy is null)
        {
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        }

        return CallbackHandler.HandleAsync(ctx, this);
    }

    /// <summary>
    /// 把收到的消息交给插件，返回要回复的消息
    /// </summary>
    /// <param name="message">收到的消息</param>
    internal List<BaseMessage> Dispatch(ProxyMessage message)
    {
        return (_dispatch ??= new ProxyEventHandle()).Dispatch(message);
    }

    /// <summary>
    /// 发一条回复：先过拦截器，再真正发到平台
    /// </summary>
    /// <param name="context">消息上下文</param>
    /// <param name="reply">要发的消息</param>
    internal Task Send(ProxyMessage context, BaseMessage reply)
    {
        return _send is null ? SendAsync(context, reply) : _send.SendAsync(context, reply);
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        Logger.Info(ProxyLang.GetLang(ProxyLangKey.Enable));

        if (string.IsNullOrWhiteSpace(_data.AppId)
            || string.IsNullOrWhiteSpace(_data.AppSecret))
        {
            Logger.Warn(ProxyLang.GetLang(ProxyLangKey.BotInfoEmpty));

            return false;
        }

        GetToken().GetAwaiter().GetResult();

        // 没拿到凭证也先把回调服务器起来：平台至少能完成回调地址校验，凭证补上后重启实例就能发消息
        if (_token == null)
        {
            Logger.Error(ProxyLang.GetLang(ProxyLangKey.TokenFail, _data.AppId, "unavailable"));

            if (_data.Type == HookType.WebSocket)
            {
                return false;
            }
        }

        switch (_data.Type)
        {
            case HookType.WebHook:
                _proxy = new HttpHookProxy(this);
                break;
            case HookType.WebHost:
                if (_data.Port == 0)
                {
                    Logger.Warn(ProxyLang.GetLang(ProxyLangKey.HttpStartError));
                    return false;
                }

                var host = new HttpHostProxy(this);

                if (!host.Start(_data.Port, _data.Certificate, _data.CertificatePassword))
                {
                    return false;
                }

                _proxy = host;
                break;
            case HookType.WebSocket:
                var socket = new WebSocketProxy(this);

                socket.Start(_token ?? "", _data.Intents);
                _proxy = socket;
                break;
        }

        _proxy?.SetToken(_token);

        return true;
    }

    /// <summary>
    /// 回复一条消息
    /// </summary>
    /// <param name="message">收到的消息，用来取回复目标和被动回复 id</param>
    /// <param name="reply">要回复的消息</param>
    public async Task SendAsync(ProxyMessage message, BaseMessage reply)
    {
        if (_proxy is null || string.IsNullOrEmpty(_token))
        {
            Logger.Warn(ProxyLang.GetLang(ProxyLangKey.NotReady));

            return;
        }

        // 频道消息走子频道接口，群 / 单聊走 v2 接口
        if (message.SenderType is MessageSenderType.Guild or MessageSenderType.GuildUser)
        {
            await SendGuildAsync(message, reply);

            return;
        }

        // 图片和按钮能并成一条 markdown：图片走素材库内嵌，按钮挂同一条消息
        if (reply is ListMessage list)
        {
            if (QQMessage.CanInlineImage(list) && await TrySendInlineAsync(message, list))
            {
                return;
            }

            // 并成一条失败，或者本来就不能并：一条 QQ 消息只能有一个 msg_type，逐条发，每条都要有自己的 msg_seq
            foreach (var item in list.Messages)
            {
                if (item is ReplyMessage)
                {
                    continue;
                }

                await SendAsync(message, item);
            }

            return;
        }

        await SendOneAsync(message, reply);
    }

    /// <summary>
    /// 把图片内嵌进 markdown，和键盘合成一条发；失败返回 false，调用方再拆成两条
    /// </summary>
    private async Task<bool> TrySendInlineAsync(ProxyMessage message, ListMessage reply)
    {
        try
        {
            var image = QQMessage.FindImage(reply);

            if (image is null)
            {
                return false;
            }

            var media = await MediaUrlAsync(image);

            if (media is null)
            {
                return false;
            }

            var (url, width, height) = media.Value;
            var obj = QQMessage.WithInlineImage(reply, url, width, height);

            if (obj is null)
            {
                return false;
            }

            var payload = JsonSerializer.SerializeToNode(obj, QQJsonContext.Default.SendGroupMessageObj)!;

            Logger?.Debug($"内嵌图片：{url} {width}x{height}");

            var sent = await SendOneAsync(message, new RawMessage(QQMessage.SendName, payload));

            Logger?.Debug($"内嵌图片发送{(sent ? "成功" : "失败，退回两条消息")}：{url}");

            return sent;
        }
        catch (Exception e)
        {
            Logger.Warn(e, ProxyLang.GetLang(ProxyLangKey.SendError, message.Target ?? message.Sender));

            return false;
        }
    }

    /// <summary>
    /// 拿图片的 Markdown 地址和尺寸：本地图先传素材库，优先用外网预览地址，客户端更认
    /// </summary>
    private async Task<(string Url, int Width, int Height)?> MediaUrlAsync(BaseMessage image)
    {
        switch (image)
        {
            case ImageUrlMessage link:
                return (link.Url, 0, 0);
            case ImageFileMessage file when file.File.StartsWith("http", StringComparison.OrdinalIgnoreCase):
                return (file.File, 0, 0);
        }

        var bytes = await ReadImageAsync(image);

        if (bytes is null)
        {
            return null;
        }

        var (data, name) = bytes.Value;
        var (width, height) = ImageSize(data) ?? (0, 0);
        var md5 = Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // 预览地址短时效，只在内存里留 10 分钟，不写盘
        if (_previews.TryGetValue(md5, out var preview) && now - preview.At < 600)
        {
            return (preview.Url, width, height);
        }

        var token = _token;

        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var uploaded = await QQApi.UploadMarkdownImageAsync(token, data, name);

        // 素材库满了：按平台列表删掉最旧的，再传一次
        if (uploaded is null && _media is not null && await _media.PruneRemoteAsync(token))
        {
            uploaded = await QQApi.UploadMarkdownImageAsync(token, data, name);
        }

        if (uploaded is null)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(uploaded.Value.PreviewUrl))
        {
            _previews[md5] = (uploaded.Value.PreviewUrl, now);
        }

        if (_media is not null)
        {
            _media.Set(new MediaItemObj
            {
                Md5 = md5,
                Url = uploaded.Value.Url,
                ImageId = uploaded.Value.ImageId,
                At = now
            });

            await _media.PruneAsync(token);
        }

        var markdown = string.IsNullOrEmpty(uploaded.Value.PreviewUrl)
            ? uploaded.Value.Url
            : uploaded.Value.PreviewUrl;

        return (markdown, width, height);
    }

    /// <summary>
    /// 从 PNG 头里取宽高，QQ 的 markdown 图片要带尺寸才认
    /// </summary>
    private static (int Width, int Height)? ImageSize(byte[] data)
    {
        if (data.Length < 24
            || data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47)
        {
            return null;
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16));
        var height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20));

        return width > 0 && height > 0 ? (width, height) : null;
    }

    /// <summary>
    /// 取图片二进制和文件名
    /// </summary>
    private static async Task<(byte[] Data, string Name)?> ReadImageAsync(BaseMessage image)
    {
        switch (image)
        {
            case ImageMessage data:
                return (data.Image.ToArray(), "image.png");
            case ImageFileMessage file when File.Exists(file.File):
                return (await File.ReadAllBytesAsync(file.File), Path.GetFileName(file.File));
            default:
                return null;
        }
    }

    /// <summary>
    /// 发一条消息，返回有没有发出去
    /// </summary>
    /// <param name="message">收到的消息，用来取回复目标和被动回复 id</param>
    /// <param name="reply">要回复的消息</param>
    private async Task<bool> SendOneAsync(ProxyMessage message, BaseMessage reply)
    {
        var proxy = _proxy;

        if (proxy is null)
        {
            return false;
        }

        var scene = message.SenderType == MessageSenderType.User ? MessageScene.User : MessageScene.Group;
        var target = string.IsNullOrEmpty(message.Target) ? message.Sender : message.Target;

        // 被动回复的凭据：普通消息是 msg_id，进群 / 退群这类事件是 event_id
        var (replyId, fromEvent) = PassiveTarget(message);
        var state = replyId is null ? null : _replyStates.GetOrAdd(replyId, _ => new ReplyState());

        if (state is { Blocked: true })
        {
            Logger.Debug(ProxyLang.GetLang(ProxyLangKey.SendBlocked, target));

            return false;
        }

        if (state is not null)
        {
            state.Last = DateTime.Now;
            PruneReplyState();
        }

        var sequence = NextSeq(replyId);

        // 被动回复有条数上限，平台是 5 条，配置里可以调小；没有 msg_id / event_id 就只能主动发
        var passive = replyId is not null && state is not { Active: true }
            && sequence <= Math.Clamp(_data.PassiveLimit, 1, 50);

        // 主动消息每个群每天有 1000 条上限，超了就别再打接口了
        if (!passive && !CanSendActive(target))
        {
            if (state is not null)
            {
                state.Blocked = true;
            }

            Logger.Warn(ProxyLang.GetLang(ProxyLangKey.ActiveQuota, target, ActiveQuota.Limit));

            return false;
        }

        Logger.Debug($"发送 {target} seq={sequence} {(passive ? (fromEvent ? "被动事件" : "被动") : "主动")} {reply.Type}");

        try
        {
            var result = await proxy.Send(target, scene, reply,
                passive && !fromEvent ? replyId : null, sequence, passive && fromEvent ? replyId : null);

            if (result.Ok)
            {
                if (!passive)
                {
                    if (state is not null)
                    {
                        state.Active = true;
                    }

                    _quota?.Add(target);
                    PublishQuota();
                }

                return true;
            }

            // 被动回复失败，且是次数 / 时间用完
            if (passive && result.Code == QQApi.PassiveLimitCode)
            {
                Logger.Warn(ProxyLang.GetLang(ProxyLangKey.PassiveLimit, target));

                if (!_data.ActiveFallback)
                {
                    if (state is not null)
                    {
                        state.Blocked = true;
                    }

                    return false;
                }

                if (state is not null)
                {
                    state.Active = true;
                }

                // 这一条改主动重发一次，同样受每日配额限制
                if (!CanSendActive(target))
                {
                    if (state is not null)
                    {
                        state.Blocked = true;
                    }

                    Logger.Warn(ProxyLang.GetLang(ProxyLangKey.ActiveQuota, target, ActiveQuota.Limit));

                    return false;
                }

                var retry = await proxy.Send(target, scene, reply, null, sequence, null);

                if (retry.Ok)
                {
                    _quota?.Add(target);
                    PublishQuota();

                    return true;
                }

                if (state is not null)
                {
                    state.Blocked = true;
                }

                Logger.Warn(ProxyLang.GetLang(ProxyLangKey.ActiveFail, target, retry.Code));

                return false;
            }

            // 主动发送也失败：没权限 / 没配额，后续不再发
            if (!passive)
            {
                if (state is not null)
                {
                    state.Blocked = true;
                }

                Logger.Warn(ProxyLang.GetLang(ProxyLangKey.ActiveFail, target, result.Code));

                return false;
            }

            // 被动回复失败但不是超限，多半是消息 / 事件过期，带上错误码方便排查
            Logger.Warn($"{ProxyLang.GetLang(ProxyLangKey.SendFail, target)} code={result.Code}");
        }
        catch (NotSupportedException)
        {
            Logger.Debug(ProxyLang.GetLang(ProxyLangKey.SendFail, target));
        }
        catch (Exception e)
        {
            Logger.Error(e, ProxyLang.GetLang(ProxyLangKey.SendError, target));
        }

        return false;
    }

    /// <summary>
    /// 发一条子频道消息，引用和被动回复都按频道接口的字段填
    /// </summary>
    /// <param name="message">收到的消息，Target 是子频道 id</param>
    /// <param name="reply">要回复的消息</param>
    private async Task SendGuildAsync(ProxyMessage message, BaseMessage reply)
    {
        if (string.IsNullOrEmpty(message.Target))
        {
            Logger.Warn(ProxyLang.GetLang(ProxyLangKey.TargetEmpty));

            return;
        }

        var obj = QQMessage.ToGuild(reply);

        if (obj is null)
        {
            Logger.Debug($"频道不支持的消息 {reply.Type}");

            return;
        }

        obj.MsgId = message.ReplyId;
        obj.EventId = message.ReplyEventId;

        try
        {
            var res = await QQApi.SendGuildMessageAsync(_token ?? "", message.Target, obj);

            if (res is null)
            {
                Logger.Warn(ProxyLang.GetLang(ProxyLangKey.SendFail, message.Target));
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, ProxyLang.GetLang(ProxyLangKey.SendError, message.Target));
        }
    }

    /// <summary>
    /// 把各群今天已发的主动消息条数同步到状态，面板上直接看
    /// </summary>
    private void PublishQuota()
    {
        if (_quotaState is null || _quota is null)
        {
            return;
        }

        _quotaState.Clear();

        foreach (var (group, count) in _quota.Snapshot())
        {
            _quotaState.Set(group, count);
        }
    }

    /// <summary>
    /// 今天这个群还能不能发主动消息
    /// </summary>
    /// <param name="group">群 openid</param>
    private bool CanSendActive(string group)
    {
        return string.IsNullOrEmpty(group) || _quota?.CanSend(group) != false;
    }

    /// <summary>
    /// 回复状态表太大时清掉过期的
    /// </summary>
    private void PruneReplyState()
    {
        if (_replyStates.Count < ReplySeqLimit)
        {
            return;
        }

        var limit = DateTime.Now.AddMinutes(-ReplySeqLifetime);

        foreach (var item in _replyStates)
        {
            if (item.Value.Last < limit)
            {
                _replyStates.TryRemove(item.Key, out _);
            }
        }
    }

    /// <summary>
    /// 证书下拉的选项：空 + Certs 目录里的证书，当前值不在里面时补上
    /// </summary>
    private static List<string> CertOptions(string current)
    {
        var options = new List<string> { "" };
        options.AddRange(CertStore.Names());

        if (!string.IsNullOrEmpty(current) && !options.Contains(current, StringComparer.OrdinalIgnoreCase))
        {
            options.Add(current);
        }

        return options;
    }

    /// <summary>
    /// 这条回复能被动回到哪个 id 上：消息用 msg id，事件用 event id
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>被动回复的 id，以及这个 id 是不是事件 id</returns>
    internal static (string? Id, bool FromEvent) PassiveTarget(ProxyMessage message)
    {
        if (!string.IsNullOrEmpty(message.ReplyId))
        {
            return (message.ReplyId, false);
        }

        return string.IsNullOrEmpty(message.ReplyEventId) ? (null, false) : (message.ReplyEventId, true);
    }

    /// <summary>
    /// 取下一条回复序号，同一条消息的多次回复从 1 开始递增
    /// </summary>
    /// <param name="messageId">被动回复的消息 id</param>
    internal int NextSeq(string? messageId)
    {
        if (string.IsNullOrEmpty(messageId))
        {
            return 0;
        }

        PruneReplySeq();

        var item = _replySeqs.AddOrUpdate(messageId,
            _ => new ReplySeq(1, DateTime.Now),
            (_, old) => old with { Seq = old.Seq + 1 });

        return item.Seq;
    }

    /// <summary>
    /// 被动回复窗口只有几分钟，数量多的时候清一批过期的
    /// </summary>
    private void PruneReplySeq()
    {
        if (_replySeqs.Count < ReplySeqLimit)
        {
            return;
        }

        var limit = DateTime.Now.AddMinutes(-ReplySeqLifetime);

        foreach (var pair in _replySeqs)
        {
            if (pair.Value.Created < limit)
            {
                _replySeqs.TryRemove(pair.Key, out _);
            }
        }
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        Logger.Info(ProxyLang.GetLang(ProxyLangKey.Disable));

        _proxy?.SetToken(null);
        _proxy?.Stop();
        (_proxy as IDisposable)?.Dispose();
        _proxy = null;
        _replySeqs.Clear();

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _proxy?.SetToken(null);
        _proxy?.Stop();
        (_proxy as IDisposable)?.Dispose();
        _proxy = null;
        ComponentApi.UnregisterHttpPath(this);
        _replySeqs.Clear();

        return true;
    }

    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return
        [
            new PanelView
            {
                Kind = "qq.bot",
                Title = "机器人信息",
                Description = "查看机器人头像、ID 和 union_openid"
            },
            ScopePanel("单聊面板", "c2c", "管理单聊下的指令面板"),
            ScopePanel("群聊面板", "group", "管理群聊下的指令面板"),
            ScopePanel("频道面板", "channel", "管理频道下的指令面板"),
            ScopePanel("群私信面板", "dm", "管理群私信下的指令面板"),
            new PanelView
            {
                Kind = "generic",
                Title = "连接",
                Description = "查看实例状态、刷新凭证或者重新连接",
                Buttons = Buttons()
            }
        ];
    }

    /// <summary>
    /// 一个范围对应的面板视图
    /// </summary>
    private static PanelView ScopePanel(string title, string scope, string description)
    {
        return new PanelView
        {
            Kind = "qq.panels",
            Title = title,
            Description = description,
            Data = new JsonObject { ["scope"] = scope }
        };
    }

    /// <summary>
    /// 实例的通用操作按钮
    /// </summary>
    private List<PanelButton> Buttons()
    {
        var buttons = new List<PanelButton>
        {
            new PanelButton
            {
                Key = "status",
                Name = "连接状态",
                Description = "显示实例的 AppId、收消息方式和凭证状态"
            },
            new PanelButton
            {
                Key = "refresh-token",
                Name = "刷新凭证",
                Description = "立即重新获取 access_token"
            }
        };

        // 没启用时没有连接可重连
        if (_proxy is not null)
        {
            buttons.Add(new PanelButton
            {
                Key = "reconnect",
                Name = "重新连接",
                Description = "停掉当前的 http / websocket 连接再重新启用",
                Style = "danger",
                Confirm = true
            });
        }

        return buttons;
    }

    /// <inheritdoc/>
    public async Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        switch (key)
        {
            case "status":
                return Status();
            case "refresh-token":
                await GetToken();

                return _token is null
                    ? PanelResult.Fail("刷新凭证失败，看日志")
                    : PanelResult.Success("凭证已刷新");
            case "reconnect":
                if (_proxy is null)
                {
                    return PanelResult.Fail("实例没有在运行，先启用");
                }

                Disable();

                return Enable()
                    ? PanelResult.Success("已重新连接")
                    : PanelResult.Fail("重新连接失败，看日志");
            case "panels.list":
                return await ListPanelsAsync(argument);
            case "panels.create":
                return await CreatePanelAsync(argument);
            case "panels.update":
                return await UpdatePanelAsync(argument);
            case "panels.delete":
                return await DeletePanelAsync(argument);
            case "bot.info":
                return await BotInfoAsync();
            default:
                return PanelResult.Fail("未知操作：" + key);
        }
    }

    /// <summary>
    /// 查询某个范围下的面板列表
    /// </summary>
    private async Task<PanelResult> ListPanelsAsync(JsonNode? argument)
    {
        var scope = argument?["scope"]?.GetValue<string>() ?? "group";
        var cursor = argument?["cursor"]?.GetValue<string>();

        if (!await EnsureTokenAsync())
        {
            return PanelResult.Fail("拿不到 access_token，检查 AppId 和 AppSecret");
        }

        var list = await QQApi.GetPanelsAsync(_token!, scope, cursor);

        if (list is null)
        {
            return PanelResult.Fail("获取面板列表失败，看日志");
        }

        return PanelResult.Success("", JsonSerializer.SerializeToNode(list, QQJsonContext.Default.PanelListObj));
    }

    /// <summary>
    /// 创建面板
    /// </summary>
    private async Task<PanelResult> CreatePanelAsync(JsonNode? argument)
    {
        var obj = argument?.Deserialize(QQJsonContext.Default.CreatePanelObj);

        if (obj is null || string.IsNullOrWhiteSpace(obj.Scope) || obj.Panel.Items.Count == 0)
        {
            return PanelResult.Fail("参数不完整");
        }

        if (!await EnsureTokenAsync())
        {
            return PanelResult.Fail("拿不到 access_token，检查 AppId 和 AppSecret");
        }

        var (data, code) = await QQApi.CreatePanelAsync(_token!, obj);

        if (data is null || code != 0)
        {
            return PanelResult.Fail($"创建失败，错误码 {code}");
        }

        return PanelResult.Success("面板已创建",
            JsonSerializer.SerializeToNode(data, QQJsonContext.Default.CreatePanelResObj));
    }

    /// <summary>
    /// 保存面板
    /// </summary>
    private async Task<PanelResult> UpdatePanelAsync(JsonNode? argument)
    {
        var panelId = argument?["panel_id"]?.GetValue<string>();
        var obj = argument?.Deserialize(QQJsonContext.Default.UpdatePanelObj);

        if (string.IsNullOrWhiteSpace(panelId) || obj is null || obj.Panel.Items.Count == 0)
        {
            return PanelResult.Fail("参数不完整");
        }

        if (!await EnsureTokenAsync())
        {
            return PanelResult.Fail("拿不到 access_token，检查 AppId 和 AppSecret");
        }

        return await QQApi.UpdatePanelAsync(_token!, panelId, obj.Panel)
            ? PanelResult.Success("面板已保存")
            : PanelResult.Fail("保存失败，看日志");
    }

    /// <summary>
    /// 删除面板
    /// </summary>
    private async Task<PanelResult> DeletePanelAsync(JsonNode? argument)
    {
        var panelId = argument?["panel_id"]?.GetValue<string>();

        if (string.IsNullOrWhiteSpace(panelId))
        {
            return PanelResult.Fail("缺少 panel_id");
        }

        if (!await EnsureTokenAsync())
        {
            return PanelResult.Fail("拿不到 access_token，检查 AppId 和 AppSecret");
        }

        return await QQApi.DeletePanelAsync(_token!, panelId)
            ? PanelResult.Success("面板已删除")
            : PanelResult.Fail("删除失败，看日志");
    }

    /// <summary>
    /// 机器人信息
    /// </summary>
    private async Task<PanelResult> BotInfoAsync()
    {
        if (!await EnsureTokenAsync())
        {
            return PanelResult.Fail("拿不到 access_token，检查 AppId 和 AppSecret");
        }

        var info = await QQApi.GetBotInfoAsync(_token!);

        return info is null
            ? PanelResult.Fail("获取机器人信息失败，看日志")
            : PanelResult.Success("", JsonSerializer.SerializeToNode(info, QQJsonContext.Default.BotInfoObj));
    }

    /// <summary>
    /// 没有凭证时先取一次
    /// </summary>
    private async Task<bool> EnsureTokenAsync()
    {
        if (string.IsNullOrEmpty(_token))
        {
            await GetToken();
        }

        return !string.IsNullOrEmpty(_token);
    }

    /// <summary>
    /// 实例连接状态，不返回密钥和 token
    /// </summary>
    private PanelResult Status()
    {
        var mode = _data.Type switch
        {
            HookType.WebHook => "WebHook",
            HookType.WebHost => "WebHost :" + _data.Port,
            HookType.WebSocket => "WebSocket",
            _ => _data.Type.ToString()
        };

        var token = _token is null
            ? "未获取"
            : $"有效，约剩 {Math.Max(0, (int)_expires)} 秒";

        return PanelResult.Success($"AppId {_data.AppId}，{mode}，凭证{token}");
    }

    /// <inheritdoc/>
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return new()
        {
            ["AppId"] = new ConfigStringMap
            {
                Key = "AppId",
                Value = _data.AppId ?? "",
                Description = "QQ 机器人开放平台的应用 ID，在机器人资料页可以查到",
                Placeholder = "102000001"
            },
            ["AppSecret"] = new ConfigStringMap
            {
                Key = "AppSecret",
                Value = _data.AppSecret ?? "",
                Secret = true,
                Description = "应用密钥，回调地址验签和获取 access_token 都用它",
                Placeholder = "应用密钥"
            },
            ["Port"] = new ConfigIntMap
            {
                Key = "Port",
                Value = _data.Port == 0 ? 10000 : _data.Port,
                Min = 1,
                Max = 65535,
                Default = 10000,
                Description = "WebHost 模式自己起 http 服务器时监听的端口，WebHook 模式用不到",
                Placeholder = "10000"
            },
            ["Type"] = new ConfigEnumMap
            {
                Key = "Type",
                Value = _data.Type.ToString(),
                Default = nameof(HookType.WebHook),
                Options = [.. Enum.GetNames<HookType>()],
                Description = "WebHook 注册到宿主的 /api/qq/{实例uuid}；WebHost 自己监听 Port；WebSocket 连官方网关收事件，发消息仍走 http"
            },
            ["Certificate"] = new ConfigEnumMap
            {
                Key = "Certificate",
                Value = _data.Certificate,
                Default = "",
                Options = CertOptions(_data.Certificate),
                Description = "从 Certs 目录里选证书，填了 WebHost 模式就走 https；空表示不用"
            },
            ["CertificatePassword"] = new ConfigStringMap
            {
                Key = "CertificatePassword",
                Value = _data.CertificatePassword,
                Secret = true,
                Description = "pfx 的密码，导出证书时设置的",
                Placeholder = "证书密码"
            },
            ["ActiveFallback"] = new ConfigBoolMap
            {
                Key = "ActiveFallback",
                Value = _data.ActiveFallback,
                Default = false,
                Description = "被动回复超限时改成主动发送；官方 2025-04-21 已下线主动推送，开了也只会在失败后停止发送"
            },
            ["PassiveLimit"] = new ConfigIntMap
            {
                Key = "PassiveLimit",
                Value = _data.PassiveLimit <= 0 ? 5 : _data.PassiveLimit,
                Min = 1,
                Max = 50,
                Default = 5,
                Description = "同一条消息最多被动回复几次，官方限制是 5 次（群聊 5 分钟、单聊 60 分钟内有效）",
                Placeholder = "5"
            },
            ["Intents"] = new ConfigIntMap
            {
                Key = "Intents",
                Value = _data.Intents,
                Min = 0,
                Max = 2147483647,
                Default = 33554433,
                Description = "WebSocket 模式订阅的事件位：1 GUILDS、2 GUILD_MEMBERS、1<<25 群和单聊事件、1<<30 频道消息，默认 33554433"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("AppId", out var appId) && appId is ConfigStringMap appIdMap)
        {
            _data.AppId = appIdMap.Value ?? "";
        }

        if (data.TryGetValue("AppSecret", out var secret) && secret is ConfigStringMap secretMap)
        {
            _data.AppSecret = secretMap.Value ?? "";
        }

        if (data.TryGetValue("Port", out var port) && port is ConfigIntMap portMap)
        {
            _data.Port = (ushort)Math.Clamp(portMap.Value, 1, 65535);
        }

        if (data.TryGetValue("Type", out var type) && type is ConfigEnumMap typeMap
            && Enum.TryParse(typeMap.Value, true, out HookType hook))
        {
            _data.Type = hook;
        }

        if (data.TryGetValue("Certificate", out var certificate) && certificate is ConfigEnumMap certificateMap)
        {
            _data.Certificate = certificateMap.Value ?? "";
        }

        if (data.TryGetValue("CertificatePassword", out var certificatePassword) && certificatePassword is ConfigStringMap certificatePasswordMap)
        {
            _data.CertificatePassword = certificatePasswordMap.Value ?? "";
        }

        if (data.TryGetValue("ActiveFallback", out var activeFallback) && activeFallback is ConfigBoolMap activeFallbackMap)
        {
            _data.ActiveFallback = activeFallbackMap.Value;
        }

        if (data.TryGetValue("PassiveLimit", out var passiveLimit) && passiveLimit is ConfigIntMap passiveLimitMap)
        {
            _data.PassiveLimit = Math.Clamp(passiveLimitMap.Value, 1, 50);
        }

        if (data.TryGetValue("Intents", out var intents) && intents is ConfigIntMap intentsMap)
        {
            _data.Intents = Math.Max(0, intentsMap.Value);
        }

        SaveConfig();
    }

    /// <inheritdoc/>
    public void Tick()
    {
        // 每天第一秒把主动配额清零，别等有人发消息才发现跨天了
        if (_quota?.RolloverIfNeeded() == true)
        {
            Logger.Info("主动消息配额已跨天清零");

            PublishQuota();
        }

        if (_update)
        {
            return;
        }

        // 凭证还没拿到时按退避时间重试，别每秒都打一次平台
        if (_token == null && DateTime.Now < _tokenRetryAt)
        {
            return;
        }

        var time = DateTime.Now;

        var pass = time - _lastDateTime;
        _expires -= pass.TotalSeconds;
        if (_expires <= ProxyMain.TokenRefreshAhead)
        {
            _update = true;
            Task.Run(GetToken);
        }
    }

    /// <summary>
    /// 读取实例配置，失败时用空配置
    /// </summary>
    /// <returns>是否读取成功</returns>
    private bool ReadConfig()
    {
        try
        {
            if (File.Exists(_configFile))
            {
                var obj = JsonUtils.ToObj(File.ReadAllText(_configFile), JsonContext.Default.InstanceDataObj);
                if (obj != null)
                {
                    Logger.Info(ProxyLang.GetLang(ProxyLangKey.ConfigRead));
                    _data = obj;
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, ProxyLang.GetLang(ProxyLangKey.ConfigReadError));
        }

        _data = new InstanceDataObj();

        return false;
    }

    /// <summary>
    /// 保存实例配置到 Instances/{uuid}/config.json
    /// </summary>
    private void SaveConfig()
    {
        if (string.IsNullOrEmpty(_configFile))
        {
            return;
        }

        try
        {
            File.WriteAllText(_configFile, JsonUtils.ToString(_data, JsonContext.Default.InstanceDataObj));
            Logger.Info(ProxyLang.GetLang(ProxyLangKey.ConfigSave));
        }
        catch (Exception e)
        {
            Logger.Error(e, ProxyLang.GetLang(ProxyLangKey.ConfigSaveError));
        }
    }

    /// <summary>
    /// 获取凭证
    /// </summary>
    /// <returns>是否成功获取</returns>
    private async Task GetToken()
    {
        _token = null;

        var obj = new AppAccessTokenObj()
        {
            AppId = _data.AppId,
            Clientecret = _data.AppSecret
        };

        try
        {
            var data = await QQApi.GetToken(obj);
            // code 缺省 / 0 都算成功，只有带了错误码才算失败
            if (data == null || string.IsNullOrWhiteSpace(data.AccessToken) || (data.Code ?? 0) != 0)
            {
                Logger.Error(ProxyLang.GetLang(ProxyLangKey.TokenFail, data?.Code, data?.Message));

                _tokenRetryAt = DateTime.Now.AddSeconds(30);
            }
            else
            {
                _token = data.AccessToken;
                _expires = long.Parse(data.ExpiresIn ?? "0");
                _lastDateTime = DateTime.Now;
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, ProxyLang.GetLang(ProxyLangKey.TokenError));
        }

        _proxy?.SetToken(_token);
        _update = false;
    }
}
