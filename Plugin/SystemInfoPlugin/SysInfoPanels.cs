using System.Text.Json.Nodes;
using PlugBotSharp.Api;

namespace SystemInfoPlugin;

/// <summary>
/// 两个自定义面板：回复模板用多行文本框编辑，子命令权限用表格编辑。
/// 面板跑在宿主的沙箱 iframe 里，脚本通过 panelAction(key, argument) 调后端
/// </summary>
public static class SysInfoPanels
{
    /// <summary>
    /// 两个面板共用的样式
    /// </summary>
    private const string Style = """
        <style>
          .si { display: flex; flex-direction: column; gap: 10px; min-height: 320px; padding: 14px; box-sizing: border-box; font-size: 13px; color: #1f2937; }
          .si-note { margin: 0; color: #6b7280; line-height: 1.6; }
          .si-field { display: flex; flex-direction: column; gap: 6px; }
          .si-head { display: flex; align-items: center; gap: 8px; }
          .si-title { font-weight: 600; color: #374151; }
          .si-tag { padding: 1px 6px; border-radius: 999px; background: #eef2ff; color: #4f46e5; font-size: 11px; }
          .si-head .si-btn { margin-left: auto; }
          .si-textarea, .si-input, .si-select { width: 100%; padding: 7px 9px; border: 1px solid #d1d5db; border-radius: 6px; font: inherit; background: #fff; box-sizing: border-box; }
          .si-textarea { min-height: 72px; resize: vertical; font-family: Consolas, "Courier New", monospace; line-height: 1.55; }
          .si-row { display: grid; grid-template-columns: 120px 110px 1fr; gap: 8px; align-items: center; }
          .si-row .si-title { white-space: nowrap; }
          .si-row .si-input { display: none; }
          .si-admin { display: grid; grid-template-columns: 120px 1fr; gap: 8px; align-items: center; }
          .si-bar { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; margin-top: auto; padding-top: 8px; }
          .si-btn { padding: 5px 12px; border: 1px solid #d1d5db; border-radius: 6px; background: #fff; cursor: pointer; white-space: nowrap; font: inherit; }
          .si-btn.primary { background: #4f46e5; border-color: #4f46e5; color: #fff; }
          .si-btn.sm { padding: 3px 8px; font-size: 12px; }
          .si-status { color: #6b7280; }
          .si-sep { height: 1px; background: #e5e7eb; margin: 2px 0; }
        </style>
        """;

    /// <summary>
    /// 模板面板
    /// </summary>
    private const string TemplatesHtml = Style + """
        <div class="si">
          <p class="si-note">用 {变量} 取值，{变量:0.0} 可以格式化数字，{{ 和 }} 输出花括号。留空保存会恢复默认模板。</p>
          <div id="fields"></div>
          <div class="si-sep"></div>
          <div class="si-bar">
            <button class="si-btn primary" id="save" type="button">保存模板</button>
            <button class="si-btn" id="reload" type="button">重新加载</button>
            <span class="si-status" id="status"></span>
          </div>
        </div>
        <script>
        (function () {
          var fields = [
            ['full', '完整报告', 8],
            ['cpu', 'CPU', 5],
            ['memory', '内存', 5],
            ['disk', '磁盘', 4],
            ['network', '网络', 6],
            ['os', '系统', 8],
            ['bot', '进程 / 宿主', 8]
          ];

          var templates = {};
          var defaults = {};
          var boxes = {};

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function build() {
            var host = el('fields');
            host.textContent = '';
            boxes = {};

            fields.forEach(function (field) {
              var key = field[0];
              var wrap = document.createElement('div');
              wrap.className = 'si-field';

              var head = document.createElement('div');
              head.className = 'si-head';

              var title = document.createElement('span');
              title.className = 'si-title';
              title.textContent = field[1];
              head.appendChild(title);

              var tag = document.createElement('span');
              tag.className = 'si-tag';
              tag.textContent = '{变量}';
              head.appendChild(tag);

              var reset = document.createElement('button');
              reset.type = 'button';
              reset.className = 'si-btn sm';
              reset.textContent = '恢复默认';
              reset.addEventListener('click', function () {
                boxes[key].value = defaults[key] || '';
                templates[key] = boxes[key].value;
              });
              head.appendChild(reset);

              var area = document.createElement('textarea');
              area.className = 'si-textarea';
              area.rows = field[2];
              area.spellcheck = false;
              area.value = templates[key] || '';
              area.addEventListener('input', function () {
                templates[key] = area.value;
              });

              boxes[key] = area;

              wrap.appendChild(head);
              wrap.appendChild(area);
              host.appendChild(wrap);
            });
          }

          function apply(data) {
            templates = {};
            defaults = (data && data.defaults) || {};

            fields.forEach(function (field) {
              var key = field[0];
              templates[key] = (data && data.templates && data.templates[key]) || '';
            });

            build();
          }

          function load() {
            status('加载中…');

            window.panelAction('templates', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          }

          function save() {
            status('保存中…');

            window.panelAction('templates', { action: 'save', templates: templates }).then(function (res) {
              apply(res.data);
              status(res.message || '已保存');
            }).catch(function (err) {
              status('保存失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('save').addEventListener('click', save);
            el('reload').addEventListener('click', load);
            load();
          });
        })();
        </script>
        """;

