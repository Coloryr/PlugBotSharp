using PlugBotSharp.Api.Messages;
using PlugBotSharp.Api.Configs;
using PlugBotSharp.QQLib;

namespace PlugBotSharp.QQProxy;

/// <summary>
/// 内嵌图片用的素材图缓存：按图片 MD5 记住 qqbot-media:// 地址，落盘在实例目录的 media.json。
/// 素材图不能发完就删（消息里引用的就是它），所以按数量在这里统一清理。
/// </summary>
internal sealed class MediaCache
{
    /// <summary>
    /// 单机器人最多 100 张，超过这个数就删最旧的，给上传留余量
    /// </summary>
    public const int Keep = 80;

    private readonly string _file;
    private readonly object _lock = new();
    private MediaFileObj _data = new();

    /// <summary>
    /// 创建缓存并读取落盘记录
    /// </summary>
    /// <param name="folder">实例目录</param>
    public MediaCache(string folder)
    {
        _file = Path.Combine(folder, "media.json");

        Directory.CreateDirectory(folder);
        Load();
    }

    /// <summary>
    /// 当前记了多少张
    /// </summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _data.Items.Count;
            }
        }
    }

    /// <summary>
    /// 按 MD5 找已经传过的图
    /// </summary>
    /// <param name="md5">图片 MD5</param>
    /// <param name="item">缓存项</param>
    public bool TryGet(string md5, out MediaItemObj item)
    {
        lock (_lock)
        {
            var found = _data.Items.FirstOrDefault(x => x.Md5 == md5);

            if (found is null)
            {
                item = new MediaItemObj();

                return false;
            }

            item = found;

            return true;
        }
    }

    /// <summary>
    /// 记下新上传的图
    /// </summary>
    /// <param name="item">缓存项</param>
    public void Set(MediaItemObj item)
    {
        lock (_lock)
        {
            _data.Items.RemoveAll(x => x.Md5 == item.Md5);
            _data.Items.Add(item);

            Save();
        }
    }

    /// <summary>
    /// 本地记录超过 Keep 时删最旧的
    /// </summary>
    /// <param name="token">访问凭证</param>
    public async Task PruneAsync(string token)
    {
        List<MediaItemObj> stale;

        lock (_lock)
        {
            if (_data.Items.Count <= Keep)
            {
                return;
            }

            stale = _data.Items.OrderBy(item => item.At).Take(_data.Items.Count - Keep).ToList();
        }

        foreach (var item in stale)
        {
            try
            {
                await QQApi.DeleteMarkdownImageAsync(token, item.ImageId);
            }
            catch (Exception e)
            {
                ProxyInstance.Logger?.Warn(e, ProxyLang.GetLang(ProxyLangKey.MediaDeleteFail,
                    item.ImageId));
            }

            Remove(item.ImageId);
        }
    }

    /// <summary>
    /// 素材库满了：以平台列表为准，删最旧的，并把本地对不上的记录清掉
    /// </summary>
    /// <param name="token">访问凭证</param>
    /// <returns>删掉过返回 true</returns>
    public async Task<bool> PruneRemoteAsync(string token)
    {
        var images = await QQApi.ListMarkdownImagesAsync(token);

        if (images.Count <= Keep)
        {
            return false;
        }

        var removed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var image in images.Take(images.Count - Keep))
        {
            if (string.IsNullOrEmpty(image.ImageId))
            {
                continue;
            }

            try
            {
                await QQApi.DeleteMarkdownImageAsync(token, image.ImageId);
                removed.Add(image.ImageId);
            }
            catch (Exception e)
            {
                ProxyInstance.Logger?.Warn(e, ProxyLang.GetLang(ProxyLangKey.MediaDeleteFail,
                    image.ImageId));
            }
        }

        lock (_lock)
        {
            _data.Items.RemoveAll(item => removed.Contains(item.ImageId));

            Save();
        }

        return removed.Count > 0;
    }

    /// <summary>
    /// 删掉一条本地记录
    /// </summary>
    /// <param name="imageId">图片 id</param>
    public void Remove(string imageId)
    {
        lock (_lock)
        {
            if (_data.Items.RemoveAll(item => item.ImageId == imageId) > 0)
            {
                Save();
            }
        }
    }

    /// <summary>
    /// 读落盘记录，坏了就当空的
    /// </summary>
    private void Load()
    {
        try
        {
            if (!File.Exists(_file))
            {
                return;
            }

            _data = JsonUtils.ToObj(File.ReadAllText(_file), JsonContext.Default.MediaFileObj) ?? new MediaFileObj();
            _data.Items ??= [];
        }
        catch (Exception e)
        {
            ProxyInstance.Logger?.Warn(e, ProxyLang.GetLang(ProxyLangKey.MediaLoadFail));

            _data = new MediaFileObj();
        }
    }

    /// <summary>
    /// 写回磁盘
    /// </summary>
    private void Save()
    {
        try
        {
            File.WriteAllText(_file, JsonUtils.ToString(_data, JsonContext.Default.MediaFileObj));
        }
        catch (Exception e)
        {
            ProxyInstance.Logger?.Warn(e, ProxyLang.GetLang(ProxyLangKey.MediaSaveFail));
        }
    }
}

/// <summary>
/// media.json 的结构
/// </summary>
public record MediaFileObj
{
    /// <summary>
    /// 缓存的图
    /// </summary>
    public List<MediaItemObj> Items { get; set; } = [];
}

/// <summary>
/// 一张素材图
/// </summary>
public record MediaItemObj
{
    /// <summary>
    /// 图片 MD5
    /// </summary>
    public string Md5 { get; set; } = "";
    /// <summary>
    /// Markdown 引用地址
    /// </summary>
    public string Url { get; set; } = "";
    /// <summary>
    /// 图片 id，删除时用
    /// </summary>
    public string ImageId { get; set; } = "";
    /// <summary>
    /// 上传时间（Unix 秒）
    /// </summary>
    public long At { get; set; }
}
