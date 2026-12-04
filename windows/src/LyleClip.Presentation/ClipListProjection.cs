using System.Collections.ObjectModel;
using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>
/// 把一批条目投影成界面要显示的行。行对象按条目 id 复用,行的集合按位置原地更新:
/// 刷新时只有真正变了的行会通知界面,滚动位置与已生成的卡片都得以保留。
/// </summary>
internal sealed class ClipListProjection
{
    private const int ShortcutCount = 9;

    private readonly ObservableCollection<ClipLine> _lines = [];
    private Dictionary<long, ClipRow> _rows = [];

    public ClipListProjection() => Lines = new ReadOnlyObservableCollection<ClipLine>(_lines);

    public ReadOnlyObservableCollection<ClipLine> Lines { get; }

    public ClipRow? Find(long id) => _rows.GetValueOrDefault(id);

    public void Update(IReadOnlyList<ClipItem> items, int columns, ClipSelection selection)
    {
        var rows = new List<ClipRow>(items.Count);
        var byId = new Dictionary<long, ClipRow>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var row = _rows.GetValueOrDefault(item.Id) ?? new ClipRow(item);
            row.Item = item;
            row.Shortcut = index < ShortcutCount ? index + 1 : null;
            row.IsSelected = selection.Contains(item.Id);
            rows.Add(row);
            byId[item.Id] = row;
        }
        _rows = byId;
        Arrange(rows, columns);
    }

    /// <summary>只刷新选中状态,不动行的构成。</summary>
    public void RefreshSelection(ClipSelection selection)
    {
        foreach (var (id, row) in _rows) row.IsSelected = selection.Contains(id);
    }

    private void Arrange(List<ClipRow> rows, int columns)
    {
        var lineCount = (rows.Count + columns - 1) / columns;
        for (var line = 0; line < lineCount; line++)
        {
            var start = line * columns;
            var cells = rows.GetRange(start, Math.Min(columns, rows.Count - start));
            if (line < _lines.Count) _lines[line].Update(cells);
            else _lines.Add(new ClipLine(cells));
        }
        while (_lines.Count > lineCount) _lines.RemoveAt(_lines.Count - 1);
    }
}
