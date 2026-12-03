using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;

namespace GroupNotifyPlugin;

/// <summary>
/// 机器人进群 / 退群时的反应：进群发欢迎语，退群更新群列表并按配置发通知
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
{
    private static readonly Logger Log = LogManager.GetLogger("GroupNotify");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, string> _groups = new(StringComparer.Ordinal);
    private readonly object _lock = new();

    private string _path = "";
    private NotifyConfig _config = new();
    private volatile bool _enabled;

    private int _joined;
    private int _left;

    private SendHandle? _send;
    private StateKvHandle? _groupsState;
    private StateValueHandle? _joinedState;
    private StateValueHandle? _leftState;

    /// <summary>
    /// 测试里替换发送实现，生产走 SendHandle
    /// </summary>
    internal Func<ProxyMessage, BaseMessage, Task>? SendOverride { get; set; }

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 进群欢迎语
    /// </summary>
    public string Welcome => _config.Welcome;

    /// <summary>
    /// 进群通知内容
    /// </summary>
    public string JoinText => _config.JoinText;

    /// <summary>
    /// 退群通知内容
    /// </summary>
    public string LeaveText => _config.LeaveText;

    /// <summary>
    /// 绑定命令
    /// </summary>
    public string BindCommand => _config.BindCommand;

    /// <summary>
    /// 解绑命令
    /// </summary>
    public string UnbindCommand => _config.UnbindCommand;

    /// <summary>
    /// 退群通知的目标 openid
    /// </summary>
    public string NotifyTarget => _config.LeaveNotify;

    /// <summary>
    /// 绑定命令是否还在生效
    /// </summary>
    public bool AllowBind => _config.AllowBind;

    /// <summary>
    /// 目标类型：none / group / user
    /// </summary>
    public string NotifyKind => string.IsNullOrEmpty(_config.LeaveNotify)
        ? "none"
        : (_config.LeaveNotifyGroup ? "group" : "user");

    /// <summary>
    /// 当前配置，面板用
    /// </summary>
    internal NotifyConfig Config => _config;

    /// <summary>
    /// 当前记录的群：群 openid -&gt; 加入时间
    /// </summary>
    public IReadOnlyDictionary<string, string> Groups
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<string, string>(_groups);
            }
        }
    }

    /// <inheritdoc/>
    public bool Init(string path)
    {
        _path = path;

        try
        {
            if (!string.IsNullOrEmpty(path))
            {
                Directory.CreateDirectory(path);
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "创建插件配置目录失败");

            return false;
        }

        ReadConfig();

        return true;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        ReadConfig();

        return true;
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadConfig();
    }

    /// <inheritdoc/>
    public bool Enable()
    {
        _enabled = true;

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
    public Dictionary<string, ConfigMap> ConfigMap()
    {
        return _config.ToConfigMap();
    }

    /// <inheritdoc/>
    public void UpdateMap(Dictionary<string, ConfigMap> data)
    {
        if (data is null)
        {
            return;
        }

        var config = _config;

        if (data.TryGetValue("LeaveNotify", out var notify) && notify is ConfigStringMap notifyMap)
        {
            config.LeaveNotify = notifyMap.Value;
        }

        if (data.TryGetValue("LeaveNotifyGroup", out var notifyGroup) && notifyGroup is ConfigBoolMap groupMap)
        {
            config.LeaveNotifyGroup = groupMap.Value;
        }

        if (data.TryGetValue("AllowBind", out var allowBind) && allowBind is ConfigBoolMap allowMap)
        {
            config.AllowBind = allowMap.Value;
        }

        if (data.TryGetValue("BindCommand", out var bindCommand) && bindCommand is ConfigStringMap bindMap)
        {
            config.BindCommand = bindMap.Value;
        }

        if (data.TryGetValue("UnbindCommand", out var unbindCommand) && unbindCommand is ConfigStringMap unbindMap)
        {
            config.UnbindCommand = unbindMap.Value;
        }

        config.Normalize();

        SaveConfig();
    }

    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return [GroupNotifyPanel.BuildView()];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        return GroupNotifyPanel.Invoke(this, key, argument);
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(eventArgs => HandleAsync(eventArgs.Message, eventArgs.Reply));

        _send = register.RegisterSend();
        _groupsState = register.RegisterKvState("groups", "已加入的群", "机器人当前在的群，值是加入时间");
        _joinedState = register.RegisterState("joined", "进群次数", "累计被拉进群的次数");
        _leftState = register.RegisterState("left", "退群次数", "累计被移出群的次数");

        // 重启后把上次记的群和计数读回来
        try
        {
            foreach (var (group, time) in _groupsState.Get())
            {
                if (!string.IsNullOrEmpty(group))
                {
                    _groups[group] = time?.ToString() ?? "";
                }
            }
        }
        catch
        {
            // 宿主没起来或者还没落盘过，当空的
        }

        _joined = ReadCount(_joinedState);
        _left = ReadCount(_leftState);

        _joinedState.Set(_joined);
        _leftState.Set(_left);
    }

    /// <summary>
    /// 处理一条消息，进群 / 退群事件在这里分支；测试里直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <param name="reply">回复的方法，进群欢迎语走它</param>
    /// <param name="token">取消令牌</param>
    public async Task HandleAsync(ProxyMessage message, Func<BaseMessage, Task> reply,
        CancellationToken token = default)
    {
        if (!_enabled || message is null)
        {
            return;
        }

        var text = ExtractText(message.Message).Trim();

        // 绑定开关关掉后，绑定 / 解绑命令当没看见
        if (text.Length > 0 && _config.AllowBind)
        {
            if (text.Equals(_config.BindCommand, StringComparison.OrdinalIgnoreCase))
            {
                await HandleBindAsync(message, reply).ConfigureAwait(false);

                return;
            }

            if (text.Equals(_config.UnbindCommand, StringComparison.OrdinalIgnoreCase))
            {
                await HandleUnbindAsync(reply).ConfigureAwait(false);

                return;
            }
        }

        switch (message.Message)
        {
            case GroupAddRobotMessage add:
                Remember(add.GroupOpenId);
                _joined++;
                _joinedState?.Set(_joined);

                Log.Info($"机器人加入群 {add.GroupOpenId}，操作者 {add.OperatorOpenId}");

                if (!string.IsNullOrWhiteSpace(_config.Welcome))
                {
                    await reply(new TextMessage(Format(_config.Welcome, add.GroupOpenId, add.OperatorOpenId)))
                        .ConfigureAwait(false);
                }

                await SendNoticeAsync(message, _config.JoinText, add.GroupOpenId, add.OperatorOpenId)
                    .ConfigureAwait(false);

                break;

            case GroupDelRobotMessage del:
                Forget(del.GroupOpenId);
                _left++;
                _leftState?.Set(_left);

                Log.Info($"机器人退出群 {del.GroupOpenId}，操作者 {del.OperatorOpenId}");

                await SendNoticeAsync(message, _config.LeaveText, del.GroupOpenId, del.OperatorOpenId)
                    .ConfigureAwait(false);

                break;
        }
    }

    /// <summary>
    /// 私聊绑定：把自己的 openid 记成退群通知目标
    /// </summary>
    private async Task HandleBindAsync(ProxyMessage message, Func<BaseMessage, Task> reply)
    {
        if (message.SenderType != MessageSenderType.User)
        {
            await reply(new TextMessage("私聊我发这条命令，我才能拿到你的 openid 并绑定"))
                .ConfigureAwait(false);

            return;
        }

        if (string.IsNullOrEmpty(message.Sender))
        {
            await reply(new TextMessage("没拿到你的 openid，绑定失败")).ConfigureAwait(false);

            return;
        }

        _config.LeaveNotify = message.Sender;
        _config.LeaveNotifyGroup = false;
        _config.Normalize();
        SaveConfig();

        Log.Info($"退群通知绑定到用户 {message.Sender}");

        await reply(new TextMessage($"已绑定：以后退群通知会私聊发给你（{message.Sender}）"))
            .ConfigureAwait(false);
    }

    /// <summary>
    /// 取消绑定
    /// </summary>
    private async Task HandleUnbindAsync(Func<BaseMessage, Task> reply)
    {
        _config.LeaveNotify = "";
        _config.Normalize();
        SaveConfig();

        await reply(new TextMessage("已取消退群通知的绑定")).ConfigureAwait(false);
    }

    /// <summary>
    /// 把消息摊成文本
    /// </summary>
    private static string ExtractText(BaseMessage? message)
    {
        return message switch
        {
            TextMessage text => text.Text,
            MarkdownMessage markdown => markdown.Content,
            ListMessage list => string.Join(" ", list.Messages.Select(ExtractText)),
            _ => ""
        };
    }

    /// <summary>
    /// 按模板给通知目标发一条消息，没配目标或内容为空就跳过
    /// </summary>
    private async Task SendNoticeAsync(ProxyMessage message, string? template, string group, string operatorId)
    {
        if (string.IsNullOrWhiteSpace(_config.LeaveNotify))
        {
            return;
        }

        var text = Format(template, group, operatorId);

        if (text.Length == 0)
        {
            return;
        }

        var context = new ProxyMessage
        {
            Id = message.Id,
            Uuid = message.Uuid,
            SenderType = _config.LeaveNotifyGroup ? MessageSenderType.Group : MessageSenderType.User,
            Sender = "system",
            Target = _config.LeaveNotify,
            Message = new TextMessage("")
        };

        try
        {
            if (SendOverride is not null)
            {
                await SendOverride(context, new TextMessage(text)).ConfigureAwait(false);
            }
            else if (_send is not null)
            {
                await _send.SendAsync(context, new TextMessage(text)).ConfigureAwait(false);
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "发送通知失败");
        }
    }

    /// <summary>
    /// 记一个群，状态里也写一份
    /// </summary>
    private void Remember(string group)
    {
        if (string.IsNullOrEmpty(group))
        {
            return;
        }

        var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        lock (_lock)
        {
            _groups[group] = time;
        }

        _groupsState?.Set(group, time);
    }

    /// <summary>
    /// 去掉一个群
    /// </summary>
    private void Forget(string group)
    {
        if (string.IsNullOrEmpty(group))
        {
            return;
        }

        lock (_lock)
        {
            _groups.Remove(group);
        }

        _groupsState?.Remove(group);
    }

    /// <summary>
    /// 套模板：\n 换行，{group} 群，{operator} 操作者
    /// </summary>
    /// <param name="template">模板</param>
    /// <param name="group">群 openid</param>
    /// <param name="operatorId">操作者 openid</param>
    /// <returns>结果文本</returns>
    internal static string Format(string? template, string group, string operatorId, DateTime? time = null)
    {
        return (template ?? "")
            .Replace("\\n", "\n")
            .Replace("{group}", group ?? "")
            .Replace("{operator}", operatorId ?? "")
            .Replace("{time}", (time ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss"))
            .Trim();
    }

    /// <summary>
    /// 面板保存两段回复内容
    /// </summary>
    /// <param name="welcome">进群欢迎语</param>
    /// <param name="leaveText">退群通知内容</param>
    internal void SetReplies(string? welcome, string? leaveText, string? joinText)
    {
        _config.Welcome = welcome ?? "";
        _config.LeaveText = leaveText ?? "";
        _config.JoinText = joinText ?? "";
        _config.Normalize();
        SaveConfig();
    }

    /// <summary>
    /// 面板恢复默认的两段回复内容
    /// </summary>
    internal void ResetReplies()
    {
        var defaults = new NotifyConfig();

        _config.Welcome = defaults.Welcome;
        _config.LeaveText = defaults.LeaveText;
        _config.JoinText = defaults.JoinText;
        _config.Normalize();
        SaveConfig();
    }

    /// <summary>
    /// 面板预览：用示例群和示例操作者套模板
    /// </summary>
    /// <param name="template">模板</param>
    /// <returns>预览文本</returns>
    internal static string Preview(string? template)
    {
        return Format(template, "示例群", "示例操作者", DateTime.Now);
    }

    /// <summary>
    /// 读上次落盘的计数
    /// </summary>
    private static int ReadCount(StateValueHandle handle)
    {
        try
        {
            return handle.Get() switch
            {
                long value => (int)value,
                int value => value,
                string value when int.TryParse(value, out var parsed) => parsed,
                _ => 0
            };
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new NotifyConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<NotifyConfig>(File.ReadAllText(file), JsonOptions)
                    ?? new NotifyConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new NotifyConfig();
            }
        }

        config.Normalize();
        _config = config;
    }

    /// <summary>
    /// 写配置
    /// </summary>
    private void SaveConfig()
    {
        var file = ConfigFile;

        if (string.IsNullOrEmpty(file))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_path);
            File.WriteAllText(file, JsonSerializer.Serialize(_config, JsonOptions));
        }
        catch (Exception e)
        {
            Log.Error(e, "保存配置失败");
        }
    }
}