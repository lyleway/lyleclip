using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>卡片右键菜单里按内容类型才出现的单条动作。粘贴、编辑、加入列表、删除对所有类型都适用,不在此列。</summary>
public enum ClipItemAction
{
    OpenLink,
    ShowInFileExplorer,
    SaveToFile,
}

public static class ClipItemActions
{
    public static IReadOnlyList<ClipItemAction> Available(ClipKind kind) => kind switch
    {
        ClipKind.Link => [ClipItemAction.OpenLink],
        ClipKind.File => [ClipItemAction.ShowInFileExplorer],
        ClipKind.Text or ClipKind.Code or ClipKind.Image => [ClipItemAction.SaveToFile],
        ClipKind.Color => [],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
