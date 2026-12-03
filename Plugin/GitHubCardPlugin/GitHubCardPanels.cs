using System.Text.Json.Nodes;
using PlugBotSharp.Api;

namespace GitHubCardPlugin;

/// <summary>
/// 面板：勾选卡片上要显示的字段，并预览仓库 / 用户卡片
/// </summary>
public static class GitHubCardPanels
{
    private const string Style = """
        <style>
          .gc { display: flex; flex-direction: column; gap: 12px; min-height: 320px; padding: 14px; box-sizing: border-box; font-size: 13px; color: #1f2937; }
          .gc-note { margin: 0; color: #6b7280; line-height: 1.6; }
          .gc-cols { display: grid; grid-template-columns: 1fr 1fr; gap: 14px; }
          .gc-box { border: 1px solid #e5e7eb; border-radius: 10px; padding: 12px; background: #f8fafc; }
          .gc-title { margin: 0 0 8px; font-weight: 600; color: #374151; }
          .gc-fields { display: grid; grid-template-columns: 1fr 1fr; gap: 5px 10px; }
          .gc-field { display: flex; align-items: center; gap: 6px; color: #374151; cursor: pointer; }
          .gc-field input { accent-color: #4f46e5; }
          .gc-bar { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
          .gc-btn { padding: 5px 12px; border: 1px solid #d1d5db; border-radius: 6px; background: #fff; cursor: pointer; font: inherit; }
          .gc-btn.primary { background: #4f46e5; border-color: #4f46e5; color: #fff; }
          .gc-status { color: #6b7280; }
          .gc-preview { display: flex; flex-direction: column; gap: 14px; }
          .gc-preview h4 { margin: 0 0 6px; color: #374151; font-size: 13px; }
          .gc-preview img { display: block; max-width: 100%; border: 1px solid #e5e7eb; border-radius: 10px; background: #0d1117; }
        </style>
        """;

    private const string Html = Style + """
        <div class="gc">
          <p class="gc-note">勾选卡片上要显示的内容；头像和 topics 在「配置」页控制。预览使用当前保存的主题和宽度。</p>
          <div class="gc-cols">
            <div class="gc-box">
              <p class="gc-title">仓库卡片</p>
              <div class="gc-fields" id="repo-fields"></div>
            </div>
            <div class="gc-box">
              <p class="gc-title">用户卡片</p>
              <div class="gc-fields" id="user-fields"></div>
            </div>
          </div>
          <div class="gc-bar">
            <button class="gc-btn primary" id="save" type="button">保存</button>
            <button class="gc-btn" id="preview" type="button">预览</button>
            <button class="gc-btn" id="reload" type="button">重新加载</button>
            <span class="gc-status" id="status"></span>
          </div>
          <div class="gc-preview">
            <div><h4>仓库卡片预览</h4><img id="repo-preview" alt="仓库卡片预览" hidden></div>
            <div><h4>用户卡片预览</h4><img id="user-preview" alt="用户卡片预览" hidden></div>
          </div>
        </div>
        <script>
        (function () {
          var state = { repo: [], user: [] };

          function el(id) {
            return document.getElementById(id);
          }

          function status(text) {
            el('status').textContent = text;
          }

          function clearPreview() {
            el('repo-preview').hidden = true;
            el('user-preview').hidden = true;
            status('勾选已改，点「预览」看效果');
          }

          function renderFields(id, items) {
            var box = el(id);
            box.textContent = '';

            (items || []).forEach(function (item) {
              var label = document.createElement('label');
              label.className = 'gc-field';

              var input = document.createElement('input');
              input.type = 'checkbox';
              input.value = item.key;
              input.checked = !!item.on;
              input.addEventListener('change', clearPreview);

              var text = document.createElement('span');
              text.textContent = item.label;

              label.appendChild(input);
              label.appendChild(text);
              box.appendChild(label);
            });
          }

          function selected(id) {
            return Array.from(document.querySelectorAll('#' + id + ' input:checked')).map(function (item) {
              return item.value;
            });
          }

          function apply(data) {
            state = data || { repo: [], user: [] };
            renderFields('repo-fields', state.repo);
            renderFields('user-fields', state.user);
          }

          function load() {
            status('加载中…');

            window.panelAction('fields', { action: 'load' }).then(function (res) {
              apply(res.data);
              status('');
            }).catch(function (err) {
              status('加载失败：' + (err && err.message ? err.message : err));
            });
          }

          function save() {
            status('保存中…');

            window.panelAction('fields', {
              action: 'save',
              repo: selected('repo-fields'),
              user: selected('user-fields')
            }).then(function (res) {
              apply(res.data);
              el('repo-preview').hidden = true;
              el('user-preview').hidden = true;
              status(res.message || '已保存');
            }).catch(function (err) {
              status('保存失败：' + (err && err.message ? err.message : err));
            });
          }

          function preview() {
            status('渲染中…');

            window.panelAction('fields', {
              action: 'preview',
              repo: selected('repo-fields'),
              user: selected('user-fields')
            }).then(function (res) {
              var repo = el('repo-preview');
              var user = el('user-preview');

              repo.src = res.data.repo;
              repo.hidden = false;
              user.src = res.data.user;
              user.hidden = false;
              status('预览已更新');
            }).catch(function (err) {
              status('预览失败：' + (err && err.message ? err.message : err));
            });
          }

          document.addEventListener('DOMContentLoaded', function () {
            el('save').addEventListener('click', save);
            el('preview').addEventListener('click', preview);
            el('reload').addEventListener('click', load);

            load();
          });
        })();
        </script>
        """;

