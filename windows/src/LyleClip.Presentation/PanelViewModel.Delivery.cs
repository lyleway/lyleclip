using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>把条目交给宿主:粘贴到当前应用,或只放进剪贴板。</summary>
public sealed partial class PanelViewModel
{
    /// <summary>粘贴时与默认方式相反的那一种(Shift+Enter)。</summary>
    public PasteMode AlternatePasteMode => Settings.Current.PlainTextByDefault ? PasteMode.Original : PasteMode.PlainText;

    /// <summary>Ctrl+1…9:position 从 1 开始。</summary>
    public void QuickPaste(int position)
    {
        if (position >= 1 && position <= _items.Count) Paste(_items[position - 1]);
    }

    public void PasteSelected(PasteMode? mode = null) => Paste(SelectedItems, mode);

    public void Paste(ClipItem item, PasteMode? mode = null) => Paste([item], mode);

    public void Paste(IReadOnlyList<ClipItem> targets, PasteMode? mode = null)
    {
        if (Delivery(targets, mode) is { } delivery) Actions.Paste(delivery.Items, delivery.Mode);
    }

    /// <summary>Ctrl+C:只放进剪贴板,不向当前应用发送粘贴。</summary>
    public void CopySelected(PasteMode? mode = null) => Copy(SelectedItems, mode);

    /// <summary>返回内容是否真的写进了剪贴板。预览里的拷贝按钮据此告诉用户成没成功。</summary>
    public bool Copy(IReadOnlyList<ClipItem> targets, PasteMode? mode = null) =>
        Delivery(targets, mode) is { } delivery && Actions.Copy(delivery.Items, delivery.Mode);

    /// <summary>
    /// 多条的顺序:手动列表按用户排好的顺序(排序就是为了决定顺序);其余视图按复制的先后(最早的在最前),
    /// 因为列表里最新的在上面,而编号列表和连续引用都应该是 1、2、3 的顺序,而不是倒过来。
    /// </summary>
    private (IReadOnlyList<ClipItem> Items, PasteMode Mode)? Delivery(IReadOnlyList<ClipItem> targets, PasteMode? mode)
    {
        if (targets.Count == 0) return null;
        var defaultMode = Settings.Current.PlainTextByDefault ? PasteMode.PlainText : PasteMode.Original;
        IReadOnlyList<ClipItem> ordered = IsManualListScope ? targets : [.. targets.OrderBy(item => item.Date).ThenBy(item => item.Id)];
        return (ordered, mode ?? defaultMode);
    }
}
