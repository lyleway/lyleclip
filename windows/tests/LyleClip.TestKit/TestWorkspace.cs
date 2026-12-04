using LyleClip.Core.Storage;

namespace LyleClip.TestKit;

/// <summary>每个测试一个临时目录,以及在里面创建的所有库;测试结束时一并关闭、删除。</summary>
public sealed class TestWorkspace : IDisposable
{
    private readonly List<ClipStore> _stores = [];

    public TestWorkspace()
    {
        Directory = Path.Combine(Path.GetTempPath(), $"lyleclip-tests-{Guid.NewGuid():N}");
        System.IO.Directory.CreateDirectory(Directory);
    }

    public string Directory { get; }

    public string BackupFile => Path.Combine(Directory, "test.lyleclip");

    public string ImagesOf(string name) => Path.Combine(Directory, $"{name}-images");

    /// <summary>内存数据库 + 工作区里的图片目录。</summary>
    public ClipStore Store(string name = "main") => Track(new ClipStore(":memory:", ImagesOf(name)));

    /// <summary>落盘的数据库,用于验证重新打开后的状态。</summary>
    public ClipStore OpenOnDisk(string name = "disk") => Track(new ClipStore(Path.Combine(Directory, $"{name}.sqlite"), ImagesOf(name)));

    public void Dispose()
    {
        foreach (var store in _stores) store.Dispose();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录残留不影响结果
        }
    }

    private ClipStore Track(ClipStore store)
    {
        _stores.Add(store);
        return store;
    }
}
