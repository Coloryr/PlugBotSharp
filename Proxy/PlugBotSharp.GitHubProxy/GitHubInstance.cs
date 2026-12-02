using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.GitHubLib;

namespace PlugBotSharp.GitHubProxy;

/// <summary>
/// GitHub 实例：webhook 从 /api/githubproxy/{uuid} 进来，插件返回的消息默认发成 issue 评论
/// </summary>
public class GitHubInstance : IProxyInstasnce
{
    private static readonly Logger Logger = LogManager.GetLogger("GitHub");

    private readonly string _proxyId;

    private string _configFile = "";
    private InstanceDataObj _data = new();
    private Guid _uuid;

    /// <summary>
    /// 分发句柄，注册阶段拿到
    /// </summary>
    private ProxyEventHandle? _dispatch;

    /// <summary>
    /// 发送句柄，插件主动发消息走它
    /// </summary>
    private SendHandle? _send;

    private bool _enabled;

    private long _received;
    private long _sent;

    private StateValueHandle? _receiveState;
    private StateValueHandle? _sendState;

    /// <summary>
    /// 创建实例
    /// </summary>
    /// <param name="proxyId">所属代理组件 id</param>
    public GitHubInstance(string proxyId)
    {
        _proxyId = proxyId;
    }

    /// <summary>
    /// 所属代理组件 id
    /// </summary>
    internal string ProxyId => _proxyId;

    /// <summary>
    /// 实例 uuid
    /// </summary>
    internal Guid Uuid => _uuid;

    /// <inheritdoc/>
    public void Init(string path, Guid uuid)
    {
        _configFile = Path.Combine(path, "config.json");
        _uuid = uuid;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        return ReadConfig();
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadConfig();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        // 收到 webhook 后交给插件
        _dispatch = register.RegisterProxyEvent();

        // 插件主动发的消息走发送句柄
        _send = register.RegisterSend();

        // webhook 打到宿主：/api/githubproxy/{实例uuid}
        register.RegisterHttpPath(HandleWebhook);

        _receiveState = register.RegisterState("recv", "收到事件", "webhook 推过来的事件条数，重启后接着累计");
        _sendState = register.RegisterState("sent", "发出评论", "发回 GitHub 的评论条数，重启后接着累计");

        _received = ToLong(_receiveState.Get());
        _sent = ToLong(_sendState.Get());

        _receiveState.Set(_received);
        _sendState.Set(_sent);
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        _enabled = true;

        Logger.Info("GitHub webhook 已启用");

        return true;
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        _enabled = false;

        return true;
    }

    /// <inheritdoc/>
    public bool Unload()
    {
        _enabled = false;

        return true;
    }

    /// <inheritdoc/>
    public void Tick()
    {
    }

