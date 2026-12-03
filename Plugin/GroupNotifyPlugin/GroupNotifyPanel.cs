using System.Text.Json.Nodes;
using PlugBotSharp.Api;

namespace GroupNotifyPlugin;

/// <summary>
/// 回复内容面板：进群欢迎语和退群通知各一块，多行编辑、变量插入、实时预览
/// </summary>
public static class GroupNotifyPanel
{
    /// <summary>
    /// 两段文案都能用的变量
    /// </summary>
    private static readonly (string Name, string Desc)[] Variables =
    [
        ("{group}", "群 openid"),
        ("{operator}", "操作者 openid"),
        ("{time}", "事件时间")
    ];

    private const string Html = """
        <style>
          .gn { display: flex; flex-direction: column; gap: 14px; padding: 14px; font-size: 13px; color: #1f2937; }
          .gn-section { display: flex; flex-direction: column; gap: 8px; }
          .gn-sub { font-weight: 600; color: #374151; }
          .gn-note { color: #6b7280; font-weight: 400; font-size: 12px; margin-left: 6px; }
          .gn-vars { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; color: #6b7280; }
          .gn-chip { padding: 3px 9px; border: 1px solid #c7d2fe; border-radius: 999px; background: #eef2ff; color: #4338ca; cursor: pointer; font: inherit; }
          .gn-chip:hover { background: #e0e7ff; }
          .gn-textarea { width: 100%; min-height: 84px; padding: 8px 10px; border: 1px solid #d1d5db; border-radius: 8px; font: inherit; resize: vertical; }
          .gn-preview { margin: 0; padding: 10px; border-radius: 8px; background: #f8fafc; white-space: pre-wrap; color: #374151; }
          .gn-target { font-size: 12px; color: #6b7280; }
          .gn-bar { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
          .gn-btn { padding: 5px 12px; border: 1px solid #d1d5db; border-radius: 6px; background: #fff; cursor: pointer; font: inherit; }
          .gn-btn.primary { background: #4f46e5; border-color: #4f46e5; color: #fff; }
          .gn-status { color: #6b7280; }
        </style>
        <div class="gn">
          <div class="gn-section">
            <div class="gn-sub">进群欢迎语<span class="gn-note">留空就不发，发到群里（占主动额度）</span></div>
            <div class="gn-vars" id="welcomeVars"></div>
            <textarea class="gn-textarea" id="welcome" placeholder="感谢邀请！发送 /帮助 看看我能做什么。"></textarea>
            <pre class="gn-preview" id="welcomePreview"></pre>
          </div>

          <div class="gn-section">
            <div class="gn-sub">退群通知<span class="gn-note">留空就只记录不通知</span></div>
            <div class="gn-target" id="target"></div>
            <div class="gn-vars" id="leaveVars"></div>
            <textarea class="gn-textarea" id="leave"></textarea>
            <pre class="gn-preview" id="leavePreview"></pre>
          </div>

          <div class="gn-bar">
            <button class="gn-btn primary" id="save" type="button">保存</button>
            <button class="gn-btn" id="reset" type="button">恢复默认</button>
            <span class="gn-status" id="status"></span>
          </div>
        </div>
        <script>
        (function () {
          var timer = 0;

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function apply(data) {
            el('welcome').value = data.welcome || '';
            el('leave').value = data.leaveText || '';
            el('welcomePreview').textContent = data.welcomePreview || '';
            el('leavePreview').textContent = data.leavePreview || '';

            var target = el('target');

            if (!data.notify) {
              target.textContent = '通知目标：未设置 —— 私聊机器人发 ' + (data.bindCommand || '/绑定通知')
                + ' 绑定你自己，也可以在上面配置页填 openid';
            } else if (data.notifyKind === 'user') {
              target.textContent = '通知目标：私聊 ' + data.notify;
            } else {
              target.textContent = '通知目标：群 ' + data.notify;
            }
            renderVars(el('welcomeVars'), el('welcome'), data.variables || []);
            renderVars(el('leaveVars'), el('leave'), data.variables || []);
          }

          function renderVars(box, area, variables) {
            box.textContent = '';

            var tip = document.createElement('span');
            tip.textContent = '点变量插入：';
            box.appendChild(tip);

            variables.forEach(function (item) {
              var chip = document.createElement('button');
              chip.type = 'button';
              chip.className = 'gn-chip';
              chip.textContent = item.name;
              chip.title = item.desc || '';
              chip.addEventListener('click', function () {
                insert(area, item.name);
                refresh(area === el('welcome') ? 'welcome' : 'leave');
              });
              box.appendChild(chip);
            });
          }

          function insert(area, token) {
            var start = area.selectionStart == null ? area.value.length : area.selectionStart;
            var end = area.selectionEnd == null ? start : area.selectionEnd;

            area.value = area.value.slice(0, start) + token + area.value.slice(end);
            area.focus();
            area.selectionStart = area.selectionEnd = start + token.length;
          }

          function refresh(field) {
            clearTimeout(timer);

            timer = setTimeout(function () {
              var template = el(field).value;

              window.panelAction('reply', { action: 'preview', field: field, template: template })
                .then(function (res) {
                  el(field + 'Preview').textContent = res.data.preview || '';
                })
                .catch(function (err) {
                  status('预览失败：' + (err && err.message ? err.message : err));
                });
            }, 250);
          }

          function call(action) {
            status(action === 'save' ? '保存中…' : '');

            window.panelAction('reply', {
              action: action,
              welcome: el('welcome').value,
              leaveText: el('leave').value
            }).then(function (res) {
              apply(res.data);
              status(res.message || '已保存');
            }).catch(function (err) {
              status('操作失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('welcome').addEventListener('input', function () { refresh('welcome'); });
            el('leave').addEventListener('input', function () { refresh('leave'); });
            el('save').addEventListener('click', function () { call('save'); });
            el('reset').addEventListener('click', function () { call('reset'); });

            window.panelAction('reply', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          });
        })();
        </script>
        """;

