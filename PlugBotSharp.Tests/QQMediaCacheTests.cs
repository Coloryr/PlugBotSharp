using PlugBotSharp.QQProxy;

namespace PlugBotSharp.Tests;

/// <summary>
/// 素材图缓存：落盘、按 MD5 复用、按数量清理
/// </summary>
public class QQMediaCacheTests : ComponentTestBase
{
    [Fact]
    public void Cached_image_survives_a_restart()
    {
        var folder = Path.Combine(Root, "media-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        var cache = new MediaCache(folder);

        cache.Set(new MediaItemObj
        {
            Md5 = "abc",
            Url = "qqbot-media://image/v1/abc",
            ImageId = "img-1",
            At = 1700000000
        });

        var reloaded = new MediaCache(folder);

        Assert.True(reloaded.TryGet("abc", out var item));
        Assert.Equal("qqbot-media://image/v1/abc", item.Url);
        Assert.Equal("img-1", item.ImageId);
        Assert.Equal(1, reloaded.Count);
    }

    [Fact]
    public void Unknown_image_is_a_miss()
    {
        var folder = Path.Combine(Root, "media-" + Guid.NewGuid().ToString("N"));

        var cache = new MediaCache(folder);

        Assert.False(cache.TryGet("nope", out _));
    }

    [Fact]
    public void Same_md5_is_stored_once_and_removable()
    {
        var folder = Path.Combine(Root, "media-" + Guid.NewGuid().ToString("N"));

        var cache = new MediaCache(folder);

        cache.Set(new MediaItemObj { Md5 = "abc", Url = "u1", ImageId = "i1", At = 1 });
        cache.Set(new MediaItemObj { Md5 = "abc", Url = "u2", ImageId = "i2", At = 2 });

        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGet("abc", out var item));
        Assert.Equal("u2", item.Url);

        cache.Remove("i2");

        Assert.Equal(0, cache.Count);
        Assert.False(new MediaCache(folder).TryGet("abc", out _));
    }
}