    /// <inheritdoc/>
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return new()
        {
            ["Secret"] = new ConfigStringMap
            {
                Key = "Secret",
                Secret = true,
                Value = _data.Secret,
                Description = "GitHub webhook 里填的 Secret，配了就会校验 X-Hub-Signature-256",
                Placeholder = "webhook secret"
            },
            ["Token"] = new ConfigStringMap
            {
                Key = "Token",
                Secret = true,
                Value = _data.Token,
                Description = "访问令牌，插件回评论时用；只收事件可以不填",
                Placeholder = "github token"
            },
            ["CommentOnReply"] = new ConfigBoolMap
            {
                Key = "CommentOnReply",
                Value = _data.CommentOnReply,
                Default = true,
                Description = "插件返回的消息是否自动发成 issue / pull request 评论，事件没有编号时不会发"
            }
        };
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data.TryGetValue("Secret", out var secret) && secret is ConfigStringMap secretMap)
        {
            _data.Secret = secretMap.Value ?? "";
        }

        if (data.TryGetValue("Token", out var token) && token is ConfigStringMap tokenMap)
        {
            _data.Token = tokenMap.Value ?? "";
        }

        if (data.TryGetValue("CommentOnReply", out var comment) && comment is ConfigBoolMap commentMap)
        {
            _data.CommentOnReply = commentMap.Value;
        }

        SaveConfig();
    }

    /// <summary>
    /// 发消息：默认发成对应 issue / pull request 的评论
    /// </summary>
    /// <param name="message">事件上下文，Target 是 owner/repo，ReplyId 是编号</param>
    /// <param name="reply">要发的内容</param>
    public async Task SendAsync(ProxyMessage message, BaseMessage reply)
    {
        if (!_data.CommentOnReply)
        {
            return;
        }

        if (string.IsNullOrEmpty(_data.Token))
        {
            Logger.Warn("没有配置 Token，不能发评论");

            return;
        }

        if (string.IsNullOrEmpty(message.Target) || !int.TryParse(message.ReplyId, out var number))
        {
            Logger.Debug("事件没有关联的 issue / pull request，回复不发送");

            return;
        }

        var content = GetText(reply);

        if (string.IsNullOrEmpty(content))
        {
            Logger.Debug($"GitHub 不支持的消息 {reply.Type}");

            return;
        }

        var result = await GitHubApi.CreateIssueCommentAsync(_data.Token, message.Target, number, content);

        if (result is not null)
        {
            _sent++;
            _sendState?.Set(_sent);
        }
    }

    /// <summary>
    /// 把回复摊成文本，评论只支持 markdown 文本
    /// </summary>
    private static string GetText(BaseMessage message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join("\n", list.Messages.Select(GetText).Where(x => !string.IsNullOrEmpty(x))),
            _ => ""
        };
    }

    /// <summary>
    /// 接 webhook
    /// </summary>
    private async Task HandleWebhook(HttpContext ctx)
    {
        if (!_enabled)
        {
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

            return;
        }

        using var ms = new MemoryStream();

        await ctx.Request.Body.CopyToAsync(ms, ctx.RequestAborted);

        var body = Encoding.UTF8.GetString(ms.ToArray());

        if (ProxyMain.LogEvent)
        {
            Logger.Debug(body);
        }

        // 配了 secret 就必须验签，不然谁都能伪造事件
        if (!string.IsNullOrEmpty(_data.Secret))
        {
            var signature = ctx.Request.Headers["X-Hub-Signature-256"].ToString();

            if (!GitHubSignature.Verify(_data.Secret, body, signature))
            {
                Logger.Warn("webhook 签名校验失败，事件已丢弃");

                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;

                return;
            }
        }

        var eventName = ctx.Request.Headers["X-GitHub-Event"].ToString();
        var delivery = ctx.Request.Headers["X-GitHub-Delivery"].ToString();

        // GitHub 只看状态码，先回 200，处理放到后台
        ctx.Response.StatusCode = StatusCodes.Status200OK;

        await ctx.Response.CompleteAsync();

        if (string.IsNullOrEmpty(eventName) || JsonNode.Parse(body) is not JsonObject payload)
        {
            Logger.Warn("webhook 报文无效");

            return;
        }

        var info = GitHubEvent.Parse(eventName, delivery, payload);

        var message = new ProxyMessage
        {
            Id = _proxyId,
            Uuid = _uuid,
            SenderType = MessageSenderType.Any,
            Sender = info.Sender?.Login ?? "",
            Target = info.Repository?.FullName ?? "",
            ReplyId = info.Number > 0 ? info.Number.ToString() : null,
            Message = new RawEventMessage
            {
                Name = "github." + eventName,
                Payload = payload,
                EventId = delivery
            }
        };

        _received++;
        _receiveState?.Set(_received);

        try
        {
            var replies = _dispatch?.Dispatch(message) ?? [];

            foreach (var reply in replies)
            {
                _ = Send(message, reply);
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, "处理 webhook 事件失败");
        }
    }

    /// <summary>
    /// 发一条回复：先过拦截器，再真正发出去
    /// </summary>
    private Task Send(ProxyMessage context, BaseMessage reply)
    {
        return _send is null ? SendAsync(context, reply) : _send.SendAsync(context, reply);
    }

    /// <summary>
    /// 状态值转 long
    /// </summary>
    private static long ToLong(object? value)
    {
        return value is null ? 0 : Convert.ToInt64(value);
    }

    /// <summary>
    /// 读取实例配置
    /// </summary>
    private bool ReadConfig()
    {
        try
        {
            if (File.Exists(_configFile))
            {
                var obj = JsonUtils.ToObj(File.ReadAllText(_configFile), SourceGenerationContext.Default.InstanceDataObj);

                if (obj is not null)
                {
                    _data = obj;
                    return true;
                }
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, "实例配置读取失败");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 保存实例配置
    /// </summary>
    private void SaveConfig()
    {
        if (string.IsNullOrEmpty(_configFile))
        {
            return;
        }

        try
        {
            File.WriteAllText(_configFile, JsonUtils.ToString(_data, SourceGenerationContext.Default.InstanceDataObj));
        }
        catch (Exception e)
        {
            Logger.Error(e, "实例配置保存失败");
        }
    }
}