    /// <summary>
    /// 渲染内容面板
    /// </summary>
    public static PanelView FieldsView()
    {
        return new PanelView
        {
            Kind = "generic",
            Title = "渲染内容",
            Description = "勾选卡片上要显示的字段，预览当前配置的效果",
            Html = Html,
            Buttons =
            [
                new PanelButton
                {
                    Key = "clear-cache",
                    Name = "清理缓存",
                    Description = "删掉已经渲染好的卡片图片，下次查询重新渲染",
                    Style = "danger",
                    Confirm = true
                }
            ]
        };
    }

    /// <summary>
    /// 执行面板操作
    /// </summary>
    public static Task<PanelResult> Invoke(PluginMain plugin, string key, JsonNode? argument = null)
    {
        if (key == "clear-cache")
        {
            var (count, bytes) = plugin.ClearImageCache();

            return Task.FromResult(PanelResult.Success(
                $"已清理 {count} 张图片，释放 {FormatSize(bytes)}"));
        }

        if (key != "fields")
        {
            return Task.FromResult(PanelResult.Fail("未知操作：" + key));
        }

        return Handle(plugin, argument);
    }

    /// <summary>
    /// 把字节数写成 MB / KB
    /// </summary>
    private static string FormatSize(long bytes)
    {
        return bytes switch
        {
            >= 1024 * 1024 => (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB",
            >= 1024 => (bytes / 1024.0).ToString("0.0") + " KB",
            _ => bytes + " B"
        };
    }

    /// <summary>
    /// 字段面板的 load / save / preview
    /// </summary>
    private static async Task<PanelResult> Handle(PluginMain plugin, JsonNode? argument)
    {
        var action = ReadString(argument?["action"]).ToLowerInvariant();

        if (action is "save" or "preview")
        {
            var repoFields = ReadStrings(argument?["repo"]);
            var userFields = ReadStrings(argument?["user"]);

            if (action == "save")
            {
                var (ok, message) = plugin.SaveFields(repoFields, userFields);

                return ok ? PanelResult.Success(message, FieldsData(plugin)) : PanelResult.Fail(message);
            }

            return await PreviewAsync(plugin, repoFields, userFields);
        }

        return PanelResult.Success("", FieldsData(plugin));
    }

    /// <summary>
    /// 用示例数据渲染仓库和用户两张预览图
    /// </summary>
    private static async Task<PanelResult> PreviewAsync(PluginMain plugin, List<string> repoFields,
        List<string> userFields)
    {
        var config = plugin.Config.Clone();

        config.RepoFields = GitHubCardFields.Clean(repoFields, GitHubCardFields.Repo, false);
        config.UserFields = GitHubCardFields.Clean(userFields, GitHubCardFields.User, false);

        try
        {
            var repoHtml = GitHubCardHtml.Build(GitHubCardPreview.Repo(), config, DateTimeOffset.UtcNow, config.Theme);
            var userHtml = GitHubCardHtml.BuildUser(GitHubCardPreview.User(), config, config.Theme);
            var repoPng = await plugin.RenderPreviewAsync(repoHtml, config);
            var userPng = await plugin.RenderPreviewAsync(userHtml, config);

            return PanelResult.Success("", new JsonObject
            {
                ["repo"] = "data:image/png;base64," + Convert.ToBase64String(repoPng),
                ["user"] = "data:image/png;base64," + Convert.ToBase64String(userPng)
            });
        }
        catch (Exception e)
        {
            return PanelResult.Fail("预览失败：" + e.Message);
        }
    }

    /// <summary>
    /// 面板数据：字段和当前开关
    /// </summary>
    private static JsonObject FieldsData(PluginMain plugin)
    {
        var repo = new JsonArray();
        var user = new JsonArray();

        foreach (var (key, label) in GitHubCardFields.Repo)
        {
            repo.Add(new JsonObject
            {
                ["key"] = key,
                ["label"] = label,
                ["on"] = plugin.Config.ShowRepoField(key)
            });
        }

        foreach (var (key, label) in GitHubCardFields.User)
        {
            user.Add(new JsonObject
            {
                ["key"] = key,
                ["label"] = label,
                ["on"] = plugin.Config.ShowUserField(key)
            });
        }

        return new JsonObject
        {
            ["repo"] = repo,
            ["user"] = user
        };
    }

    /// <summary>
    /// 读字符串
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
    /// 读字符串数组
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
