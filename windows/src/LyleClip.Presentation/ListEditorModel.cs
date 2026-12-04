using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>新建或编辑手动列表:名称与颜色。名称去掉首尾空白后不能为空。</summary>
public class ListEditorModel(string name, ListColor color) : ObservableObject
{
    private string _name = name;
    private ListColor _color = color;

    public static IReadOnlyList<ListColor> Colors => ListColorNames.All;

    public string Name
    {
        get => _name;
        set
        {
            if (!Set(ref _name, value)) return;
            Raise(nameof(CanSave));
        }
    }

    public ListColor Color
    {
        get => _color;
        set => Set(ref _color, value);
    }

    /// <summary>保存时使用的名称。</summary>
    public string TrimmedName => _name.Trim();

    public bool CanSave => TrimmedName.Length > 0;
}
