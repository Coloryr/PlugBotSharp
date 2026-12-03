using System.Text.Json;
using System.Text.Json.Nodes;
using PlugBotSharp.Api;

namespace QaPlugin;

/// <summary>
/// 两个面板视图：一个管文本 / 图片问答，一个管按钮矩阵。
/// 面板跑在宿主的沙箱 iframe 里，脚本用 panelAction(key, argument) 调后端
/// </summary>
public static class QaPanels
{
    /// <summary>
    /// 两个面板共用的样式。宿主已经显示了视图标题和说明，这里不再重复
    /// </summary>
    private const string Style = """
        <style>
          .qa { display: flex; flex-direction: column; gap: 10px; min-height: 306px; padding: 14px; box-sizing: border-box; font-size: 13px; color: #1f2937; }
          .qa-cols { display: none; grid-template-columns: 170px 90px 1fr 64px; gap: 8px; padding: 0 9px; color: #6b7280; font-size: 12px; }
          .qa-cols.show { display: grid; }
          .qa-rows { display: flex; flex-direction: column; gap: 8px; }
          .qa-row { display: grid; grid-template-columns: 170px 90px 1fr 64px; gap: 8px; align-items: start; padding: 8px; border-radius: 8px; background: #f8fafc; }
          .qa-input, .qa-select, .qa-textarea { width: 100%; padding: 5px 8px; border: 1px solid #d1d5db; border-radius: 6px; font: inherit; background: #fff; box-sizing: border-box; }
          .qa-textarea { min-height: 38px; resize: vertical; }
          .qa-btn { padding: 5px 12px; border: 1px solid #d1d5db; border-radius: 6px; background: #fff; cursor: pointer; white-space: nowrap; font: inherit; }
          .qa-btn.primary { background: #4f46e5; border-color: #4f46e5; color: #fff; }
          .qa-btn.danger { color: #b91c1c; border-color: #fecaca; }
          .qa-btn.mini { padding: 4px 8px; }
          .qa-bar { display: flex; gap: 8px; align-items: center; margin-top: auto; padding-top: 6px; flex-wrap: wrap; }
          .qa-status { color: #6b7280; }
          .qa-empty { padding: 26px 14px; border-radius: 8px; background: #f8fafc; color: #6b7280; text-align: center; }
          .qa-cards { display: flex; flex-direction: column; gap: 10px; }
          .qa-card { display: flex; flex-direction: column; gap: 8px; padding: 0; border: 0; background: transparent; }
          .qa-card + .qa-card { margin-top: 4px; padding-top: 12px; border-top: 1px solid #e5e7eb; }
          .qa-card-head { display: flex; align-items: center; gap: 8px; }
          .qa-card-head > .qa-btn { margin-left: auto; }
          .qa-card > .qa-btn { align-self: flex-start; }
          .qa-card-title { font-weight: 600; color: #374151; }
          .qa-card-meta { color: #6b7280; font-size: 12px; }
          .qa-editor { display: flex; flex-direction: column; gap: 8px; min-width: 0; }
          .qa-line { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
          .qa-line > .qa-input { flex: 1 1 180px; width: auto; min-width: 0; }
          .qa-line > .qa-select { flex: 0 0 auto; width: auto; min-width: 96px; }
          .qa-editor > .qa-btn { align-self: flex-start; }
          .qa-line-head { color: #374151; font-weight: 600; margin-top: 4px; }
          .qa-label { color: #6b7280; white-space: nowrap; }
          .qa-rowgroup { display: flex; flex-direction: column; gap: 6px; padding: 8px; border-radius: 8px; background: #f8fafc; }
          .qa-rowgroup-head { display: flex; align-items: center; gap: 6px; color: #6b7280; font-size: 12px; }
          .qa-spacer { flex: 1; }
          .qa-rowgroup-head > .qa-btn { padding: 3px 8px; font-size: 12px; }
          .qa-preview { display: flex; flex-direction: column; gap: 6px; }
          .qa-preview-row { display: flex; gap: 6px; }
          .qa-preview-row .qa-key { flex: 1 1 0; min-width: 0; }
          .qa-key { padding: 7px 4px; border: 1px solid #c7d2fe; border-radius: 8px; background: #fff; text-align: center; word-break: break-all; }
          .qa-note { color: #6b7280; }
        </style>
        """;

