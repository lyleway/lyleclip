using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>
/// 列表里的一张卡片。同一条剪贴在刷新前后始终是同一个对象,界面里已经生成的卡片因此能原地更新,而不必整张重建。
/// </summary>
public sealed class ClipRow(ClipItem item) : ObservableObject
{
    private ClipItem _item = item;
    private int? _shortcut;
    private bool _isSelected;

    public long Id { get; } = item.Id;

    public ClipItem Item
    {
        get => _item;
        internal set => Set(ref _item, value);
    }

    /// <summary>1…9 时卡片上提示 Ctrl+N 可直接粘贴它;更靠后的条目没有快捷键。</summary>
    public int? Shortcut
    {
        get => _shortcut;
        internal set => Set(ref _shortcut, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        internal set => Set(ref _isSelected, value);
    }
}
