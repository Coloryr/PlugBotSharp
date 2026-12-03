using System.Globalization;
using System.Net;
using System.Text;

namespace GitHubCardPlugin;

/// <summary>
/// 把仓库信息拼成一张 HTML 卡片，WebView2 负责渲染成 PNG
/// </summary>
public static class GitHubCardHtml
{
    /// <summary>
    /// 卡片根节点 id，渲染时按它的高度裁图
    /// </summary>
    public const string RootId = "root";

    /// <summary>
    /// 基础样式，颜色都走 CSS 变量
    /// </summary>
    private const string BaseCss = """
        * { box-sizing: border-box; }
        html, body { margin: 0; padding: 0; background: var(--bg); }
        body { font-family: "Segoe UI", "Microsoft YaHei", "PingFang SC", system-ui, sans-serif; }
        #root { padding: 22px; }
        .card {
          position: relative;
          padding: 30px 34px 26px;
          border: 1px solid var(--border);
          border-radius: 20px;
          background: linear-gradient(135deg, var(--card-from), var(--card-to));
          box-shadow: 0 18px 50px rgba(0, 0, 0, .28);
          overflow: hidden;
        }
        .card::after {
          content: "";
          position: absolute;
          right: -90px;
          top: -110px;
          width: 260px;
          height: 260px;
          border-radius: 50%;
          background: radial-gradient(circle, var(--glow), transparent 68%);
          pointer-events: none;
        }
        .head { display: flex; align-items: center; gap: 20px; position: relative; z-index: 1; }
        .avatar {
          width: 76px; height: 76px; flex: 0 0 76px; border-radius: 20px;
          border: 1px solid var(--border); object-fit: cover; background: var(--chip);
        }
        .avatar-letter {
          display: flex; align-items: center; justify-content: center;
          color: #fff; font-size: 34px; font-weight: 700; letter-spacing: 1px;
        }
        .head-main { flex: 1 1 auto; min-width: 0; }
        .owner-line { display: flex; align-items: center; gap: 9px; flex-wrap: wrap; color: var(--muted); font-size: 15px; }
        .owner { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-width: 420px; }
        .slash { opacity: .55; }
        .name {
          margin-top: 3px; font-size: 31px; line-height: 1.22; font-weight: 700; color: var(--text);
          overflow-wrap: anywhere; word-break: break-word;
        }
        .badges { display: flex; gap: 7px; flex-wrap: wrap; }
        .badge {
          padding: 2px 9px; border-radius: 999px; border: 1px solid var(--border);
          color: var(--muted); font-size: 11.5px; font-weight: 600; line-height: 1.6;
        }
        .badge.archived { color: #f0883e; border-color: rgba(240, 136, 62, .45); background: rgba(240, 136, 62, .10); }
        .desc {
          position: relative; z-index: 1; margin: 22px 0 0; color: var(--muted);
          font-size: 15.5px; line-height: 1.68; overflow-wrap: anywhere;
          display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 4; overflow: hidden;
        }
        .desc.empty { font-style: italic; opacity: .72; }
        .stats { position: relative; z-index: 1; display: flex; flex-wrap: wrap; gap: 26px; margin-top: 24px; }
        .stat { display: flex; align-items: center; gap: 8px; color: var(--text); font-size: 15px; }
        .stat svg { width: 16px; height: 16px; color: var(--muted); flex: 0 0 16px; }
        .stat b { font-weight: 650; }
        .stat span { color: var(--muted); font-size: 13px; }
        .topics { position: relative; z-index: 1; display: flex; flex-wrap: wrap; gap: 8px; margin-top: 20px; }
        .topic {
          padding: 3px 10px; border-radius: 999px; background: var(--chip); border: 1px solid var(--border);
          color: var(--accent); font-size: 12.5px; line-height: 1.65;
        }
        .meta {
          position: relative; z-index: 1; display: flex; flex-wrap: wrap; gap: 7px 16px;
          margin-top: 22px; color: var(--muted); font-size: 13px; align-items: center;
        }
        .meta-item { display: flex; align-items: center; gap: 6px; }
        .lang-dot { width: 10px; height: 10px; border-radius: 50%; flex: 0 0 10px; }
        .footer {
          position: relative; z-index: 1; display: flex; justify-content: space-between; gap: 16px;
          margin-top: 24px; padding-top: 18px; border-top: 1px solid var(--border);
          color: var(--accent); font-size: 13.5px; font-weight: 600;
        }
        .footer .branch { color: var(--muted); font-weight: 500; }
        .readme-card {
          position: relative;
          margin-top: 18px;
          padding: 28px 34px 26px;
          border: 1px solid var(--border);
          border-radius: 20px;
          background: linear-gradient(135deg, var(--card-from), var(--card-to));
          box-shadow: 0 18px 50px rgba(0, 0, 0, .28);
        }
        .readme-page { margin-top: 0; }
        .readme-head { display: flex; align-items: baseline; justify-content: space-between; gap: 16px; }
        .readme-heading { display: flex; align-items: baseline; gap: 12px; flex-wrap: wrap; min-width: 0; }
        .readme-title { color: var(--text); font-size: 18px; font-weight: 700; letter-spacing: .4px; }
        .readme-sub { color: var(--muted); font-size: 12.5px; }
        .readme-link {
          color: var(--accent); font-size: 12.5px; max-width: 48%;
          overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
        }
        .readme-body { margin-top: 18px; }
        .readme-empty { margin-top: 18px; color: var(--muted); }
        .user-card .desc { -webkit-line-clamp: 3; }
        .user-meta .meta-item { max-width: 100%; overflow-wrap: anywhere; }
        .readme-more {
          margin-top: 14px; padding-top: 12px; border-top: 1px solid var(--border);
          color: var(--muted); font-size: 12.5px;
        }
        .markdown-body { color: var(--text); font-size: 14.5px; line-height: 1.72; overflow-wrap: anywhere; }
        .readme-body .plain pre, .markdown-body pre {
          background: var(--chip); border: 1px solid var(--border); border-radius: 8px;
          padding: 14px 16px; overflow-x: auto; max-width: 100%;
          font-family: Consolas, "Cascadia Code", "Courier New", monospace; font-size: 12.8px; line-height: 1.55;
        }
        .readme-body .plain pre { white-space: pre-wrap; }
        .markdown-body > :first-child { margin-top: 0 !important; }
        .markdown-body > :last-child { margin-bottom: 0 !important; }
        .markdown-body h1, .markdown-body h2, .markdown-body h3,
        .markdown-body h4, .markdown-body h5, .markdown-body h6 {
          margin: 24px 0 12px; color: var(--text); line-height: 1.3; font-weight: 700;
        }
        .markdown-body h1 { font-size: 26px; padding-bottom: 8px; border-bottom: 1px solid var(--border); }
        .markdown-body h2 { font-size: 21px; padding-bottom: 6px; border-bottom: 1px solid var(--border); }
        .markdown-body h3 { font-size: 18px; }
        .markdown-body h4 { font-size: 16px; }
        .markdown-body h5, .markdown-body h6 { font-size: 14.5px; color: var(--muted); }
        .markdown-body p { margin: 12px 0; }
        .markdown-body a { color: var(--accent); text-decoration: none; }
        .markdown-body a:hover { text-decoration: underline; }
        .markdown-body .anchor { display: none; }
        .markdown-body ul, .markdown-body ol { margin: 12px 0; padding-left: 26px; }
        .markdown-body li { margin: 5px 0; }
        .markdown-body li > p { margin: 6px 0; }
        .markdown-body blockquote {
          margin: 14px 0; padding: 8px 16px; color: var(--muted);
          border-left: 4px solid var(--border); background: var(--chip); border-radius: 0 8px 8px 0;
        }
        .markdown-body code {
          padding: 2px 6px; border-radius: 5px; background: var(--chip); border: 1px solid var(--border);
          font-family: Consolas, "Cascadia Code", "Courier New", monospace; font-size: 12.8px;
        }
        .markdown-body pre code { padding: 0; border: 0; background: transparent; }
        .markdown-body img, .markdown-body video { max-width: 100%; height: auto; border-radius: 6px; }
        .markdown-body hr { height: 1px; border: 0; background: var(--border); margin: 22px 0; }
        .markdown-body table { display: block; width: max-content; max-width: 100%; overflow-x: auto; border-collapse: collapse; margin: 14px 0; }
        .markdown-body th, .markdown-body td { padding: 7px 12px; border: 1px solid var(--border); }
        .markdown-body th { background: var(--chip); font-weight: 700; }
        .markdown-body tr:nth-child(2n) td { background: color-mix(in srgb, var(--chip) 55%, transparent); }
        .markdown-body kbd {
          padding: 1px 6px; border-radius: 5px; border: 1px solid var(--border);
          background: var(--chip); font-size: 12px; font-family: Consolas, monospace;
        }
        .markdown-body details { margin: 12px 0; padding: 8px 14px; border: 1px solid var(--border); border-radius: 8px; background: var(--chip); }
        .markdown-body summary { cursor: default; font-weight: 600; }
        .markdown-body input[type="checkbox"] { margin-right: 6px; vertical-align: middle; }
        .markdown-body .markdown-heading { position: relative; }
        .markdown-body .octicon { width: 16px; height: 16px; vertical-align: text-bottom; }
        """;