    /// <summary>
    /// 文本 / 图片问答面板
    /// </summary>
    private const string AnswersHtml = Style + """
        <div class="qa">
          <div class="qa-cols" id="cols">
            <span>命令</span><span>类型</span><span>内容</span><span></span>
          </div>
          <div class="qa-rows" id="rows"></div>
          <div class="qa-bar">
            <button class="qa-btn" id="add" type="button">+ 添加一条</button>
            <button class="qa-btn primary" id="save" type="button">保存</button>
            <button class="qa-btn" id="reload" type="button">重新加载</button>
            <span class="qa-status" id="status"></span>
          </div>
        </div>
        <script>
        (function () {
          var items = [];

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function makeRow(item) {
            var row = document.createElement('div');
            row.className = 'qa-row';

            var command = document.createElement('input');
            command.className = 'qa-input';
            command.placeholder = '命令，比如 /帮助';
            command.value = item.command || '';
            command.addEventListener('input', function () { item.command = command.value; });

            var kind = document.createElement('select');
            kind.className = 'qa-select';

            [['text', '文本'], ['image', '图片']].forEach(function (pair) {
              var option = document.createElement('option');
              option.value = pair[0];
              option.textContent = pair[1];
              kind.appendChild(option);
            });

            kind.value = item.kind || 'text';

            var content = document.createElement('textarea');
            content.className = 'qa-textarea';
            content.value = item.content || '';

            function syncPlaceholder() {
              content.placeholder = kind.value === 'image'
                ? '图片地址，或者相对 Configs/qa 的路径'
                : '回复内容，可以多行';
            }

            kind.addEventListener('change', function () {
              item.kind = kind.value;
              syncPlaceholder();
            });

            content.addEventListener('input', function () { item.content = content.value; });

            syncPlaceholder();

            var remove = document.createElement('button');
            remove.className = 'qa-btn danger';
            remove.type = 'button';
            remove.textContent = '删除';
            remove.addEventListener('click', function () {
              var index = items.indexOf(item);

              if (index >= 0) {
                items.splice(index, 1);
              }

              render();
            });

            row.appendChild(command);
            row.appendChild(kind);
            row.appendChild(content);
            row.appendChild(remove);

            item.kind = kind.value;

            return row;
          }

          function render() {
            var rows = el('rows');
            rows.textContent = '';

            el('cols').className = items.length ? 'qa-cols show' : 'qa-cols';

            if (!items.length) {
              var empty = document.createElement('div');
              empty.className = 'qa-empty';
              empty.textContent = '还没有配置，点「添加一条」开始';
              rows.appendChild(empty);

              return;
            }

            items.forEach(function (item) { rows.appendChild(makeRow(item)); });
          }

          function apply(data) {
            items = (data.items || []).map(function (item) {
              return {
                command: item.command || '',
                kind: item.kind || 'text',
                content: item.content || ''
              };
            });

            render();
          }

          function load() {
            status('加载中…');

            window.panelAction('answers', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          }

          function save() {
            status('保存中…');

            window.panelAction('answers', { action: 'save', items: items }).then(function (res) {
              // 有条目被跳过时先不刷新，把卡片留着让人照着提示改
              if (res.message) {
                status(res.message);

                return;
              }

              apply(res.data);
              status('已保存');
            }).catch(function (err) {
              status('保存失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('add').addEventListener('click', function () {
              items.push({ command: '', kind: 'text', content: '' });
              render();
            });

            el('save').addEventListener('click', save);
            el('reload').addEventListener('click', load);

            load();
          });
        })();
        </script>
        """;