    /// <summary>
    /// 权限面板
    /// </summary>
    private const string AccessHtml = Style + """
        <div class="si">
          <p class="si-note">发送者 id 就是 QQ 的 openid / OneBot 的 user_id；发一条 /sysinfo help，回复末尾会带自己的 id。</p>
          <div class="si-admin">
            <span class="si-title">管理员</span>
            <input class="si-input" id="admins" placeholder="用户 id，逗号或空格分隔" />
          </div>
          <div class="si-sep"></div>
          <div id="rows"></div>
          <div class="si-sep"></div>
          <div class="si-bar">
            <button class="si-btn primary" id="save" type="button">保存权限</button>
            <button class="si-btn" id="reload" type="button">重新加载</button>
            <span class="si-status" id="status"></span>
          </div>
        </div>
        <script>
        (function () {
          var fields = [
            ['full', '完整报告'],
            ['cpu', 'CPU'],
            ['memory', '内存'],
            ['disk', '磁盘'],
            ['network', '网络'],
            ['os', '系统'],
            ['bot', '进程 / 宿主']
          ];

          var admins = [];
          var topics = {};
          var controls = {};

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function split(text) {
            return String(text || '')
              .split(/[,\s，、]+/)
              .map(function (part) { return part.trim(); })
              .filter(function (part) { return part.length > 0; });
          }

          function build() {
            var host = el('rows');
            host.textContent = '';
            controls = {};

            fields.forEach(function (field) {
              var key = field[0];
              var item = topics[key] || { permission: 'all', users: [] };
              topics[key] = item;

              var row = document.createElement('div');
              row.className = 'si-row';

              var title = document.createElement('span');
              title.className = 'si-title';
              title.textContent = field[1];
              row.appendChild(title);

              var select = document.createElement('select');
              select.className = 'si-select';

              [['all', '所有人'], ['admin', '管理员'], ['users', '指定用户'], ['off', '关闭']].forEach(function (pair) {
                var option = document.createElement('option');
                option.value = pair[0];
                option.textContent = pair[1];
                select.appendChild(option);
              });

              select.value = item.permission || 'all';
              row.appendChild(select);

              var users = document.createElement('input');
              users.className = 'si-input';
              users.placeholder = '用户 id，逗号或空格分隔';
              users.value = (item.users || []).join(', ');
              row.appendChild(users);

              function sync() {
                users.style.display = select.value === 'users' ? '' : 'none';
              }

              select.addEventListener('change', function () {
                item.permission = select.value;
                sync();
              });

              users.addEventListener('input', function () {
                item.users = split(users.value);
              });

              sync();
              controls[key] = { select: select, users: users };
              host.appendChild(row);
            });

            el('admins').value = admins.join(', ');
          }

          function apply(data) {
            admins = (data && data.admins) ? data.admins.slice() : [];
            var source = (data && data.topics) ? data.topics : [];
            topics = {};

            fields.forEach(function (field) {
              var key = field[0];
              var found = null;

              for (var i = 0; i < source.length; i++) {
                if (source[i] && source[i].key === key) {
                  found = source[i];
                  break;
                }
              }

              topics[key] = {
                permission: (found && found.permission) || 'all',
                users: (found && found.users) ? found.users.slice() : []
              };
            });

            build();
          }

          function load() {
            status('加载中…');

            window.panelAction('access', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          }

          function save() {
            status('保存中…');

            var list = fields.map(function (field) {
              return {
                key: field[0],
                permission: topics[field[0]].permission,
                users: topics[field[0]].users
              };
            });

            window.panelAction('access', {
              action: 'save',
              admins: split(el('admins').value),
              topics: list
            }).then(function (res) {
              apply(res.data);
              status(res.message || '已保存');
            }).catch(function (err) {
              status('保存失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('save').addEventListener('click', save);
            el('reload').addEventListener('click', load);
            load();
          });
        })();
        </script>
        """;

