using System.Windows.Media.Imaging;

namespace LyleClip.App.Imaging;

/// <summary>
/// 图片卡片的缩略图缓存。列表滚动时每张卡片都会来取:命中直接返回,未命中在后台解码,界面不会因首次加载大图而卡顿。
/// 只在界面线程使用;容量有限,最久没用的先丢弃,缩略图常驻内存的总量因此有上限。
/// </summary>
internal sealed class ThumbnailCache
{
    private const int Capacity = 40;

    private readonly Dictionary<string, LinkedListNode<(string Path, BitmapSource Image)>> _index = [];
    private readonly LinkedList<(string Path, BitmapSource Image)> _recent = new();

    /// <summary>同一张图同时被多张卡片请求时只解码一次。</summary>
    private readonly Dictionary<string, Task<BitmapSource?>> _loading = [];

    public BitmapSource? TryGet(string path)
    {
        if (!_index.TryGetValue(path, out var node)) return null;
        _recent.Remove(node);
        _recent.AddFirst(node);
        return node.Value.Image;
    }

    public async Task<BitmapSource?> LoadAsync(string path, int maxPixelSize)
    {
        if (TryGet(path) is { } cached) return cached;
        if (!_loading.TryGetValue(path, out var decoding))
        {
            decoding = Task.Run(() => Decode.Frozen(path, maxPixelSize));
            _loading[path] = decoding;
        }
        var image = await decoding;
        _loading.Remove(path);
        if (image is not null) Add(path, image);
        return image;
    }

    private void Add(string path, BitmapSource image)
    {
        if (_index.ContainsKey(path)) return;
        _index[path] = _recent.AddFirst((path, image));
        if (_recent.Count <= Capacity) return;
        _index.Remove(_recent.Last!.Value.Path);
        _recent.RemoveLast();
    }
}
