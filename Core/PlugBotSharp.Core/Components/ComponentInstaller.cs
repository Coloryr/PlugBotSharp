using System.IO.Compression;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.Core.Configs;
using PlugBotSharp.Core.Nuget;

namespace PlugBotSharp.Core.Components;

/// <summary>
/// 覆盖安装时被卸载、需要重新加载的依赖组件
/// </summary>
/// <param name="Id">组件 id</param>
/// <param name="Enabled">覆盖前是否启用</param>
internal sealed record DependentComponent(string Id, bool Enabled);

/// <summary>
/// 组件安装与删除，安装包为包含 Meta.json 和 dll 的 zip
/// </summary>
internal static class ComponentInstaller
{
    /// <summary>
    /// 组件清单文件名
    /// </summary>
    private const string ManifestName = "Meta.json";

    /// <summary>
    /// 从 zip 流安装组件，已存在时直接失败
    /// </summary>
    public static bool TryInstallZip(Stream stream, out MetaObj? meta, out string error)
    {
        return TryInstallZip(stream, false, out meta, out error, out _, out _);
    }

    /// <summary>
    /// 从 zip 流安装组件，安装完成后不会自动加载
    /// </summary>
    public static bool TryInstallZip(Stream stream, bool overwrite, out MetaObj? meta, out string error, out bool exists)
    {
        return TryInstallZip(stream, overwrite, out meta, out error, out exists, out _);
    }

