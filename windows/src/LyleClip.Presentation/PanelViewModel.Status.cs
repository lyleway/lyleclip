namespace LyleClip.Presentation;

/// <summary>页脚中间显示的内容。</summary>
public enum FooterStatus
{
    /// <summary>条目总数。</summary>
    Count,

    /// <summary>多选时选中的数量。</summary>
    Selection,

    /// <summary>刚删除过条目:显示数量,并给出"撤销"。</summary>
    Deleted,
}

public sealed partial class PanelViewModel
{
    /// <summary>刚删除过条目时给出"撤销";多选时显示选中数量;其余时候显示条目总数。</summary>
    public FooterStatus Footer =>
        _lastDeletedCount > 0 ? FooterStatus.Deleted : _selection.IsMultiple ? FooterStatus.Selection : FooterStatus.Count;

    public string StatusText => Footer switch
    {
        FooterStatus.Deleted => UiText.Deleted(_lastDeletedCount),
        FooterStatus.Selection => UiText.Selected(_selection.Count),
        _ => UiText.Items(_itemCount),
    };

    /// <summary>页脚状态依赖删除计数、选中数量与条目总数,三者任一变化都要通知。</summary>
    private void NotifyStatusChanged()
    {
        Raise(nameof(Footer));
        Raise(nameof(StatusText));
    }
}
