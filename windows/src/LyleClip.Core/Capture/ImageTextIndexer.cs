using LyleClip.Core.Storage;

namespace LyleClip.Core.Capture;

/// <summary>
/// 在后台给图片补齐文字识别结果,让截图可以按图中文字搜到。
/// 识别逐张串行执行,结果回到调用方所在的线程写库:<see cref="ClipStore"/> 只允许在界面线程使用。
/// </summary>
/// <param name="recognize">返回识别出的文字;图里没有文字返回空串,识别失败返回 null。</param>
public sealed class ImageTextIndexer(ClipStore store, Func<string, Task<string?>> recognize)
{
    /// <summary>
    /// 本次运行中识别失败的图片。不跳过它们的话,同一批失败的图片会被反复取出,永远轮不到排在后面的。
    /// </summary>
    private readonly HashSet<long> _failed = [];

    private bool _isRunning;
    private Task _running = Task.CompletedTask;

    /// <summary>启动时与每次采到新图片后调用。已有任务在跑时直接返回:它会把新图片一并处理。</summary>
    public void Start()
    {
        if (_isRunning) return;
        _isRunning = true;
        _running = DrainAsync();
    }

    /// <summary>等当前队列处理完。</summary>
    public Task WaitUntilIdleAsync() => _running;

    private async Task DrainAsync()
    {
        // 检查队列为空与清除运行标记之间没有挂起点,Start 不会插在两者之间而漏掉新图片
        try
        {
            while (true)
            {
                var next = store.ImagesAwaitingRecognition(_failed.Count + 1).FirstOrDefault(image => !_failed.Contains(image.Id));
                if (next is null) return;
                if (await RecognizeAsync(next) is { } text && Save(text, next.Id)) continue;
                _failed.Add(next.Id);
            }
        }
        finally
        {
            _isRunning = false;
        }
    }

    private async Task<string?> RecognizeAsync(PendingImage image)
    {
        try
        {
            return await recognize(image.Path);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // 识别由系统组件完成,它的失败方式不可穷举:一张图出错不能中断整个队列
            Log.Error("Recognizing an image failed", error);
            return null;
        }
    }

    private bool Save(string text, long id)
    {
        try
        {
            store.SetRecognizedText(text, id);
            return true;
        }
        catch (Exception error) when (error is SqlException)
        {
            Log.Error("Saving recognized text failed", error);
            return false;
        }
    }
}