    /// <summary>
    /// 模板面板
    /// </summary>
    public static PanelView TemplatesView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "回复模板",
            Description = "用多行文本框编辑完整报告和各子命令的模板，存在 Config.json",
            Html = TemplatesHtml
        };
    }

    /// <summary>
    /// 权限面板
    /// </summary>
    public static PanelView AccessView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "子命令权限",
            Description = "给每个子命令单独设权限：所有人 / 管理员 / 指定用户 / 关闭",
            Html = AccessHtml
        };
    }

    /// <summary>
    /// 执行面板操作
    /// </summary>
    public static Task<PanelResult> Invoke(PluginMain plugin, string key, JsonNode? argument = null)
    {
        return key switch
        {
            "templates" => Task.FromResult(HandleTemplates(plugin, argument)),
            "access" => Task.FromResult(HandleAccess(plugin, argument)),
            _ => Task.FromResult(PanelResult.Fail("未知操作：" + key))
        };
    }

    /// <summary>
    /// 模板面板的数据
    /// </summary>
    public static JsonObject TemplatesData(PluginMain plugin)
    {
        var templates = new JsonObject();
        var defaults = new JsonObject();

        foreach (var (key, _) in SysInfoTopics.List)
        {
            templates[key] = plugin.Config.TemplateOf(key);
            defaults[key] = plugin.Config.DefaultTemplateOf(key);
        }

        return new JsonObject
        {
            ["templates"] = templates,
            ["defaults"] = defaults
        };
    }

    /// <summary>
    /// 权限面板的数据
    /// </summary>
    public static JsonObject AccessData(PluginMain plugin)
    {
        var admins = new JsonArray();

        foreach (var id in plugin.Config.Admins)
        {
            admins.Add(id);
        }

        var topics = new JsonArray();

        foreach (var (key, label) in SysInfoTopics.List)
        {
            var access = plugin.Config.AccessOf(key);
            var users = new JsonArray();

            foreach (var id in access.Users)
            {
                users.Add(id);
            }

            topics.Add(new JsonObject
            {
                ["key"] = key,
                ["label"] = label,
                ["permission"] = access.Permission,
                ["users"] = users
            });
        }

        return new JsonObject
        {
            ["admins"] = admins,
            ["topics"] = topics
        };
    }

    /// <summary>
    /// 模板的 load / save
    /// </summary>
    private static PanelResult HandleTemplates(PluginMain plugin, JsonNode? argument)
    {
        if (!IsSave(argument))
        {
            return PanelResult.Success("", TemplatesData(plugin));
        }

        if (argument is not JsonObject root || root["templates"] is not JsonObject source)
        {
            return PanelResult.Fail("请求里缺少 templates");
        }

        var templates = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, _) in SysInfoTopics.List)
        {
            if (!source.TryGetPropertyValue(key, out var node))
            {
                continue;
            }

            try
            {
                templates[key] = node?.GetValue<string>() ?? "";
            }
            catch
            {
                return PanelResult.Fail($"模板 {key} 不是文本");
            }
        }

        var (ok, message) = plugin.SaveTemplates(templates);

        return ok ? PanelResult.Success(message, TemplatesData(plugin)) : PanelResult.Fail(message);
    }

    /// <summary>
    /// 权限的 load / save
    /// </summary>
    private static PanelResult HandleAccess(PluginMain plugin, JsonNode? argument)
    {
        if (!IsSave(argument))
        {
            return PanelResult.Success("", AccessData(plugin));
        }

        if (argument is not JsonObject root || root["topics"] is not JsonArray items)
        {
            return PanelResult.Fail("请求里缺少 topics");
        }

        var admins = ReadStrings(root["admins"]);
        var access = new Dictionary<string, SysInfoAccess>(StringComparer.Ordinal);

        foreach (var node in items)
        {
            if (node is not JsonObject item)
            {
                continue;
            }

            var key = ReadString(item["key"]);

            if (!SysInfoTopics.IsTopic(key))
            {
                continue;
            }

            var permission = ReadString(item["permission"]);

            access[key] = new SysInfoAccess
            {
                Permission = permission.Length == 0 ? SysInfoPermissions.All : permission,
                Users = ReadStrings(item["users"])
            };
        }

        var (ok, message) = plugin.SaveAccess(admins, access);

        return ok ? PanelResult.Success(message, AccessData(plugin)) : PanelResult.Fail(message);
    }

    /// <summary>
    /// 是不是保存操作
    /// </summary>
    private static bool IsSave(JsonNode? argument)
    {
        return string.Equals(ReadString(argument?["action"]), "save", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 读一个字符串节点
    /// </summary>
    private static string ReadString(JsonNode? node)
    {
        try
        {
            return node?.GetValue<string>()?.Trim() ?? "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// 读一个字符串数组
    /// </summary>
    private static List<string> ReadStrings(JsonNode? node)
    {
        var result = new List<string>();

        if (node is not JsonArray array)
        {
            return result;
        }

        foreach (var item in array)
        {
            var value = ReadString(item);

            if (value.Length > 0)
            {
                result.Add(value);
            }
        }

        return result;
    }
}