    private const string StarIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M8 .25a.75.75 0 0 1 .673.418l1.882 3.815 4.21.612a.75.75 0 0 1 .416 1.279l-3.046 2.97.719 4.192a.75.75 0 0 1-1.088.791L8 12.347l-3.766 1.98a.75.75 0 0 1-1.088-.79l.72-4.194L.818 6.374a.75.75 0 0 1 .416-1.28l4.21-.611L7.327.668A.75.75 0 0 1 8 .25Z"/></svg>
        """;

    private const string ForkIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M5 5.372v.878c0 .414.336.75.75.75h4.5a.75.75 0 0 0 .75-.75v-.878a2.25 2.25 0 1 1 1.5 0v.878a2.25 2.25 0 0 1-2.25 2.25h-1.5v2.128a2.251 2.251 0 1 1-1.5 0V8.5h-1.5A2.25 2.25 0 0 1 3.5 6.25v-.878a2.25 2.25 0 1 1 1.5 0ZM5 3.25a.75.75 0 1 0-1.5 0 .75.75 0 0 0 1.5 0Zm6.75.75a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm-3 8.75a.75.75 0 1 0-1.5 0 .75.75 0 0 0 1.5 0Z"/></svg>
        """;

    private const string IssueIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M8 9.5a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3Z"/><path fill="currentColor" d="M8 0a8 8 0 1 1 0 16A8 8 0 0 1 8 0ZM1.5 8a6.5 6.5 0 1 0 13 0 6.5 6.5 0 0 0-13 0Z"/></svg>
        """;

    private const string EyeIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M8 2c1.981 0 3.671.992 4.933 2.078 1.27 1.091 2.187 2.345 2.637 3.023a1.62 1.62 0 0 1 0 1.798c-.45.678-1.367 1.932-2.637 3.023C11.67 13.008 9.981 14 8 14c-1.981 0-3.671-.992-4.933-2.078C1.797 10.83.88 9.576.43 8.898a1.62 1.62 0 0 1 0-1.798c.45-.677 1.367-1.931 2.637-3.022C4.33 2.992 6.019 2 8 2ZM1.679 7.932a.12.12 0 0 0 0 .136c.411.622 1.241 1.75 2.366 2.717C5.176 11.758 6.527 12.5 8 12.5c1.473 0 2.824-.742 3.955-1.715 1.124-.967 1.954-2.096 2.366-2.717a.12.12 0 0 0 0-.136c-.412-.621-1.242-1.75-2.366-2.717C10.824 4.242 9.473 3.5 8 3.5c-1.473 0-2.824.742-3.955 1.715-1.124.967-1.954 2.096-2.366 2.717ZM8 10a2 2 0 1 1-.001-3.999A2 2 0 0 1 8 10Z"/></svg>
        """;


