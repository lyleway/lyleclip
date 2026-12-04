using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Presentation;

// 性能用例以进程的 CPU 时间为准,并行执行的其他用例会掺进来,所以整个测试集串行运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace LyleClip.Presentation.Tests;

/// <summary>一次粘贴(或拷贝)动作:按顺序传给宿主的条目预览(逗号连接)与粘贴方式。</summary>
public sealed record PastedBatch(string Previews, PasteMode Mode)
{
    public static PastedBatch Of(PasteMode mode, params string[] previews) => new(string.Join(",", previews), mode);
}

/// <summary>
/// 内存库里按顺序存入 <c>texts</c>(越靠后越新),列表因此按相反顺序展示。粘贴与关闭动作记录在这里。
/// 模型要求延后执行的刷新排在 <see cref="Posted"/> 里,由测试决定何时执行。
/// </summary>
internal sealed class PanelHarness : IDisposable
{
    private readonly TestWorkspace _space = new();

    private PanelHarness(int bulkCount, string[] texts)
    {
        Store = _space.Store();
        var batch = bulkCount > 0 ? Enumerable.Range(0, bulkCount).Select(index => $"item {index}").ToArray() : texts;
        Store.Batch(() =>
        {
            foreach (var (text, offset) in batch.Select((text, offset) => (text, offset))) Store.Save(Make.Draft(text, date: Samples.At(offset)));
        });
        Settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
        Model = new PanelViewModel(Store, Settings, Posted.Enqueue);
        Model.Actions.Paste = (items, mode) => Pasted.Add(new PastedBatch(Join(items), mode));
        Model.Actions.Copy = (items, mode) =>
        {
            Copied.Add(new PastedBatch(Join(items), mode));
            return CopySucceeds;
        };
        Model.Actions.Dismiss = () => DismissCount++;
    }

    public ClipStore Store { get; }

    public SettingsStore Settings { get; }

    public PanelViewModel Model { get; }

    public Queue<Action> Posted { get; } = new();

    public List<PastedBatch> Pasted { get; } = [];

    public List<PastedBatch> Copied { get; } = [];

    public int DismissCount { get; private set; }

    /// <summary>模拟剪贴板写入失败(条目已被删除、图片文件丢失等)。</summary>
    public bool CopySucceeds { get; set; } = true;

    public IReadOnlyList<string> Previews => [.. Model.Items.Select(item => item.Preview)];

    /// <summary>当前选中项的预览,按列表顺序。</summary>
    public IReadOnlyList<string> SelectedPreviews => [.. Model.SelectedItems.Select(item => item.Preview)];

    public static PanelHarness Create(params string[] texts) => new(0, texts);

    public static PanelHarness Bulk(int count) => new(count, []);

    public ClipItem Item(string preview) => Model.Items.Single(item => item.Preview == preview);

    public void SetListStyle(ListStyle style) => Settings.Update(settings => settings with { ListStyle = style });

    public void RunPosted()
    {
        while (Posted.TryDequeue(out var action)) action();
    }

    public void Dispose()
    {
        Model.Dispose();
        _space.Dispose();
    }

    private static string Join(IReadOnlyList<ClipItem> items) => string.Join(",", items.Select(item => item.Preview));
}
