using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using NLog;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Api.Messages;
using PlugBotSharp.QQLib;

namespace QaPlugin;

/// <summary>
/// 问答插件：命令对上就回配置的文本 / 图片；按钮矩阵还会带一组按键。
/// 配置只有 5 项，问答和矩阵分别由两个面板视图管理
/// </summary>
public class PluginMain : IBasePlugin, IPanelView
{
    /// <summary>
    /// QQ 代理的组件 id，只有它支持内嵌键盘
    /// </summary>
    private const string QqProxyId = "qqproxy";

    /// <summary>
    /// 图片内容 + 键盘时，键盘那条消息的正文
    /// </summary>
    private const string KeyboardCaption = "请选择";

    private static readonly Logger Log = LogManager.GetLogger("Qa");

    /// <summary>
    /// 每个人上次触发的时间
    /// </summary>
    private readonly ConcurrentDictionary<string, long> _cooldowns = new();

    private string _path = "";
    private QaConfig _config = new();
    private List<QaAnswer> _answers = [];
    private List<QaMatrix> _matrices = [];
    private volatile bool _enabled;

    /// <summary>
    /// 配置文件路径
    /// </summary>
    public string ConfigFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Config.json");

    /// <summary>
    /// 问答数据文件，由「文本 / 图片问答」面板维护
    /// </summary>
    public string AnswersFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Answers.json");

    /// <summary>
    /// 按钮矩阵数据文件，由「按钮矩阵」面板维护
    /// </summary>
    public string MatricesFile => string.IsNullOrEmpty(_path) ? "" : Path.Combine(_path, "Keyboards.json");

    /// <summary>
    /// 当前问答
    /// </summary>
    public IReadOnlyList<QaAnswer> Answers => _answers;

    /// <summary>
    /// 当前按钮矩阵
    /// </summary>
    public IReadOnlyList<QaMatrix> Matrices => _matrices;

    /// <summary>
    /// 当前配置，面板用
    /// </summary>
    internal QaConfig Config => _config;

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

        ReadAll();

