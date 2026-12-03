using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using PlugBotSharp.Api;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Core.Components;
using PlugBotSharp.Core.Configs;
using PlugBotSharp.Core.Storage;

namespace PlugBotSharp.Core.Http;

/// <summary>
/// 管理面板接口：组件列表、安装、加载卸载、实例管理
/// </summary>
internal static class AdminApi
{
    /// <summary>
    /// 注册 /api/admin 下的接口
    /// </summary>
    /// <param name="app">asp 应用</param>
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/admin");

        group.MapGet("/overview", Overview);
        group.MapGet("/certs", Certs);
        group.MapGet("/messages", Messages);
        group.MapGet("/components", Components);
        // 转成 Delegate，避免被当成 RequestDelegate 丢掉返回值
        group.MapPost("/components/install", (Delegate)Install);
        group.MapPost("/components/{id}/load", Load);
        group.MapPost("/components/{id}/unload", Unload);
        group.MapPost("/components/{id}/enable", Enable);
        group.MapPost("/components/{id}/disable", Disable);
        group.MapDelete("/components/{id}", Delete);
        group.MapPost("/components/{id}/reload", Reload);
        group.MapGet("/components/{id}/config", ComponentConfig);
        group.MapPost("/components/{id}/config", (Delegate)SaveComponentConfig);

        group.MapGet("/instances", Instances);
        group.MapPost("/instances", (Delegate)CreateInstance);
        group.MapPost("/instances/{uuid}/load", LoadInstance);
        group.MapPost("/instances/{uuid}/reload", ReloadInstance);
        group.MapGet("/instances/{uuid}/config", InstanceConfig);
        group.MapPost("/instances/{uuid}/config", (Delegate)SaveInstanceConfig);
        group.MapPost("/instances/{uuid}/enable", EnableInstance);
        group.MapPost("/instances/{uuid}/disable", DisableInstance);
        group.MapDelete("/instances/{uuid}", DeleteInstance);