    /// <summary>
    /// 按钮矩阵面板：一个命令一张卡片，行和每行的按钮都自己排
    /// </summary>
    private const string MatricesHtml = Style + """
        <div class="qa">
          <div class="qa-cards" id="cards"></div>
          <div class="qa-bar">
            <button class="qa-btn" id="add" type="button">+ 新建矩阵</button>
            <button class="qa-btn primary" id="save" type="button">保存</button>
            <button class="qa-btn" id="reload" type="button">重新加载</button>
            <span class="qa-status" id="status"></span>
          </div>
        </div>
        <script>
        (function () {
          var matrices = [];

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function label(text) {
            var node = document.createElement('span');
            node.className = 'qa-label';
            node.textContent = text;
            return node;
          }

          function input(value, placeholder, onChange) {
            var node = document.createElement('input');
            node.className = 'qa-input';
            node.value = value || '';
            node.placeholder = placeholder || '';
            node.addEventListener('input', function () { onChange(node.value); });
            return node;
          }

          function textarea(value, placeholder, onChange) {
            var node = document.createElement('textarea');
            node.className = 'qa-textarea';
            node.value = value || '';
            node.placeholder = placeholder || '';
            node.addEventListener('input', function () { onChange(node.value); });
            return node;
          }

          function select(values, current, onChange) {
            var node = document.createElement('select');
            node.className = 'qa-select';

            values.forEach(function (pair) {
              var option = document.createElement('option');
              option.value = String(pair[0]);
              option.textContent = pair[1];
              node.appendChild(option);
            });

            node.value = String(current);
            node.addEventListener('change', function () { onChange(node.value); });
            return node;
          }

          function button(text, className, onClick) {
            var node = document.createElement('button');
            node.type = 'button';
            node.className = 'qa-btn ' + (className || '');
            node.textContent = text;
            node.addEventListener('click', onClick);
            return node;
          }

          function totalButtons(matrix) {
            return matrix.rows.reduce(function (sum, row) { return sum + row.length; }, 0);
          }

          function moveRow(matrix, index, delta) {
            var target = index + delta;

            if (target < 0 || target >= matrix.rows.length) {
              return;
            }

            var row = matrix.rows.splice(index, 1)[0];
            matrix.rows.splice(target, 0, row);
            render();
          }

          function moveButton(row, index, delta) {
            var target = index + delta;

            if (target < 0 || target >= row.length) {
              return;
            }

            var item = row.splice(index, 1)[0];
            row.splice(target, 0, item);
            render();
          }

          function renderPreview(preview, matrix) {
            preview.textContent = '';

            var total = totalButtons(matrix);

            if (!total) {
              var empty = document.createElement('div');
              empty.className = 'qa-note';
              empty.textContent = '还没有按钮';
              preview.appendChild(empty);

              return;
            }

            matrix.rows.forEach(function (row) {
              var line = document.createElement('div');
              line.className = 'qa-preview-row';

              row.forEach(function (item) {
                var key = document.createElement('div');
                key.className = 'qa-key';
                key.textContent = (item.label || '(空)').slice(0, 10);
                line.appendChild(key);
              });

              preview.appendChild(line);
            });
          }

          function makeCard(matrix, index) {
            var card = document.createElement('div');
            card.className = 'qa-card';

            var head = document.createElement('div');
            head.className = 'qa-card-head';

            var title = document.createElement('span');
            title.className = 'qa-card-title';
            title.textContent = '命令 ' + (index + 1);
            head.appendChild(title);

            var meta = document.createElement('span');
            meta.className = 'qa-card-meta';
            meta.textContent = '· ' + matrix.rows.length + ' 行 · ' + totalButtons(matrix) + ' 个按钮';
            head.appendChild(meta);

            head.appendChild(button('删除这个矩阵', 'danger', function () {
              matrices.splice(index, 1);
              render();
            }));

            card.appendChild(head);

            var line = document.createElement('div');
            line.className = 'qa-line';
            line.appendChild(label('命令'));
            line.appendChild(input(matrix.command, '比如 /qa', function (value) {
              matrix.command = value;
            }));
            card.appendChild(line);

            line = document.createElement('div');
            line.className = 'qa-line';
            line.appendChild(label('内容'));
            line.appendChild(select([['text', '文本'], ['image', '图片']], matrix.kind, function (value) {
              matrix.kind = value;
              render();
            }));
            card.appendChild(line);

            var content = matrix.kind === 'image'
              ? input(matrix.content, '图片地址，或者相对 Configs/qa 的路径', function (value) {
                matrix.content = value;
              })
              : textarea(matrix.content, '和键盘一起发的文本，可以多行；留空就只发按钮', function (value) {
                matrix.content = value;
              });

            card.appendChild(content);

            line = document.createElement('div');
            line.className = 'qa-line qa-line-head';
            line.textContent = '按钮（每行几个自己排，最多 5 行、每行最多 5 个）';
            card.appendChild(line);

            var preview = document.createElement('div');
            preview.className = 'qa-preview';

            matrix.rows.forEach(function (row, rowIndex) {
              var group = document.createElement('div');
              group.className = 'qa-rowgroup';

              var groupHead = document.createElement('div');
              groupHead.className = 'qa-rowgroup-head';
              groupHead.appendChild(document.createTextNode('第 ' + (rowIndex + 1) + ' 行 · ' + row.length + ' 个按钮'));

              var spacer = document.createElement('span');
              spacer.className = 'qa-spacer';
              groupHead.appendChild(spacer);

              groupHead.appendChild(button('+ 按钮', 'mini', function () {
                if (row.length >= 5) {
                  status('每行最多 5 个按钮');

                  return;
                }

                row.push({ label: '', command: '', action: 'command', permission: 'all', users: [] });
                render();
              }));

              groupHead.appendChild(button('↑', 'mini', function () { moveRow(matrix, rowIndex, -1); }));
              groupHead.appendChild(button('↓', 'mini', function () { moveRow(matrix, rowIndex, 1); }));
              groupHead.appendChild(button('删除行', 'danger mini', function () {
                matrix.rows.splice(rowIndex, 1);
                render();
              }));

              group.appendChild(groupHead);

              row.forEach(function (item, buttonIndex) {
                var rowLine = document.createElement('div');
                rowLine.className = 'qa-line';
                rowLine.appendChild(input(item.label, '按钮文字', function (value) {
                  item.label = value;
                  renderPreview(preview, matrix);
                }));

                rowLine.appendChild(select([['command', '发指令'], ['url', '打开网页']],
                  item.action || 'command', function (value) {
                    item.action = value;
                    render();
                  }));

                rowLine.appendChild(input(item.command,
                  item.action === 'url' ? '按钮要打开的地址' : '点了发送的命令',
                  function (value) {
                    item.command = value;
                  }));

                rowLine.appendChild(select([['all', '所有人'], ['admin', '管理员'], ['users', '指定用户']],
                  item.permission || 'all', function (value) {
                    item.permission = value;

                    if (value !== 'users') {
                      item.users = [];
                    }

                    render();
                  }));

                rowLine.appendChild(button('↑', 'mini', function () { moveButton(row, buttonIndex, -1); }));
                rowLine.appendChild(button('↓', 'mini', function () { moveButton(row, buttonIndex, 1); }));
                rowLine.appendChild(button('删除', 'danger mini', function () {
                  row.splice(buttonIndex, 1);
                  render();
                }));
                group.appendChild(rowLine);

                if (item.permission === 'users') {
                  var usersLine = document.createElement('div');
                  usersLine.className = 'qa-line';
                  usersLine.appendChild(label('用户'));
                  usersLine.appendChild(input((item.users || []).join(','), '用户 openid，逗号或空格分隔',
                    function (value) {
                      item.users = value.split(/[,\s，]+/).filter(function (part) {
                        return part.length > 0;
                      });
                    }));
                  group.appendChild(usersLine);
                }
              });

              card.appendChild(group);
            });

            card.appendChild(button('+ 添加一行', '', function () {
              if (matrix.rows.length >= 5) {
                status('最多 5 行');

                return;
              }

              matrix.rows.push([]);
              render();
            }));

            line = document.createElement('div');
            line.className = 'qa-line qa-line-head';
            line.textContent = '预览';
            card.appendChild(line);

            card.appendChild(preview);
            renderPreview(preview, matrix);

            return card;
          }

          function render() {
            var cards = el('cards');
            cards.textContent = '';

            if (!matrices.length) {
              var empty = document.createElement('div');
              empty.className = 'qa-empty';
              empty.textContent = '还没有矩阵，点下面的「新建矩阵」开始';
              cards.appendChild(empty);

              return;
            }

            matrices.forEach(function (matrix, index) {
              cards.appendChild(makeCard(matrix, index));
            });
          }

          function apply(data) {
            matrices = (data.items || []).map(function (item) {
              return {
                command: item.command || '',
                kind: item.kind || 'text',
                content: item.content || '',
                rows: (item.rows || []).map(function (row) {
                  return (row || []).map(function (button) {
                    return {
                      label: button.label || '',
                      command: button.command || '',
                      action: button.action || 'command',
                      permission: button.permission || 'all',
                      users: (button.users || []).slice()
                    };
                  });
                })
              };
            });

            render();
          }

          function load() {
            status('加载中…');

            window.panelAction('keyboards', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          }

          function save() {
            status('保存中…');

            window.panelAction('keyboards', { action: 'save', items: matrices }).then(function (res) {
              // 有条目被跳过时先不刷新，把卡片留着让人照着提示改
              if (res.message) {
                status(res.message);

                return;
              }

              apply(res.data);
              status('已保存');
            }).catch(function (err) {
              status('保存失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('add').addEventListener('click', function () {
              matrices.push({ command: '', kind: 'text', content: '', rows: [] });
              render();
            });

            el('save').addEventListener('click', save);
            el('reload').addEventListener('click', load);

            load();
          });
        })();
        </script>
        """;


