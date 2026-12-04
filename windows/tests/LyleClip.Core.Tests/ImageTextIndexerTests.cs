using LyleClip.Core.Capture;
using LyleClip.Core.Storage;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Core.Tests;

public sealed class ImageTextIndexerTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    /// <summary>按文件内容(Make.ImageDraft 把 tag 写成了图片字节)返回识别结果;值为 null 的 tag 表示识别失败。</summary>
    private static Func<string, Task<string?>> Recognizer(Dictionary<string, string?> results, List<string>? seen = null) =>
        async path =>
        {
            await Task.Yield();
            var tag = File.ReadAllText(path);
            seen?.Add(tag);
            return results[tag];
        };

    [Fact]
    public async Task EveryPendingImageGetsItsRecognizedTextAndNewestIsRecognizedFirst()
    {
        var store = _space.Store();
        var oldest = store.Save(Make.ImageDraft("oldest", Base));
        var newest = store.Save(Make.ImageDraft("newest", At(10)));
        List<string> order = [];
        var indexer = new ImageTextIndexer(store, Recognizer(new() { ["oldest"] = "alpha receipt", ["newest"] = "beta invoice" }, order));

        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Equal(["newest", "oldest"], order);
        Assert.Equal([newest], Search(store, "invoice"));
        Assert.Equal([oldest], Search(store, "receipt"));
        Assert.Empty(store.ImagesAwaitingRecognition(10));
    }

    [Fact]
    public async Task AFailingImageDoesNotBlockTheOnesBehindIt()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("broken", At(10)));
        var fine = store.Save(Make.ImageDraft("fine", Base));
        var indexer = new ImageTextIndexer(store, Recognizer(new() { ["broken"] = null, ["fine"] = "readable words" }));

        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Equal([fine], Search(store, "readable"));
        Assert.Equal(["broken"], store.ImagesAwaitingRecognition(10).Select(image => File.ReadAllText(image.Path)));
    }

    [Fact]
    public async Task AnImageWithoutTextIsRecordedSoItIsNotRecognizedAgain()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("landscape"));
        List<string> seen = [];
        var indexer = new ImageTextIndexer(store, Recognizer(new() { ["landscape"] = "" }, seen));

        indexer.Start();
        await indexer.WaitUntilIdleAsync();
        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Equal(["landscape"], seen);
    }

    [Fact]
    public async Task ImagesCapturedWhileRunningAreHandledByTheSameRun()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("first", Base));
        var late = Guid.NewGuid().ToString("N");
        ImageTextIndexer? indexer = null;
        indexer = new ImageTextIndexer(store, async path =>
        {
            await Task.Yield();
            var tag = File.ReadAllText(path);
            if (tag == "first")
            {
                store.Save(Make.ImageDraft(late, At(5)));
                indexer!.Start();
            }
            return $"text of {tag}";
        });

        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Empty(store.ImagesAwaitingRecognition(10));
    }

    [Fact]
    public async Task AnIndexerThatFinishedCanBeStartedAgainForNewImages()
    {
        var store = _space.Store();
        var indexer = new ImageTextIndexer(store, Recognizer(new() { ["late"] = "found later" }));
        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        var id = store.Save(Make.ImageDraft("late"));
        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Equal([id], Search(store, "found later"));
    }

    [Fact]
    public async Task ARecognizerThatThrowsIsTreatedAsAFailureOfThatImageOnly()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("explodes", At(10)));
        var fine = store.Save(Make.ImageDraft("fine", Base));
        var indexer = new ImageTextIndexer(store, async path =>
        {
            await Task.Yield();
            return File.ReadAllText(path) == "explodes" ? throw new InvalidOperationException("engine crashed") : "survivor text";
        });

        indexer.Start();
        await indexer.WaitUntilIdleAsync();

        Assert.Equal([fine], Search(store, "survivor"));
    }
}
