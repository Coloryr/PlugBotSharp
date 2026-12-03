using System.Text.Json.Nodes;
using PlugBotSharp.Api;

namespace QuotaPlugin;

/// <summary>
/// 额度插件的面板：多行编辑回复模板，点变量插入，下面实时预览
/// </summary>
public static class QuotaPanel
{
    /// <summary>
    /// 可用变量和说明，面板上一并给出去
    /// </summary>
    private static readonly (string Name, string Desc)[] Variables =
    [
        ("{used}", "已用条数"),
        ("{left}", "剩余条数"),
        ("{limit}", "每天上限"),
        ("{percent}", "已用百分比"),
        ("{date}", "今天日期"),
        ("{group}", "群 openid")
    ];

    private const string Html = """
        <style>
          .qp { display: flex; flex-direction: column; gap: 10px; padding: 14px; font-size: 13px; color: #1f2937; }
          .qp-vars { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; color: #6b7280; }
          .qp-chip { padding: 3px 9px; border: 1px solid #c7d2fe; border-radius: 999px; background: #eef2ff; color: #4338ca; cursor: pointer; font: inherit; }
          .qp-chip:hover { background: #e0e7ff; }
          .qp-textarea { width: 100%; min-height: 110px; padding: 8px 10px; border: 1px solid #d1d5db; border-radius: 8px; font: inherit; resize: vertical; }
          .qp-bar { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
          .qp-btn { padding: 5px 12px; border: 1px solid #d1d5db; border-radius: 6px; background: #fff; cursor: pointer; font: inherit; }
          .qp-btn.primary { background: #4f46e5; border-color: #4f46e5; color: #fff; }
          .qp-status { color: #6b7280; }
          .qp-sub { color: #374151; font-weight: 600; }
          .qp-preview { margin: 0; padding: 10px; border-radius: 8px; background: #f8fafc; white-space: pre-wrap; }
        </style>
        <div class="qp">
          <div class="qp-vars" id="vars"></div>
          <textarea class="qp-textarea" id="tpl" placeholder="本群今日主动消息&#92;n已用：{used}/{limit}&#92;n剩余：{left}"></textarea>
          <div class="qp-bar">
            <button class="qp-btn primary" id="save" type="button">保存</button>
            <button class="qp-btn" id="reset" type="button">恢复默认</button>
            <span class="qp-status" id="status"></span>
          </div>
          <div class="qp-sub">预览</div>
          <pre class="qp-preview" id="preview"></pre>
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
            el('tpl').value = data.template || '';
            el('preview').textContent = data.preview || '';
            renderVars(data.variables || []);
          }

          function renderVars(variables) {
            var box = el('vars');
            box.textContent = '';

            var tip = document.createElement('span');
            tip.textContent = '点变量插入：';
            box.appendChild(tip);

            variables.forEach(function (item) {
              var chip = document.createElement('button');
              chip.type = 'button';
              chip.className = 'qp-chip';
              chip.textContent = item.name;
              chip.title = item.desc || '';
              chip.addEventListener('click', function () { insert(item.name); });
              box.appendChild(chip);
            });
          }

          function insert(token) {
            var area = el('tpl');
            var head = area.value.slice(0, area.selectionStart == null ? area.value.length : area.selectionStart);
            var tail = area.value.slice(area.selectionStart == null ? area.value.length : area.selectionStart);

            area.value = head + token + tail;
            area.focus();
            refresh();
          }

          function refresh() {
            clearTimeout(timer);

            timer = setTimeout(function () {
              window.panelAction('template', { action: 'preview', template: el('tpl').value }).then(function (res) {
                el('preview').textContent = res.data.preview || '';
              }).catch(function (err) {
                status('预览失败：' + (err && err.message ? err.message : err));
              });
            }, 250);
          }

          function call(action) {
            status(action === 'save' ? '保存中…' : '');

            window.panelAction('template', { action: action, template: el('tpl').value }).then(function (res) {
              apply(res.data);
              status(res.message || '已保存');
            }).catch(function (err) {
              status('操作失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('tpl').addEventListener('input', refresh);
            el('save').addEventListener('click', function () { call('save'); });
            el('reset').addEventListener('click', function () { call('reset'); });

            window.panelAction('template', { action: 'load' }).then(function (res) {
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
            Title = "回复模板",
            Description = "多行编辑查额度时回复的内容，点变量插入、下面实时预览",
            Html = Html
        };
    }

    /// <summary>
    /// 执行面板操作
    /// </summary>
    /// <param name="plugin">插件实例</param>
    /// <param name="key">操作标识，只有 template</param>
    /// <param name="argument">参数：action（load / save / reset / preview）、template</param>
    /// <returns>结果</returns>
    public static Task<PanelResult> Invoke(PluginMain plugin, string key, JsonNode? argument = null)
    {
        if (key != "template")
        {
            return Task.FromResult(PanelResult.Fail("未知操作：" + key));
        }

        var action = ReadString(argument, "action") ?? "load";

        switch (action)
        {
            case "save":
                plugin.SetTemplate(Escape(ReadString(argument, "template")));

                return Task.FromResult(PanelResult.Success("模板已保存", Data(plugin)));

            case "reset":
                plugin.ResetTemplate();

                return Task.FromResult(PanelResult.Success("已恢复默认模板", Data(plugin)));

            case "preview":
                return Task.FromResult(PanelResult.Success("", new JsonObject
                {
                    ["preview"] = plugin.Preview(ReadString(argument, "template"))
                }));

            default:
                return Task.FromResult(PanelResult.Success("", Data(plugin)));
        }
    }

    /// <summary>
    /// 面板数据：模板、上限、预览、变量表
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
            ["template"] = Unescape(plugin.Template),
            ["limit"] = plugin.Config.Limit,
            ["preview"] = plugin.Preview(plugin.Template),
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
    /// 编辑框里的真换行，存回去还是字面 \\n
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