    /// </summary>
    /// <returns>面板视图</returns>
    public static PanelView AnswersView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "文本 / 图片问答",
            Description = "命令对上就回配置的内容，存在 Configs/qa/Answers.json",
            Html = AnswersHtml
        };
    }

    /// <summary>
    /// 按钮矩阵视图
    /// </summary>
    /// <returns>面板视图</returns>
    public static PanelView MatricesView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "按钮矩阵",
            Description = "命令对上就回配置的内容和按键矩阵，存在 Configs/qa/Keyboards.json",
            Html = MatricesHtml
        };
    }

    /// <summary>
    /// 执行面板里的操作
    /// </summary>
    /// <param name="plugin">插件实例</param>
    /// <param name="key">answers / keyboards</param>
    /// <param name="argument">参数：action 是 load / save，save 时带 items</param>
    /// <returns>结果</returns>
    public static Task<PanelResult> Invoke(PluginMain plugin, string key, JsonNode? argument = null)
    {
        return key switch
        {
            "answers" => Task.FromResult(HandleAnswers(plugin, argument)),
            "keyboards" => Task.FromResult(HandleMatrices(plugin, argument)),
            _ => Task.FromResult(PanelResult.Fail("未知操作：" + key))
        };
    }

    /// <summary>
    /// 问答面板的数据
    /// </summary>
    /// <param name="plugin">插件实例</param>
    /// <returns>items 等</returns>
    public static JsonObject AnswersData(PluginMain plugin)
    {
        return new JsonObject
        {
            ["items"] = JsonSerializer.SerializeToNode(plugin.Answers, QaStore.Options)
        };
    }

    /// <summary>
    /// 矩阵面板的数据
    /// </summary>
    /// <param name="plugin">插件实例</param>
    /// <returns>items 和 QQ 键盘的限制</returns>
    public static JsonObject MatricesData(PluginMain plugin)
    {
        return new JsonObject
        {
            ["items"] = JsonSerializer.SerializeToNode(plugin.Matrices, QaStore.Options),
            ["maxRows"] = QaStore.MaxRows,
            ["maxButtonsPerRow"] = QaStore.MaxButtonsPerRow,
            ["maxLabelLength"] = QaStore.MaxLabelLength
        };
    }

    /// <summary>
    /// 问答的 load / save
    /// </summary>
    private static PanelResult HandleAnswers(PluginMain plugin, JsonNode? argument)
    {
        if (!IsSave(argument))
        {
            return PanelResult.Success("", AnswersData(plugin));
        }

        if (!TryReadItems<QaAnswer>(argument, out var items, out var error))
        {
            return PanelResult.Fail(error);
        }

        var (ok, message) = plugin.SaveAnswers(items);

        return ok ? PanelResult.Success(message, AnswersData(plugin)) : PanelResult.Fail(message);
    }

    /// <summary>
    /// 矩阵的 load / save
    /// </summary>
    private static PanelResult HandleMatrices(PluginMain plugin, JsonNode? argument)
    {
        if (!IsSave(argument))
        {
            return PanelResult.Success("", MatricesData(plugin));
        }

        if (!TryReadItems<QaMatrix>(argument, out var items, out var error))
        {
            return PanelResult.Fail(error);
        }

        var (ok, message) = plugin.SaveMatrices(items);

        return ok ? PanelResult.Success(message, MatricesData(plugin)) : PanelResult.Fail(message);
    }

    /// <summary>
    /// 是不是保存操作
    /// </summary>
    private static bool IsSave(JsonNode? argument)
    {
        try
        {
            return string.Equals(argument?["action"]?.GetValue<string>(), "save", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 读面板提交的 items
    /// </summary>
    private static bool TryReadItems<T>(JsonNode? argument, out List<T> items, out string error)
    {
        items = [];
        error = "";

        if (argument is not JsonObject obj || obj["items"] is null)
        {
            error = "请求里缺少 items";

            return false;
        }

        try
        {
            items = obj["items"]!.Deserialize<List<T>>(QaStore.Options) ?? [];

            return true;
        }
        catch (Exception e)
        {
            error = "数据格式不对：" + e.Message;

            return false;
        }
    }
}