        // 代理 / 实例的自定义面板
        group.MapGet("/components/{id}/panel", ComponentPanel);
        group.MapPost("/components/{id}/panel/{key}", (Delegate)RunComponentPanel);
        group.MapGet("/instances/{uuid}/panel", InstancePanel);
        group.MapPost("/instances/{uuid}/panel/{key}", (Delegate)RunInstancePanel);
    }

    /// <summary>
    /// 总览：版本、运行时长、组件与实例的数量，以及它们的实时状态
    /// </summary>
    private static IResult Overview()
    {
        var components = Collect();
        var instances = InstanceManager.List();

        return Ok(new
        {
            version = typeof(BotManager).Assembly.GetName().Version?.ToString(),
            startTime = BotManager.StartTime.ToString("yyyy-MM-dd HH:mm:ss"),
            panelAddress = HttpManager.Address,
            apiAddress = HttpManager.ApiAddress,
            uptime = (DateTime.Now - BotManager.StartTime).ToString(@"d\.hh\:mm\:ss"),
            components = new
            {
                total = components.Count,
                plugins = components.Count(x => x.Meta.Type == ComponentType.Plugin),
                proxies = components.Count(x => x.Meta.Type == ComponentType.Proxy),
                libs = components.Count(x => x.Meta.Type == ComponentType.Lib),
                loaded = components.Count(x => x.Assembly is not null),
                enabled = components.Count(x => x.Assembly?.State == ComponentState.Enabled),
                blocked = components.Count(x => ComponentManager.IsComponentBlocked(x.Meta.Id))
            },
            instances = new
            {
                total = instances.Count,
                loaded = instances.Count(x => x.Loaded),
                enabled = instances.Count(x => x.Enabled)
            },
            // 状态面板：每个组件 / 实例一行，带上它上报的自定义状态
            componentItems = components.Select(x => new
            {
                id = x.Meta.Id,
                name = x.Meta.Name,
                type = x.Meta.Type.ToString(),
                version = x.Meta.Version,
                state = ComponentManager.GetState(x.Meta.Id),
                states = StateRegistry.Get(ComponentManager.FindObject(x.Meta.Id))
            }).ToList(),
            instanceItems = instances.Select(x => new
            {
                uuid = x.Uuid.ToString(),
                proxy = x.Proxy,
                name = x.Name,
                state = x.Loaded ? x.Enabled ? "enabled" : "disabled" : "unloaded",
                states = InstanceManager.GetStates(x.Uuid)
            }).ToList()
        });
    }

    /// <summary>
    /// 消息记录：按方向、组件、实例、类型、关键字、时间段筛选，分页返回
    /// </summary>
    private static IResult Messages(HttpContext ctx)
    {
        var query = ctx.Request.Query;

        var page = ParseInt(query["page"], 1);
        var pageSize = ParseInt(query["pageSize"], 50);

        var result = MessageStore.Query(new MessageQuery
        {
            Page = page,
            PageSize = pageSize,
            Direction = Text(query["direction"]),
            Component = Text(query["component"]),
            Instance = Text(query["instance"]),
            Type = Text(query["type"]),
            Keyword = Text(query["keyword"]),
            From = ParseTime(query["from"], false),
            To = ParseTime(query["to"], true)
        });

        return Ok(new
        {
            total = result.Total,
            page,
            pageSize,
            enabled = MessageStore.Enabled,
            items = result.Items.Select(x => new
            {
                x.Id,
                time = x.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                x.Direction,
                x.Component,
                x.Instance,
                x.SourceInstance,
                x.SenderType,
                x.Sender,
                x.Target,
                x.ReplyId,
                x.Type,
                x.Content
            }).ToList()
        });
    }

    /// <summary>
    /// 取查询参数，空串当没填
    /// </summary>
    private static string? Text(Microsoft.Extensions.Primitives.StringValues value)
    {
        var text = value.ToString().Trim();

        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// 取整数查询参数
    /// </summary>
    private static int ParseInt(Microsoft.Extensions.Primitives.StringValues value, int fallback)
    {
        return int.TryParse(value.ToString(), out var number) ? number : fallback;
    }

    /// <summary>
    /// 解析时间参数，支持 datetime-local 和日期
    /// </summary>
    private static DateTime? ParseTime(Microsoft.Extensions.Primitives.StringValues value, bool endOfDay)
    {
        var text = value.ToString().Trim();

        if (text.Length == 0 || !DateTime.TryParse(text, out var time))
        {
            return null;
        }

        // 只填了日期时，结束时间取当天最后一毫秒
        return endOfDay && text.Length <= 10 ? time.Date.AddDays(1).AddMilliseconds(-1) : time;
    }

    /// <summary>
    /// 证书仓库里的证书，只返回名字和文件名，不返回密码
    /// </summary>
    private static IResult Certs()
    {
        return Ok(CertStore.List()
            .Select(x => new { name = x.Name, file = Path.GetFileName(x.File) })
            .ToList());
    }

    /// <summary>
    /// 组件列表，包含已加载和只在磁盘上的组件
    /// </summary>
    private static IResult Components()
    {
        return Ok(Collect().Select(x => ToView(x.Assembly, x.Meta, x.Folder)).ToList());
    }

    /// <summary>
    /// 安装组件：上传 zip，或者指定本地 zip / 目录。已存在时返回 409，让面板确认覆盖
    /// </summary>
    private static async Task<IResult> Install(HttpContext ctx)
    {
        MetaObj? meta = null;
        string error;
        bool exists;
        List<DependentComponent> restart = [];

        try
        {
            if (ctx.Request.HasFormContentType)
            {
                var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
                var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
                var overwrite = IsTrue(form["overwrite"]);

                if (file is null || file.Length == 0)
                {
                    return Fail("没有收到安装包");
                }

                await using var stream = file.OpenReadStream();

                if (!ComponentInstaller.TryInstallZip(stream, overwrite, out meta, out error, out exists, out restart))
                {
                    return exists ? Exists(meta?.Id ?? "", error) : Fail(error);
                }
            }
            else
            {
                var obj = await ReadJson(ctx, SourceGenerationContext.Default.AdminInstallObj);
                var path = obj?.Path;
                var overwrite = obj?.Overwrite == true;

                if (string.IsNullOrWhiteSpace(path))
                {
                    return Fail("缺少安装路径");
                }

                if (Directory.Exists(path))
                {
                    if (!ComponentInstaller.TryInstallFolder(path, overwrite, out meta, out error, out exists, out restart))
                    {
                        return exists ? Exists(meta?.Id ?? "", error) : Fail(error);
                    }
                }
                else if (File.Exists(path))
                {
                    using var stream = File.OpenRead(path);

                    if (!ComponentInstaller.TryInstallZip(stream, overwrite, out meta, out error, out exists, out restart))
                    {
                        return exists ? Exists(meta?.Id ?? "", error) : Fail(error);
                    }
                }
                else
                {
                    return Fail(BotLang.GetLang(BotLangKey.ComponentPathInvalid, path));
                }
            }

            if (meta is null)
            {
                return Fail(BotLang.GetLang(BotLangKey.ComponentInstallNoManifest));
            }

            // 安装完成后按启用记录直接加载并启用，运行库没有启用这一步
            var loaded = ComponentLoader.LoadComponent(meta.Id);
            var enabled = loaded
                && meta.Type != ComponentType.Lib
                && StateManager.IsComponentEnabled(meta.Id)
                && ComponentManager.EnableComponent(meta.Id);

            // 覆盖组件库时依赖它的组件会被一起卸载，这里按依赖顺序重新加载
            if (loaded)
            {
                foreach (var item in restart)
                {
                    if (!ComponentLoader.LoadComponent(item.Id))
                    {
                        continue;
                    }

                    if (item.Enabled)
                    {
                        ComponentManager.EnableComponent(item.Id);
                    }
                }
            }

            BotManager.Logger?.Info(BotLang.GetLang(BotLangKey.ComponentInstallSuccess, meta.Id));

            return Ok(new { id = meta.Id, loaded, enabled },
                BotLang.GetLang(BotLangKey.ComponentInstallSuccess, meta.Id));
        }
        catch (Exception e)
        {
            BotManager.Logger?.Error(e, BotLang.GetLang(BotLangKey.ComponentInstallFail, meta?.Id ?? "-", e.Message));
            return Fail(BotLang.GetLang(BotLangKey.ComponentInstallFail, meta?.Id ?? "-", e.Message));
        }
    }

    /// <summary>
    /// 表单里的布尔值
    /// </summary>
    private static bool IsTrue(Microsoft.Extensions.Primitives.StringValues value)
    {
        var text = value.ToString();

        return text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1";
    }

    /// <summary>
    /// 组件已经安装，返回 409 让面板确认是否覆盖
    /// </summary>
    private static IResult Exists(string id, string message)
    {
        return Results.Json(new
        {
            ok = false,
            message = string.IsNullOrWhiteSpace(message)
                ? BotLang.GetLang(BotLangKey.ComponentInstallExists, id)
                : message,
            data = new { id, exists = true }
        }, statusCode: StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// 加载组件
    /// </summary>
    private static IResult Load(string id)
    {
        if (ComponentManager.Find(id) is not null)
        {
            return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentLoaded, id));
        }

        if (!ComponentLoader.LoadComponent(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentLoadFail, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentLoaded, id));
    }

    /// <summary>
    /// 卸载组件，依赖它的组件会一起卸载
    /// </summary>
    private static IResult Unload(string id)
    {
        if (!ComponentManager.IsLoaded(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentNotFound, id));
        }

        if (!ComponentManager.UnloadComponent(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentLoadFail, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentUnloaded, id));
    }

    /// <summary>
    /// 启用组件
    /// </summary>
    private static IResult Enable(string id)
    {
        if (!ComponentManager.EnableComponent(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentEnableFail, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentStateChanged, id, true));
    }

    /// <summary>
    /// 禁用组件
    /// </summary>
    private static IResult Disable(string id)
    {
        if (!ComponentManager.DisableComponent(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentNotSupported, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentStateChanged, id, false));
    }

    /// <summary>
    /// 删除组件，先卸载再删除目录
    /// </summary>
    private static IResult Delete(string id)
    {
        if (ComponentManager.IsLoaded(id))
        {
            ComponentManager.UnloadComponent(id);
        }

        if (!ComponentInstaller.TryDelete(id, out var error))
        {
            return Fail(error);
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentDeleteSuccess, id));
    }

    /// <summary>
    /// 重载组件配置：Disable → Reload → Enable
    /// </summary>
    private static IResult Reload(string id)
    {
        if (!ComponentManager.ReloadComponent(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentReloadFail, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentReloaded, id));
    }

    /// <summary>
    /// 读取组件配置项，面板按 type 生成表单
    /// </summary>
    private static IResult ComponentConfig(string id)
    {
        if (!ComponentManager.IsLoaded(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentNotFound, id));
        }

        if (!ComponentManager.TryGetConfigMap(id, out var map))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentConfigNotSupported, id));
        }

        return Ok(map);
    }

    /// <summary>
    /// 保存组件配置项
    /// </summary>
    private static async Task<IResult> SaveComponentConfig(HttpContext ctx, string id)
    {
        if (!ComponentManager.IsLoaded(id))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentNotFound, id));
        }

        var map = await ReadJson(ctx, ConfigMapContext.Default.DictionaryStringConfigMap);

        if (map is null || map.Count == 0)
        {
            return Fail("请求体无效");
        }

        if (!ComponentManager.TryUpdateConfigMap(id, map))
        {
            return Fail(BotLang.GetLang(BotLangKey.ComponentConfigNotSupported, id));
        }

        return Ok(new { id }, BotLang.GetLang(BotLangKey.ComponentConfigSaved, id));
    }

    /// <summary>
    /// 实例列表
    /// </summary>
    private static IResult Instances()
    {
        return Ok(InstanceManager.List().Select(x => new
        {
            uuid = x.Uuid.ToString(),
            proxy = x.Proxy,
            name = x.Name,
            folder = x.Folder,
            loaded = x.Loaded,
            enabled = x.Enabled,
            state = x.Loaded ? x.Enabled ? "enabled" : "disabled" : "unloaded",
            states = InstanceManager.GetStates(x.Uuid),
            buttons = PanelButtons(InstanceManager.TryGetObject(x.Uuid, out var instance) ? instance : null)
        }).ToList());
    }

    /// <summary>
    /// 创建实例
    /// </summary>
    private static async Task<IResult> CreateInstance(HttpContext ctx)
    {
        var obj = await ReadJson(ctx, SourceGenerationContext.Default.AdminInstanceObj);

        if (obj is null)
        {
            return Fail("请求体无效");
        }

        if (!InstanceManager.TryCreate(obj.Proxy, obj.Name ?? "", out var uuid, out var loaded, out var error))
        {
            return Fail(error);
        }

        return Ok(new
        {
            uuid = uuid.ToString(),
            loaded,
            // 加载失败时目录已经建好，提示用户补配置
            warning = loaded ? "" : error
        }, BotLang.GetLang(BotLangKey.InstanceCreateSuccess, uuid));
    }

    /// <summary>
    /// 加载实例
    /// </summary>
    private static IResult LoadInstance(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryLoad(id, out var error))
        {
            return Fail(error);
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceLoadSuccess, uuid));
    }

    /// <summary>
    /// 启用实例
    /// </summary>
    private static IResult EnableInstance(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryEnable(id, out var error))
        {
            return Fail(error);
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceStateChanged, uuid, true));
    }

    /// <summary>
    /// 禁用实例
    /// </summary>
    private static IResult DisableInstance(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryDisable(id, out var error))
        {
            return Fail(error);
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceStateChanged, uuid, false));
    }

    /// <summary>
    /// 重载实例配置：Disable 实例 → 组件 Reload 实例 → Reload 实例 → Enable 实例
    /// </summary>
    private static IResult ReloadInstance(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryReload(id, out var error))
        {
            return Fail(error);
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceReloaded, uuid));
    }

    /// <summary>
    /// 读取实例配置项
    /// </summary>
    private static IResult InstanceConfig(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryGetConfigMap(id, out var map))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceConfigNotSupported, uuid));
        }

        return Ok(map);
    }

    /// <summary>
    /// 保存实例配置项
    /// </summary>
    private static async Task<IResult> SaveInstanceConfig(HttpContext ctx, string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        var map = await ReadJson(ctx, ConfigMapContext.Default.DictionaryStringConfigMap);

        if (map is null || map.Count == 0)
        {
            return Fail("请求体无效");
        }

        if (!InstanceManager.TryUpdateConfigMap(id, map))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceConfigNotSupported, uuid));
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceConfigSaved, uuid));
    }

    /// <summary>
    /// 删除实例，同时删除实例目录
    /// </summary>
    private static IResult DeleteInstance(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryRemove(id, true, out var error))
        {
            return Fail(error);
        }

        return Ok(new { uuid }, BotLang.GetLang(BotLangKey.InstanceRemoveSuccess, uuid));
    }

    /// <summary>
    /// 收集组件：已加载的加上磁盘上未加载的
    /// </summary>
    private static List<(BaseAssembly? Assembly, MetaObj Meta, string Folder)> Collect()
    {
        return ComponentManager.ListAll();
    }

    /// <summary>
    /// 组件转成面板用的结构
    /// </summary>
    /// <param name="assembly">已加载的组件，未加载时为 null</param>
    /// <param name="meta">组件元数据</param>
    /// <param name="folder">组件目录</param>
    private static object ToView(BaseAssembly? assembly, MetaObj meta, string folder)
    {
        var blocked = ComponentManager.IsComponentBlocked(meta.Id);
        var state = ComponentManager.GetState(meta.Id);

        return new
        {
            id = meta.Id,
            name = meta.Name,
            version = meta.Version,
            type = meta.Type.ToString(),
            description = meta.Description,
            dlls = meta.Dlls ?? [],
            deps = (meta.Deps ?? []).Select(x => new { id = x.Id, type = x.Type.ToString(), version = x.Version }).ToList(),
            loaded = assembly is not null,
            enabled = assembly?.State == ComponentState.Enabled,
            blocked,
            state,
            folder,
            states = StateRegistry.Get(ComponentManager.FindObject(meta.Id)),
            // 插件、代理只要实现了 IPanelView 都能在列表里放按钮
            buttons = PanelButtons(ComponentManager.FindObject(meta.Id))
        };
    }

    /// <summary>
    /// 取组件的自定义视图，组件抛异常时当作没有
    /// </summary>
    private static List<PanelView> PanelOf(object? owner)
    {
        if (owner is not IPanelView view)
        {
            return [];
        }

        try
        {
            return view.GetPanelView() ?? [];
        }
        catch (Exception e)
        {
            BotManager.Logger?.Warn(e, "读取自定义面板失败");

            return [];
        }
    }

    /// <summary>
    /// 列表页只带按钮，完整视图去 /panel 拿；多个视图的按钮合并去重
    /// </summary>
    private static List<PanelButton> PanelButtons(object? owner)
    {
        return PanelOf(owner)
            .SelectMany(x => x.Buttons ?? [])
            .DistinctBy(x => x.Key)
            .ToList();
    }

    /// <summary>
    /// 代理的自定义面板，设置页按返回顺序生成 tab
    /// </summary>
    private static IResult ComponentPanel(string id)
    {
        var views = PanelOf(ComponentManager.FindObject(id));

        return views.Count == 0 ? Fail("组件没有自定义面板") : Ok(views);
    }

    /// <summary>
    /// 实例的自定义面板
    /// </summary>
    private static IResult InstancePanel(string uuid)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryGetObject(id, out var instance) || instance is not IPanelView view)
        {
            return Fail("实例没有自定义面板");
        }

        try
        {
            var views = view.GetPanelView() ?? [];

            return views.Count == 0 ? Fail("实例没有自定义面板") : Ok(views);
        }
        catch (Exception e)
        {
            BotManager.Logger?.Warn(e, "读取实例自定义面板失败：" + uuid);

            return Fail("读取自定义面板失败");
        }
    }

    /// <summary>
    /// 执行代理的面板操作
    /// </summary>
    private static async Task<IResult> RunComponentPanel(HttpContext ctx, string id, string key)
    {
        if (ComponentManager.FindObject(id) is not IPanelView view)
        {
            return Fail("组件没有自定义面板");
        }

        return await RunPanel(ctx, view, key);
    }

    /// <summary>
    /// 执行实例的面板操作
    /// </summary>
    private static async Task<IResult> RunInstancePanel(HttpContext ctx, string uuid, string key)
    {
        if (!TryParseUuid(uuid, out var id))
        {
            return Fail(BotLang.GetLang(BotLangKey.InstanceNotFound, uuid));
        }

        if (!InstanceManager.TryGetObject(id, out var instance) || instance is not IPanelView view)
        {
            return Fail("实例没有自定义面板");
        }

        return await RunPanel(ctx, view, key);
    }

    /// <summary>
    /// 调组件面板的操作，结果原样转给面板
    /// </summary>
    private static async Task<IResult> RunPanel(HttpContext ctx, IPanelView view, string key)
    {
        try
        {
            var argument = await ReadNode(ctx);
            var result = await view.InvokePanelAction(key, argument);

            if (result.Ok)
            {
                // 外层 ApiUtil 已经包了 ok / message，这里只放业务数据
                return Ok(result.Data, string.IsNullOrWhiteSpace(result.Message) ? "完成" : result.Message);
            }

            return Fail(string.IsNullOrWhiteSpace(result.Message) ? "执行失败" : result.Message);
        }
        catch (Exception e)
        {
            BotManager.Logger?.Warn(e, "执行自定义面板操作失败：" + key);

            return Fail("执行失败：" + e.Message);
        }
    }

    /// <summary>
    /// 读取一个可选的 JSON 请求体
    /// </summary>
    private static async Task<JsonNode?> ReadNode(HttpContext ctx)
    {
        if (ctx.Request.ContentLength is 0)
        {
            return null;
        }

        try
        {
            return await JsonNode.ParseAsync(ctx.Request.Body, cancellationToken: ctx.RequestAborted);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// 读取 json 请求体
    /// </summary>
    private static Task<T?> ReadJson<T>(HttpContext ctx, JsonTypeInfo<T> info)
    {
        return ApiUtil.Read(ctx, info);
    }

    /// <summary>
    /// 解析实例 uuid
    /// </summary>
    private static bool TryParseUuid(string value, out Guid uuid)
    {
        return Guid.TryParse(value, out uuid);
    }

    /// <summary>
    /// 成功响应
    /// </summary>
    private static IResult Ok(object? data = null, string message = "")
    {
        return ApiUtil.Ok(data, message);
    }

    /// <summary>
    /// 失败响应
    /// </summary>
    private static IResult Fail(string message, int status = StatusCodes.Status400BadRequest)
    {
        return ApiUtil.Fail(message, status);
    }
}