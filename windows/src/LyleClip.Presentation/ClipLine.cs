namespace LyleClip.Presentation;

/// <summary>
/// 列表的一行:卡片与紧凑样式一行一张,网格样式一行 <c>columns</c> 张。
/// 界面按行虚拟化,所以多列的排布放在这里,而不是让界面去拼接。
/// </summary>
public sealed class ClipLine(IReadOnlyList<ClipRow> cells) : ObservableObject
{
    public IReadOnlyList<ClipRow> Cells { get; private set; } = cells;

    internal void Update(IReadOnlyList<ClipRow> cells)
    {
        if (Cells.SequenceEqual(cells)) return;
        Cells = cells;
        Raise(nameof(Cells));
    }
}