    /// <summary>
    /// 面板视图
    /// </summary>
    /// <returns>视图</returns>
    public static PanelView BuildView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "回复内容",
            Description = "进群欢迎语和退群通知都可以多行编辑，点变量插入、下面实时预览",
            Html = Html
        };
    }

    /// <summary>
    /// 执行面板操作
    /// </summary>
    /// <param name="plugin">插件实例</param>
    /// <param name="key">操作标识，只有 reply</param>
    /// <param name="argument">参数：action（load / save / reset / preview）和两段文案</param>
    /// <returns>结果</returns>
    public static Task<PanelResult> Invoke(PluginMain plugin, string key, JsonNode? argument = null)
    {
        if (key != "reply")
        {
            return Task.FromResult(PanelResult.Fail("未知操作：" + key));
        }

        var action = ReadString(argument, "action") ?? "load";

        switch (action)
        {
            case "save":
                plugin.SetReplies(Escape(ReadString(argument, "welcome")), Escape(ReadString(argument, "leaveText")));

                return Task.FromResult(PanelResult.Success("已保存", Data(plugin)));

            case "reset":
                plugin.ResetReplies();

                return Task.FromResult(PanelResult.Success("已恢复默认", Data(plugin)));

            case "preview":
                return Task.FromResult(PanelResult.Success("", new JsonObject
                {
                    ["preview"] = PluginMain.Preview(ReadString(argument, "template"))
                }));

            default:
                return Task.FromResult(PanelResult.Success("", Data(plugin)));
        }
    }

    /// <summary>
    /// 面板数据：两段文案、预览、变量表
    /// </summary>
    private static JsonObject Data(PluginMain plugin)
    {
        var variables = new JsonArray();

        foreach (var (name, desc) in Variables)
        {
            variables.Add(new JsonObject
            {
                ["name"] = name,
                ["desc"] = desc
            });
        }

        return new JsonObject
        {
            ["welcome"] = Unescape(plugin.Welcome),
            ["leaveText"] = Unescape(plugin.LeaveText),
            ["welcomePreview"] = PluginMain.Preview(plugin.Welcome),
            ["leavePreview"] = PluginMain.Preview(plugin.LeaveText),
            ["notify"] = plugin.NotifyTarget,
            ["notifyKind"] = plugin.NotifyKind,
            ["bindCommand"] = plugin.BindCommand,
            ["variables"] = variables
        };
    }

    /// <summary>
    /// 存储里用字面 \\n，面板编辑框里换成真换行
    /// </summary>
    private static string Unescape(string? text)
    {
        return (text ?? "").Replace("\\n", "\n");
    }

    /// <summary>
    /// 编辑框里的真换行，存回去还是字面 \\n，配置页的单行输入也能显示
    /// </summary>
    private static string Escape(string? text)
    {
        return (text ?? "").Replace("\r\n", "\n").Replace("\n", "\\n");
    }

    /// <summary>
    /// 从参数里取字符串
    /// </summary>
    private static string? ReadString(JsonNode? argument, string name)
    {
        try
        {
            if (argument is JsonObject obj && obj[name] is JsonValue value && value.TryGetValue<string>(out var text))
            {
                return text;
            }
        }
        catch
        {
            // 参数不是字符串
        }

        return null;
    }
}