        return true;
    }

    /// <inheritdoc/>
    public bool Load()
    {
        ReadAll();

        return true;
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ReadAll();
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
        _cooldowns.Clear();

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

        if (data.TryGetValue("Head", out var head) && head is ConfigStringMap headMap)
        {
            config.Head = headMap.Value;
        }

        if (data.TryGetValue("Match", out var match) && match is ConfigEnumMap matchMap)
        {
            config.Match = matchMap.Value;
        }

        if (data.TryGetValue("IgnoreCase", out var ignoreCase) && ignoreCase is ConfigBoolMap ignoreCaseMap)
        {
            config.IgnoreCase = ignoreCaseMap.Value;
        }

        if (data.TryGetValue("CooldownSeconds", out var cooldown) && cooldown is ConfigIntMap cooldownMap)
        {
            config.CooldownSeconds = cooldownMap.Value;
        }

        if (data.TryGetValue("MenuKeyboard", out var keyboard) && keyboard is ConfigBoolMap keyboardMap)
        {
            config.MenuKeyboard = keyboardMap.Value;
        }

        config.Normalize();

        SaveConfig();
    }

    /// <inheritdoc/>
    public void RegisterEventHook(IRegister register)
    {
        register.SubscribeMessage(Handle);
    }

    /// <inheritdoc/>
    public List<PanelView> GetPanelView()
    {
        return [QaPanels.AnswersView(), QaPanels.MatricesView()];
    }

    /// <inheritdoc/>
    public Task<PanelResult> InvokePanelAction(string key, JsonNode? argument = null)
    {
        return QaPanels.Invoke(this, key, argument);
    }

    /// <summary>
    /// 处理一条消息，返回要回复的消息；测试里直接调这个
    /// </summary>
    /// <param name="message">收到的消息</param>
    /// <returns>要回复的消息，空列表表示不回</returns>
    public List<BaseMessage> Handle(ProxyMessage message)
    {
        if (!_enabled || message is null)
        {
            return [];
        }

        var text = QaText.Extract(message.Message).Trim();

        if (text.Length == 0)
        {
            return [];
        }

        var answer = FindAnswer(text);
        var matrix = answer is null ? FindMatrix(text) : null;

        if (answer is null && matrix is null)
        {
            return [];
        }

        if (IsCoolingDown(message, out var remaining))
        {
            return [new TextMessage($"操作太频繁了，{remaining} 秒后再试")];
        }

        return answer is not null ? BuildAnswerReply(answer) : BuildMatrixReply(message, matrix!);
    }

    /// <summary>
    /// 给命令补全局指令头
    /// </summary>
    /// <param name="command">配置里的命令</param>
    /// <returns>实际匹配用命令</returns>
    internal string CommandText(string command)
    {
        var text = (command ?? "").Trim();
        var head = _config.Head;

        if (string.IsNullOrEmpty(head))
        {
            return text;
        }

        return text.StartsWith(head, _config.Comparison) ? text : head + text;
    }

    /// <summary>
    /// 保存问答，写文件并立即生效
    /// </summary>
    /// <param name="items">面板提交的列表</param>
    /// <returns>是否成功和提示</returns>
    internal (bool Ok, string Message) SaveAnswers(IEnumerable<QaAnswer>? items)
    {
        var (ok, message, cleaned) = QaStore.NormalizeAnswers(items);

        if (!ok)
        {
            return (false, message);
        }

        try
        {
            QaStore.Save(AnswersFile, cleaned);
        }
        catch (Exception e)
        {
            Log.Error(e, "保存问答失败");

            return (false, "保存失败：" + e.Message);
        }

        _answers = cleaned;

        return (true, message);
    }

    /// <summary>
    /// 保存矩阵，写文件并立即生效
    /// </summary>
    /// <param name="items">面板提交的列表</param>
    /// <returns>是否成功和提示</returns>
    internal (bool Ok, string Message) SaveMatrices(IEnumerable<QaMatrix>? items)
    {
        var (ok, message, cleaned) = QaStore.NormalizeMatrices(items);

        if (!ok)
        {
            return (false, message);
        }

        try
        {
            QaStore.Save(MatricesFile, cleaned);
        }
        catch (Exception e)
        {
            Log.Error(e, "保存按钮矩阵失败");

            return (false, "保存失败：" + e.Message);
        }

        _matrices = cleaned;

        return (true, message);
    }

    /// <summary>
    /// 拼问答回复：文本或者图片
    /// </summary>
    private List<BaseMessage> BuildAnswerReply(QaAnswer answer)
    {
        return answer.Kind == QaContentKind.Text
            ? [new TextMessage(answer.Content)]
            : [BuildImage(answer.Content)];
    }

    /// <summary>
    /// 拼矩阵回复：内容 + 键盘，平台不支持键盘时退化成文字按钮列表
    /// </summary>
    private List<BaseMessage> BuildMatrixReply(ProxyMessage message, QaMatrix matrix)
    {
        var withKeyboard = _config.MenuKeyboard && SupportsKeyboard(message);
        var keyboard = withKeyboard
            ? QaKeyboards.Build(matrix, CommandText, message.SenderType == MessageSenderType.User)
            : null;

        if (matrix.Kind == QaContentKind.Text)
        {
            // 正文可以不填，只发按钮；QQ 的 markdown 不能是空的，用一句提示顶上
            if (keyboard is not null)
            {
                return [QaKeyboards.Payload(matrix.Content.Length > 0 ? matrix.Content : KeyboardCaption, keyboard)];
            }

            if (!_config.MenuKeyboard)
            {
                // 关掉键盘就只回内容；内容为空时至少把按钮列出来，不能回一条空消息
                return matrix.Content.Length > 0
                    ? [new TextMessage(matrix.Content)]
                    : [new TextMessage(QaKeyboards.ButtonList(matrix, CommandText))];
            }

            var list = QaKeyboards.ButtonList(matrix, CommandText);

            return [new TextMessage(matrix.Content.Length > 0 ? matrix.Content + "\n\n" + list : list)];
        }

        var image = BuildImage(matrix.Content);

        if (keyboard is not null)
        {
            // QQ 一条消息只能一种 msg_type：先发图，再发带键盘的 markdown
            return [new ListMessage(image, QaKeyboards.Payload(KeyboardCaption, keyboard))];
        }

        if (!_config.MenuKeyboard)
        {
            return [image];
        }

        return [new ListMessage(image, new TextMessage(QaKeyboards.ButtonList(matrix, CommandText)))];
    }

    /// <summary>
    /// 图片内容转成消息：http(s) 走地址，其它按相对 Configs/qa 的路径
    /// </summary>
    private BaseMessage BuildImage(string content)
    {
        if (content.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || content.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return new ImageUrlMessage(content, ImageTypeOf(content));
        }

        // 配置里可能写的是斜杠，统一成当前系统的分隔符
        var relative = content.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var path = Path.IsPathRooted(relative) ? relative : Path.Combine(_path, relative);

        if (!File.Exists(path))
        {
            return new TextMessage($"图片不存在：{content}");
        }

        return new ImageFileMessage(path, ImageTypeOf(path));
    }

    /// <summary>
    /// 按扩展名判断图片类型
    /// </summary>
    private static ImageType ImageTypeOf(string pathOrUrl)
    {
        var ext = Path.GetExtension(pathOrUrl.Split('?')[0]).ToLowerInvariant();

        return ext switch
        {
            ".jpg" or ".jpeg" => ImageType.Jpeg,
            ".webp" => ImageType.Webp,
            _ => ImageType.Png
        };
    }

    /// <summary>
    /// 找命中的问答，多条都能对上时取更长的命令
    /// </summary>
    private QaAnswer? FindAnswer(string text)
    {
        QaAnswer? best = null;
        var bestScore = -1;

        foreach (var answer in _answers)
        {
            var score = MatchScore(text, CommandText(answer.Command));

            if (score > bestScore)
            {
                bestScore = score;
                best = answer;
            }
        }

        return best;
    }

    /// <summary>
    /// 找命中的矩阵，问答已经命中时不再看矩阵
    /// </summary>
    private QaMatrix? FindMatrix(string text)
    {
        QaMatrix? best = null;
        var bestScore = -1;

        foreach (var matrix in _matrices)
        {
            var score = MatchScore(text, CommandText(matrix.Command));

            if (score > bestScore)
            {
                bestScore = score;
                best = matrix;
            }
        }

        return best;
    }

    /// <summary>
    /// 一条命令的匹配分数，-1 表示没对上
    /// </summary>
    private int MatchScore(string text, string command)
    {
        if (command.Length == 0)
        {
            return -1;
        }

        switch (_config.MatchMode)
        {
            case QaMatchMode.Exact:
                return text.Equals(command, _config.Comparison) ? 1000 + command.Length : -1;

            case QaMatchMode.Prefix:
                if (!text.StartsWith(command, _config.Comparison))
                {
                    return -1;
                }

                // /help 不能吃掉 /helper
                if (text.Length > command.Length && !char.IsWhiteSpace(text[command.Length]))
                {
                    return -1;
                }

                return 500 + command.Length;

            default:
                return text.Contains(command, _config.Comparison) ? 100 + command.Length : -1;
        }
    }

    /// <summary>
    /// 这个平台支不支持内嵌键盘：只有 QQ 的群聊 / 单聊
    /// </summary>
    private static bool SupportsKeyboard(ProxyMessage message)
    {
        return string.Equals(message.Id, QqProxyId, StringComparison.OrdinalIgnoreCase)
            && message.SenderType is MessageSenderType.User or MessageSenderType.Group;
    }

    /// <summary>
    /// 同一个人触发的冷却
    /// </summary>
    private bool IsCoolingDown(ProxyMessage message, out int remaining)
    {
        remaining = 0;

        if (_config.CooldownSeconds <= 0)
        {
            return false;
        }

        var key = $"{message.Id}|{message.Uuid}|{message.Sender}";
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (_cooldowns.TryGetValue(key, out var last))
        {
            var elapsed = now - last;

            if (elapsed < _config.CooldownSeconds)
            {
                remaining = (int)(_config.CooldownSeconds - elapsed);

                return true;
            }
        }

        if (_cooldowns.Count > 2048)
        {
            var expire = now - _config.CooldownSeconds * 2L;

            foreach (var item in _cooldowns)
            {
                if (item.Value < expire)
                {
                    _cooldowns.TryRemove(item.Key, out _);
                }
            }
        }

        _cooldowns[key] = now;

        return false;
    }

    /// <summary>
    /// 读配置 + 问答 + 矩阵
    /// </summary>
    private void ReadAll()
    {
        ReadConfig();
        ReadData();
    }

    /// <summary>
    /// 读配置，失败就用默认值
    /// </summary>
    private void ReadConfig()
    {
        var config = new QaConfig();
        var file = ConfigFile;

        if (!string.IsNullOrEmpty(file) && File.Exists(file))
        {
            try
            {
                config = JsonSerializer.Deserialize<QaConfig>(File.ReadAllText(file), QaStore.Options)
                    ?? new QaConfig();
            }
            catch (Exception e)
            {
                Log.Warn(e, "读取配置失败，用默认值");
                config = new QaConfig();
            }
        }

        config.Normalize();
        _config = config;
    }

    /// <summary>
    /// 读问答和矩阵，坏数据在加载时就被清掉
    /// </summary>
    private void ReadData()
    {
        var answers = QaStore.NormalizeAnswers(QaStore.Load<QaAnswer>(AnswersFile, Log.Warn));
        var matrices = QaStore.NormalizeMatrices(QaStore.Load<QaMatrix>(MatricesFile, Log.Warn));

        if (answers.Message.Length > 0)
        {
            Log.Warn("Answers.json：" + answers.Message);
        }

        if (matrices.Message.Length > 0)
        {
            Log.Warn("Keyboards.json：" + matrices.Message);
        }

        _answers = answers.Items;
        _matrices = matrices.Items;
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
            File.WriteAllText(file, JsonSerializer.Serialize(_config, QaStore.Options));
        }
        catch (Exception e)
        {
            Log.Error(e, "保存配置失败");
        }
    }
}