    private const string PeopleIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M5.5 3.5a2.5 2.5 0 1 1 0 5 2.5 2.5 0 0 1 0-5Zm0 6.5c2.2 0 4 1.8 4 4v1h-8v-1c0-2.2 1.8-4 4-4Zm5.5-5a2 2 0 1 1 0 4 2 2 0 0 1 0-4Zm0 5c1.9 0 3.5 1.4 3.9 3.2l.1.8h-3v-1c0-1.1-.4-2.1-1-2.9Z"/></svg>
        """;

    private const string UserPlusIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M6 3a2.5 2.5 0 1 1 0 5 2.5 2.5 0 0 1 0-5Zm0 6c2.2 0 4 1.8 4 4v1H2v-1c0-2.2 1.8-4 4-4Zm8-5.5v2h2v1.5h-2v2h-1.5v-2h-2V5.5h2v-2H14Z"/></svg>
        """;

    private const string RepoIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="M2 2.5A2.5 2.5 0 0 1 4.5 0h8.75a.75.75 0 0 1 .75.75v12.5a.75.75 0 0 1-.75.75h-2.5a.75.75 0 0 1 0-1.5h1.75v-2h-8a1 1 0 0 0-.714 1.7.75.75 0 0 1-1.072 1.05A2.495 2.495 0 0 1 2 11.5Zm10.5-1h-8a1 1 0 0 0-1 1v6.708A2.486 2.486 0 0 1 4.5 9h8ZM5 12.25a.25.25 0 0 1 .25-.25h3.5a.25.25 0 0 1 .25.25v3.25a.25.25 0 0 1-.4.2l-1.45-1.087a.25.25 0 0 0-.3 0L5.4 15.65a.25.25 0 0 1-.4-.2Z"/></svg>
        """;

    private const string CodeIcon = """
        <svg viewBox="0 0 16 16" aria-hidden="true"><path fill="currentColor" d="m11.28 3.22 4.25 4.25a.75.75 0 0 1 0 1.06l-4.25 4.25a.749.749 0 0 1-1.275-.326.749.749 0 0 1 .215-.734L13.94 8l-3.72-3.72a.749.749 0 0 1 .326-1.275.749.749 0 0 1 .734.215Zm-6.56 0a.751.751 0 0 1 1.042.018.751.751 0 0 1 .018 1.042L2.06 8l3.72 3.72a.749.749 0 0 1-.326 1.275.749.749 0 0 1-.734-.215L.47 8.53a.75.75 0 0 1 0-1.06Z"/></svg>
        """;

    /// <summary>
    /// 拼一张仓库卡片
    /// </summary>
    /// <param name="info">仓库信息</param>
    /// <param name="config">配置</param>
    /// <param name="now">当前时间，算「更新于」用</param>
    /// <param name="theme">命令里指定的主题，空表示用配置里的</param>
    /// <returns>完整 HTML</returns>
    public static string Build(GitHubRepoInfo info, GitHubCardConfig config, DateTimeOffset now,
        string? theme = null)
    {
        var html = new StringBuilder();

        AppendTheme(html, config, theme);
        html.Append("<div id=\"").Append(RootId).Append("\"><div class=\"card\">");

        html.Append("<div class=\"head\">");

        if (config.ShowAvatar)
        {
            if (info.AvatarDataUri.Length > 0)
            {
                html.Append("<img class=\"avatar\" src=\"").Append(info.AvatarDataUri).Append("\" alt=\"\">");
            }
            else
            {
                var (from, to) = AvatarColors(info.Owner);
                var letter = info.Owner.Length > 0 ? char.ToUpperInvariant(info.Owner[0]).ToString() : "?";

                html.Append("<div class=\"avatar avatar-letter\" style=\"background:linear-gradient(135deg,")
                    .Append(from).Append(',').Append(to).Append(")\">")
                    .Append(Encode(letter)).Append("</div>");
            }
        }

        html.Append("<div class=\"head-main\">");
        html.Append("<div class=\"owner-line\"><span class=\"owner\">")
            .Append(Encode(info.Owner)).Append("</span><span class=\"slash\">/</span>");

        if (info.Private)
        {
            html.Append("<span class=\"badge\">Private</span>");
        }

        if (info.Archived)
        {
            html.Append("<span class=\"badge archived\">已归档</span>");
        }

        html.Append("</div><div class=\"name\">").Append(Encode(info.Name)).Append("</div></div></div>");

        if (config.ShowRepoField("description"))
        {
            var description = info.Description;

            if (config.MaxDescriptionLength > 0 && description.Length > config.MaxDescriptionLength)
            {
                description = description[..config.MaxDescriptionLength] + "…";
            }

            if (description.Length == 0)
            {
                html.Append("<div class=\"desc empty\">没有填写描述</div>");
            }
            else
            {
                html.Append("<div class=\"desc\">").Append(Encode(description)).Append("</div>");
            }
        }

        var stats = new StringBuilder();

        if (config.ShowRepoField("stars"))
        {
            AppendStat(stats, StarIcon, info.Stars, "Stars");
        }

        if (config.ShowRepoField("forks"))
        {
            AppendStat(stats, ForkIcon, info.Forks, "Forks");
        }

        if (config.ShowRepoField("issues"))
        {
            AppendStat(stats, IssueIcon, info.OpenIssues, "Issues");
        }

        if (config.ShowRepoField("watchers"))
        {
            AppendStat(stats, EyeIcon, info.Watchers, "Watchers");
        }

        if (stats.Length > 0)
        {
            html.Append("<div class=\"stats\">").Append(stats).Append("</div>");
        }

        if (config.ShowTopics && info.Topics.Count > 0)
        {
            html.Append("<div class=\"topics\">");

            foreach (var topic in info.Topics.Take(6))
            {
                html.Append("<span class=\"topic\">").Append(Encode(topic)).Append("</span>");
            }

            html.Append("</div>");
        }

        var meta = new StringBuilder();

        if (config.ShowRepoField("language") && info.Language.Length > 0)
        {
            meta.Append("<span class=\"meta-item\"><span class=\"lang-dot\" style=\"background:")
                .Append(LanguageColor(info.Language)).Append("\"></span>")
                .Append(Encode(info.Language)).Append("</span>");
        }

        if (config.ShowRepoField("license") && info.License.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">").Append(Encode(info.License)).Append("</span>");
        }

        if (config.ShowRepoField("branch") && info.DefaultBranch.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">默认分支 ").Append(Encode(info.DefaultBranch)).Append("</span>");
        }

        if (config.ShowRepoField("size"))
        {
            meta.Append("<span class=\"meta-item\">").Append(FormatSize(info.SizeKb)).Append("</span>");
        }

        var updated = info.PushedAt ?? info.UpdatedAt;

        if (config.ShowRepoField("updated") && updated is not null)
        {
            meta.Append("<span class=\"meta-item\">更新于 ").Append(Relative(updated.Value, now)).Append("</span>");
        }

        if (meta.Length > 0)
        {
            html.Append("<div class=\"meta\">").Append(meta).Append("</div>");
        }

        if (config.ShowRepoField("link"))
        {
            html.Append("<div class=\"footer\"><span>").Append(Encode(info.HtmlUrl)).Append("</span>");
            html.Append("<span class=\"branch\">").Append(Encode(info.FullName)).Append("</span></div>");
        }

        html.Append("</div>");

        html.Append("</div></body></html>");

        return html.ToString();
    }

    /// <summary>
    /// 单独渲染一张 README 图
    /// </summary>
    /// <param name="info">仓库信息</param>
    /// <param name="config">配置</param>
    /// <param name="theme">命令里指定的主题，空表示用配置里的</param>
    /// <returns>完整 HTML</returns>
    public static string BuildReadme(GitHubRepoInfo info, GitHubCardConfig config, string? theme = null)
    {
        var html = new StringBuilder();

        AppendTheme(html, config, theme, ReadmeBase(info));
        html.Append("<div id=\"").Append(RootId).Append("\"><div class=\"readme-card readme-page\">");
        html.Append("<div class=\"readme-head\"><div class=\"readme-heading\">")
            .Append("<span class=\"readme-title\">README</span>")
            .Append("<span class=\"readme-sub\">").Append(Encode(info.FullName)).Append("</span></div>")
            .Append("<span class=\"readme-link\">").Append(Encode(info.HtmlUrl)).Append("</span></div>");

        if (info.ReadmeHtml.Length == 0)
        {
            html.Append("<div class=\"readme-empty\">这个仓库没有 README</div></div></div></body></html>");

            return html.ToString();
        }

        var limit = Math.Clamp(config.ReadmeMaxHeight, 0, 6000);

        html.Append("<div class=\"readme-body\" id=\"readme-body\"");

        if (limit > 0)
        {
            html.Append(" style=\"max-height:").Append(limit).Append("px;overflow:hidden;\"");
        }

        html.Append('>').Append(info.ReadmeHtml).Append("</div>");

        if (limit > 0)
        {
            html.Append("<div class=\"readme-more\" id=\"readme-more\" hidden>")
                .Append("README 较长，只显示了前 ").Append(limit)
                .Append("px；可在设置里调大 ReadmeMaxHeight")
                .Append("</div>");

            html.Append("""
                <script>
                (function () {
                  function check() {
                    var body = document.getElementById('readme-body');
                    var more = document.getElementById('readme-more');
                    if (body && more && body.scrollHeight > body.clientHeight + 4) {
                      more.hidden = false;
                    }
                  }
                  window.addEventListener('load', check);
                  setTimeout(check, 60);
                  setTimeout(check, 400);
                })();
                </script>
                """);
        }

        html.Append("</div></div></body></html>");

        return html.ToString();
    }

    /// <summary>
    /// 拼一张用户卡片
    /// </summary>
    /// <param name="info">用户信息</param>
    /// <param name="config">配置</param>
    /// <param name="theme">命令里指定的主题，空表示用配置里的</param>
    /// <returns>完整 HTML</returns>
    public static string BuildUser(GitHubUserInfo info, GitHubCardConfig config, string? theme = null)
    {
        var html = new StringBuilder();
        var displayName = info.Name.Length > 0 ? info.Name : info.Login;

        AppendTheme(html, config, theme);
        html.Append("<div id=\"").Append(RootId).Append("\"><div class=\"card user-card\">");

        html.Append("<div class=\"head\">");

        if (config.ShowAvatar)
        {
            if (info.AvatarDataUri.Length > 0)
            {
                html.Append("<img class=\"avatar\" src=\"").Append(info.AvatarDataUri).Append("\" alt=\"\">");
            }
            else
            {
                var (from, to) = AvatarColors(info.Login);
                var letter = info.Login.Length > 0 ? char.ToUpperInvariant(info.Login[0]).ToString() : "?";

                html.Append("<div class=\"avatar avatar-letter\" style=\"background:linear-gradient(135deg,")
                    .Append(from).Append(',').Append(to).Append(")\">")
                    .Append(Encode(letter)).Append("</div>");
            }
        }

        html.Append("<div class=\"head-main\"><div class=\"owner-line\"><span class=\"owner\">@")
            .Append(Encode(info.Login)).Append("</span>");

        if (info.Type.Equals("Organization", StringComparison.OrdinalIgnoreCase))
        {
            html.Append("<span class=\"badge\">Organization</span>");
        }

        if (config.ShowUserField("hireable") && info.Hireable)
        {
            html.Append("<span class=\"badge\">Hireable</span>");
        }

        html.Append("</div><div class=\"name\">").Append(Encode(displayName)).Append("</div></div></div>");

        if (config.ShowUserField("bio"))
        {
            var bio = info.Bio;

            if (config.MaxDescriptionLength > 0 && bio.Length > config.MaxDescriptionLength)
            {
                bio = bio[..config.MaxDescriptionLength] + "…";
            }

            if (bio.Length == 0)
            {
                html.Append("<div class=\"desc empty\">没有填写简介</div>");
            }
            else
            {
                html.Append("<div class=\"desc\">").Append(Encode(bio)).Append("</div>");
            }
        }

        var stats = new StringBuilder();

        if (config.ShowUserField("followers"))
        {
            AppendStat(stats, PeopleIcon, info.Followers, "Followers");
        }

        if (config.ShowUserField("following"))
        {
            AppendStat(stats, UserPlusIcon, info.Following, "Following");
        }

        if (config.ShowUserField("repos"))
        {
            AppendStat(stats, RepoIcon, info.PublicRepos, "Repos");
        }

        if (config.ShowUserField("gists"))
        {
            AppendStat(stats, CodeIcon, info.PublicGists, "Gists");
        }

        if (stats.Length > 0)
        {
            html.Append("<div class=\"stats\">").Append(stats).Append("</div>");
        }

        var meta = new StringBuilder();

        if (config.ShowUserField("company") && info.Company.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">公司：").Append(Encode(info.Company)).Append("</span>");
        }

        if (config.ShowUserField("location") && info.Location.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">位置：").Append(Encode(info.Location)).Append("</span>");
        }

        if (config.ShowUserField("blog") && info.Blog.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">主页：").Append(Encode(info.Blog)).Append("</span>");
        }

        if (config.ShowUserField("twitter") && info.Twitter.Length > 0)
        {
            meta.Append("<span class=\"meta-item\">Twitter：@").Append(Encode(info.Twitter)).Append("</span>");
        }

        if (config.ShowUserField("joined") && info.CreatedAt is not null)
        {
            meta.Append("<span class=\"meta-item\">加入于 ")
                .Append(info.CreatedAt.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("</span>");
        }

        if (meta.Length > 0)
        {
            html.Append("<div class=\"meta user-meta\">").Append(meta).Append("</div>");
        }

        if (config.ShowUserField("link"))
        {
            html.Append("<div class=\"footer\"><span>").Append(Encode(info.HtmlUrl)).Append("</span>");
            html.Append("<span class=\"branch\">@").Append(Encode(info.Login)).Append("</span></div>");
        }

        html.Append("</div></div></body></html>");

        return html.ToString();
    }

    /// <summary>
    /// README 里相对图片的基地址：GitHub 的 raw 目录
    /// </summary>
    private static string ReadmeBase(GitHubRepoInfo info)
    {
        var branch = string.IsNullOrWhiteSpace(info.DefaultBranch) ? "master" : info.DefaultBranch.Trim();

        return $"https://raw.githubusercontent.com/{info.Owner}/{info.Name}/{branch}/";
    }

    /// <summary>
    /// 写 HTML 头和主题变量
    /// </summary>
    private static void AppendTheme(StringBuilder html, GitHubCardConfig config, string? theme,
        string? baseUrl = null)
    {
        var dark = string.Equals(theme ?? config.Theme, "dark", StringComparison.OrdinalIgnoreCase);
        var text = dark ? "#e6edf3" : "#1f2328";
        var muted = dark ? "#8b949e" : "#59636e";
        var border = dark ? "#30363d" : "#d1d9e0";
        var accent = dark ? "#58a6ff" : "#0969da";
        var chip = dark ? "#21262d" : "#f6f8fa";
        var bg = dark ? "#0d1117" : "#f6f8fa";
        var cardFrom = dark ? "#161b22" : "#ffffff";
        var cardTo = dark ? "#0d1117" : "#ffffff";
        var glow = dark ? "rgba(88, 166, 255, .13)" : "rgba(9, 105, 218, .10)";

        html.Append("<!doctype html><html><head><meta charset=\"utf-8\"><style>:root{");
        html.Append("--bg:").Append(bg).Append(';');
        html.Append("--text:").Append(text).Append(';');
        html.Append("--muted:").Append(muted).Append(';');
        html.Append("--border:").Append(border).Append(';');
        html.Append("--accent:").Append(accent).Append(';');
        html.Append("--chip:").Append(chip).Append(';');
        html.Append("--card-from:").Append(cardFrom).Append(';');
        html.Append("--card-to:").Append(cardTo).Append(';');
        html.Append("--glow:").Append(glow).Append(';');
        html.Append("}").Append(BaseCss).Append("</style>");

        // README 里的图片多是相对路径（pics/image.png），没 base 会全部裂图
        if (!string.IsNullOrEmpty(baseUrl))
        {
            html.Append("<base href=\"").Append(Encode(baseUrl)).Append("\">");
        }

        html.Append("</head><body>");
    }

    /// <summary>
    /// 一个统计项
    /// </summary>
    private static void AppendStat(StringBuilder html, string icon, int value, string label)
    {
        html.Append("<span class=\"stat\">").Append(icon)
            .Append("<b>").Append(FormatCount(value)).Append("</b>")
            .Append("<span>").Append(label).Append("</span></span>");
    }

    /// <summary>
    /// 数字缩写：1234 -&gt; 1.2k
    /// </summary>
    public static string FormatCount(int value)
    {
        if (value < 1000)
        {
            return value.ToString();
        }

        if (value < 1_000_000)
        {
            return Trim(value / 1000d) + "k";
        }

        return Trim(value / 1_000_000d) + "m";
    }

    /// <summary>
    /// 一位小数，末尾 .0 去掉
    /// </summary>
    private static string Trim(double value)
    {
        var text = value.ToString("0.0", CultureInfo.InvariantCulture);

        return text.EndsWith(".0", StringComparison.Ordinal) ? text[..^2] : text;
    }

    /// <summary>
    /// 相对时间
    /// </summary>
    public static string Relative(DateTimeOffset value, DateTimeOffset now)
    {
        var span = now - value;

        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        if (span.TotalMinutes < 1)
        {
            return "刚刚";
        }

        if (span.TotalHours < 1)
        {
            return $"{(int)span.TotalMinutes} 分钟前";
        }

        if (span.TotalDays < 1)
        {
            return $"{(int)span.TotalHours} 小时前";
        }

        if (span.TotalDays < 30)
        {
            return $"{(int)span.TotalDays} 天前";
        }

        if (span.TotalDays < 365)
        {
            return $"{(int)(span.TotalDays / 30)} 个月前";
        }

        return $"{(int)(span.TotalDays / 365)} 年前";
    }

    /// <summary>
    /// 仓库大小，GitHub 给的是 KB
    /// </summary>
    public static string FormatSize(long sizeKb)
    {
        if (sizeKb < 1024)
        {
            return sizeKb.ToString(CultureInfo.InvariantCulture) + " KB";
        }

        if (sizeKb < 1024 * 1024)
        {
            return (sizeKb / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        return (sizeKb / 1024d / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
    }

    /// <summary>
    /// 常见语言的颜色
    /// </summary>
    private static string LanguageColor(string language)
    {
        return language.ToLowerInvariant() switch
        {
            "c#" => "#178600",
            "c++" => "#f34b7d",
            "c" => "#555555",
            "java" => "#b07219",
            "python" => "#3572A5",
            "javascript" => "#f1e05a",
            "typescript" => "#3178c6",
            "rust" => "#dea584",
            "go" => "#00ADD8",
            "kotlin" => "#A97BFF",
            "swift" => "#F05138",
            "ruby" => "#701516",
            "php" => "#4F5D95",
            "html" => "#e34c26",
            "css" => "#563d7c",
            "shell" => "#89e051",
            "lua" => "#000080",
            "dart" => "#00B4AB",
            "scala" => "#c22d40",
            "r" => "#198CE7",
            "vue" => "#41b883",
            _ => "#8b949e"
        };
    }

    /// <summary>
    /// 首字母头像的渐变色
    /// </summary>
    private static (string From, string To) AvatarColors(string owner)
    {
        var hash = 0;

        foreach (var ch in owner)
        {
            hash = (hash * 31 + ch) & 0x7fffffff;
        }

        var hue = hash % 360;

        return ($"hsl({hue}, 68%, 48%)", $"hsl({(hue + 42) % 360}, 68%, 34%)");
    }

    /// <summary>
    /// HTML 转义
    /// </summary>
    private static string Encode(string value)
    {
        return WebUtility.HtmlEncode(value ?? "");
    }
}