    /// <summary>
    /// 从 zip 流安装组件，安装完成后不会自动加载
    /// </summary>
    /// <param name="stream">zip 内容</param>
    /// <param name="overwrite">组件已存在时是否覆盖</param>
    /// <param name="meta">安装后的组件元数据</param>
    /// <param name="error">失败原因</param>
    /// <param name="exists">组件已存在且没有覆盖</param>
    /// <param name="restart">覆盖后被卸载、需要重新加载的依赖组件</param>
    /// <returns>是否安装成功</returns>
    public static bool TryInstallZip(Stream stream, bool overwrite, out MetaObj? meta, out string error, out bool exists,
        out List<DependentComponent> restart)
    {
        meta = null;
        error = "";
        exists = false;
        restart = [];

        var zipFile = Path.Combine(Path.GetTempPath(), "pbs-" + Guid.NewGuid().ToString("N") + ".zip");

        try
        {
            using (var file = File.Create(zipFile))
            {
                stream.CopyTo(file);
            }

            using var archive = ZipFile.OpenRead(zipFile);

            var entry = FindManifest(archive);

            if (entry is null)
            {
                error = BotLang.GetLang(BotLangKey.ComponentInstallNoManifest);
                return false;
            }

            meta = ReadManifest(entry);

            if (meta is null)
            {
                error = BotLang.GetLang(BotLangKey.ComponentManifestInvalid, Path.GetFileName(entry.FullName), entry.FullName);
                return false;
            }

            if (!IsValidId(meta.Id))
            {
                error = BotLang.GetLang(BotLangKey.ComponentIdInvalid, meta.Id ?? "");
                return false;
            }

            return Install(meta, overwrite, staging =>
            {
                var prefix = GetPrefix(entry.FullName);

                foreach (var item in archive.Entries)
                {
                    if (item.FullName.EndsWith('/'))
                    {
                        continue;
                    }

                    if (!item.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var relative = item.FullName[prefix.Length..].Replace('\\', '/');

                    if (relative.Length == 0)
                    {
                        continue;
                    }

                    ExtractEntry(item, staging, relative);
                }
            }, out error, out exists, out restart);
        }
        catch (Exception e)
        {
            error = e.Message;
            BotManager.Logger.Error(e, BotLang.GetLang(BotLangKey.ComponentInstallFail, "-", e.Message));
            return false;
        }
        finally
        {
            TryDeleteFile(zipFile);
        }
    }

    /// <summary>
    /// 从本地目录安装组件，已存在时直接失败
    /// </summary>
    public static bool TryInstallFolder(string source, out MetaObj? meta, out string error)
    {
        return TryInstallFolder(source, false, out meta, out error, out _, out _);
    }

    /// <summary>
    /// 从本地目录安装组件，目录内需要有 Meta.json
    /// </summary>
    public static bool TryInstallFolder(string source, bool overwrite, out MetaObj? meta, out string error, out bool exists)
    {
        return TryInstallFolder(source, overwrite, out meta, out error, out exists, out _);
    }

    /// <summary>
    /// 从本地目录安装组件，目录内需要有 Meta.json
    /// </summary>
    /// <param name="source">源目录</param>
    /// <param name="overwrite">组件已存在时是否覆盖</param>
    /// <param name="meta">安装后的组件元数据</param>
    /// <param name="error">失败原因</param>
    /// <param name="exists">组件已存在且没有覆盖</param>
    /// <param name="restart">覆盖后被卸载、需要重新加载的依赖组件</param>
    /// <returns>是否安装成功</returns>
    public static bool TryInstallFolder(string source, bool overwrite, out MetaObj? meta, out string error, out bool exists,
        out List<DependentComponent> restart)
    {
        meta = null;
        error = "";
        exists = false;
        restart = [];

        if (!Directory.Exists(source))
        {
            error = BotLang.GetLang(BotLangKey.ComponentDirMissing, source);
            return false;
        }

        var manifest = FindManifest(source);

        if (manifest is null)
        {
            error = BotLang.GetLang(BotLangKey.ComponentInstallNoManifest);
            return false;
        }

        meta = ComponentLoader.TryReadMeta(source);

        if (meta is null)
        {
            error = BotLang.GetLang(BotLangKey.ComponentManifestInvalid, Path.GetFileName(manifest), manifest);
            return false;
        }

        if (!IsValidId(meta.Id))
        {
            error = BotLang.GetLang(BotLangKey.ComponentIdInvalid, meta.Id ?? "");
            return false;
        }

        return Install(meta, overwrite, staging => CopyFolder(source, staging), out error, out exists, out restart);
    }

    /// <summary>
    /// 删除组件目录，删除前需要保证组件已经卸载
    /// </summary>
    /// <param name="id">组件 id</param>
    /// <param name="error">失败原因</param>
    /// <returns>是否删除成功</returns>
    public static bool TryDelete(string id, out string error)
    {
        error = "";

        if (!IsValidId(id))
        {
            error = BotLang.GetLang(BotLangKey.ComponentIdInvalid, id ?? "");
            return false;
        }

        if (ComponentManager.IsLoaded(id))
        {
            error = BotLang.GetLang(BotLangKey.ComponentInstallInUse, id);
            return false;
        }

        var folder = Path.Combine(BotManager.ComponentsPath, id);

        if (!Directory.Exists(folder))
        {
            error = BotLang.GetLang(BotLangKey.ComponentNotFound, id);
            return false;
        }

        try
        {
            Directory.Delete(folder, true);
        }
        catch (Exception e)
        {
            error = BotLang.GetLang(BotLangKey.ComponentDeleteFail, id, e.Message);
            BotManager.Logger.Error(e, error);
            return false;
        }

        StateManager.RemoveComponentState(id);
        BotManager.Logger.Info(BotLang.GetLang(BotLangKey.ComponentDeleteSuccess, id));

        return true;
    }

    /// <summary>
    /// 把组件内容放到 Components/{id}，先写到临时目录再整体替换
    /// </summary>
    /// <param name="meta">组件元数据</param>
    /// <param name="overwrite">已存在时是否覆盖</param>
    /// <param name="write">把内容写进临时目录</param>
    /// <param name="error">失败原因</param>
    /// <param name="exists">是否因为已存在而没安装</param>
    /// <param name="restart">覆盖后被卸载、需要重新加载的依赖组件</param>
    private static bool Install(MetaObj meta, bool overwrite, Action<string> write, out string error, out bool exists,
        out List<DependentComponent> restart)
    {
        error = "";
        exists = false;
        restart = [];

        var id = meta.Id;
        var target = Path.Combine(BotManager.ComponentsPath, id);
        var staging = Path.Combine(BotManager.ComponentsPath, ".staging-" + Guid.NewGuid().ToString("N"));

        // 缺前置组件时直接拒绝，不要先卸载再失败
        if (!CheckDependencies(meta, out error))
        {
            return false;
        }

        if (ComponentManager.IsLoaded(id))
        {
            // 没确认覆盖时交给面板询问，确认后这里会自动卸载
            if (!overwrite)
            {
                exists = true;
                error = BotLang.GetLang(BotLangKey.ComponentInstallRunning, id);

                return false;
            }

            // 先记下依赖它的组件，卸载后由宿主按顺序重新加载
            restart = ComponentManager.GetLoadedDependents(id)
                .Select(x => new DependentComponent(x, StateManager.IsComponentEnabled(x)))
                .ToList();

            if (!ComponentManager.UnloadComponent(id))
            {
                error = BotLang.GetLang(BotLangKey.ComponentInstallUnloadFail, id);
                restart = [];

                return false;
            }
        }

        // 已安装但没有要求覆盖：交给面板询问
        if (Directory.Exists(target) && !overwrite)
        {
            exists = true;
            error = BotLang.GetLang(BotLangKey.ComponentInstallExists, id);

            return false;
        }

        try
        {
            Directory.CreateDirectory(staging);
            write(staging);

            // 清单声明的 dll 必须都在
            foreach (var dll in meta.Dlls ?? [])
            {
                var path = Path.Combine(staging, dll);

                if (!File.Exists(path))
                {
                    error = BotLang.GetLang(BotLangKey.ComponentDllMissing, path);
                    return false;
                }
            }

            // 先整体改名备份，避免删到一半遇到被占用的 dll 留下半个组件
            string? backup = null;

            if (Directory.Exists(target))
            {
                backup = Path.Combine(BotManager.ComponentsPath,
                    ".replace-" + id + "-" + Guid.NewGuid().ToString("N"));

                try
                {
                    Directory.Move(target, backup);
                }
                catch (Exception e)
                {
                    error = BotLang.GetLang(BotLangKey.ComponentInstallLocked, id);
                    BotManager.Logger.Error(e, error);

                    return false;
                }
            }

            try
            {
                Directory.Move(staging, target);
            }
            catch
            {
                // 新目录没放进去，把旧组件挪回来
                if (backup is not null && Directory.Exists(backup))
                {
                    TryDeleteFolder(target);

                    try
                    {
                        Directory.Move(backup, target);
                    }
                    catch
                    {
                        // 恢复失败时旧内容还在 .replace-*，下次启动不加载
                    }
                }

                throw;
            }

            if (backup is not null)
            {
                TryDeleteFolder(backup);
            }
        }
        catch (Exception e)
        {
            error = BotLang.GetLang(BotLangKey.ComponentInstallFail, id, e.Message);
            BotManager.Logger.Error(e, error);
            return false;
        }
        finally
        {
            TryDeleteFolder(staging);
        }

        BotManager.Logger.Info(BotLang.GetLang(BotLangKey.ComponentInstallSuccess, id));

        return true;
    }

    /// <summary>
    /// 检查组件依赖：只查组件依赖，NuGet 依赖安装后再补
    /// </summary>
    /// <param name="meta">待安装组件的清单</param>
    /// <param name="error">失败原因</param>
    private static bool CheckDependencies(MetaObj meta, out string error)
    {
        error = "";

        var installed = new Dictionary<string, MetaObj>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in ComponentManager.ListAll())
        {
            if (string.Equals(item.Meta.Id, meta.Id, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            installed.TryAdd(item.Meta.Id, item.Meta);
        }

        foreach (var dep in meta.Deps ?? [])
        {
            if (dep.Type != DepType.Component)
            {
                continue;
            }

            if (!installed.TryGetValue(dep.Id, out var target))
            {
                error = BotLang.GetLang(BotLangKey.ComponentInstallDepMissing, meta.Id, dep.Id);

                return false;
            }

            if (!VersionUtil.Satisfies(target.Version, dep.Version))
            {
                error = BotLang.GetLang(BotLangKey.ComponentInstallDepVersion, meta.Id, dep.Id, dep.Version, target.Version);

                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 找到压缩包里的清单，取层级最浅的一个
    /// </summary>
    private static ZipArchiveEntry? FindManifest(ZipArchive archive)
    {
        ZipArchiveEntry? result = null;
        var depth = int.MaxValue;

        foreach (var entry in archive.Entries)
        {
            if (!string.Equals(Path.GetFileName(entry.FullName), ManifestName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var current = entry.FullName.Count(c => c == '/');

            if (current < depth)
            {
                depth = current;
                result = entry;
            }
        }

        return result;
    }

    /// <summary>
    /// 找到目录里的清单文件
    /// </summary>
    private static string? FindManifest(string folder)
    {
        var path = Path.Combine(folder, ManifestName);

        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// 读取压缩包里的清单
    /// </summary>
    private static MetaObj? ReadManifest(ZipArchiveEntry entry)
    {
        try
        {
            using var stream = entry.Open();
            using var reader = new StreamReader(stream);

            return JsonUtils.ToObj(reader.ReadToEnd(), SourceGenerationContext.Default.MetaObj);
        }
        catch (Exception e)
        {
            BotManager.Logger.Error(e, BotLang.GetLang(BotLangKey.ComponentManifestInvalid, entry.FullName, entry.FullName));
            return null;
        }
    }

    /// <summary>
    /// 清单所在的目录前缀，例如 pkg/Meta.json 返回 pkg/
    /// </summary>
    private static string GetPrefix(string fullName)
    {
        var index = fullName.LastIndexOf('/');

        return index < 0 ? "" : fullName[..(index + 1)];
    }

    /// <summary>
    /// 解压单个文件，阻止路径越界
    /// </summary>
    private static void ExtractEntry(ZipArchiveEntry entry, string target, string relative)
    {
        var path = Path.GetFullPath(Path.Combine(target, relative));

        if (!IsInside(target, path))
        {
            throw new InvalidOperationException(BotLang.GetLang(BotLangKey.ComponentPathInvalid, entry.FullName));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var input = entry.Open();
        using var output = File.Create(path);
        input.CopyTo(output);
    }

    /// <summary>
    /// 复制目录到临时目录
    /// </summary>
    private static void CopyFolder(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var path = Path.GetFullPath(Path.Combine(target, relative));

            if (!IsInside(target, path))
            {
                throw new InvalidOperationException(BotLang.GetLang(BotLangKey.ComponentPathInvalid, file));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path, true);
        }
    }

    /// <summary>
    /// 判断路径是否在目录内
    /// </summary>
    private static bool IsInside(string folder, string path)
    {
        var root = Path.GetFullPath(folder);

        if (!root.EndsWith(Path.DirectorySeparatorChar))
        {
            root += Path.DirectorySeparatorChar;
        }

        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 组件 id 同时用作目录名，需要校验
    /// </summary>
    private static bool IsValidId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        if (id is "." or "..")
        {
            return false;
        }

        return id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && !id.Contains('/')
            && !id.Contains('\\');
    }

    /// <summary>
    /// 删除目录，忽略异常
    /// </summary>
    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
        catch
        {
            // 临时目录清理失败不影响安装结果
        }
    }

    /// <summary>
    /// 删除文件，忽略异常
    /// </summary>
    private static void TryDeleteFile(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
        catch
        {
            // 临时文件清理失败不影响安装结果
        }
    }
}
