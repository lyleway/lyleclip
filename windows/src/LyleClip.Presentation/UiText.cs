using System.Globalization;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>
/// 带数量或枚举的界面文字:单复数的选择、占位符的填充都集中在这里。
/// 英文有单复数,中文没有,所以每种单复数在资源里各占一个键,中文两个键写成同样的说法。
/// </summary>
public static class UiText
{
    public static string Items(int count) => count == 1 ? Strings.StatusItemsOne : Format(Strings.StatusItemsOther, count);

    public static string Selected(int count) => Format(Strings.StatusSelected, count);

    public static string Deleted(int count) => count == 1 ? Strings.StatusDeletedOne : Format(Strings.StatusDeletedOther, count);

    public static string Imported(int count) => count == 1 ? Strings.TransferImportedOne : Format(Strings.TransferImportedOther, count);

    public static string Exported(int count) => count == 1 ? Strings.TransferExportedOne : Format(Strings.TransferExportedOther, count);

    public static string Days(int count) => count == 1 ? Strings.StorageOneDay : Format(Strings.StorageDays, count);

    public static string PasteMany(int count) => Format(Strings.ItemPasteMany, count);

    public static string CopyMany(int count) => Format(Strings.ItemCopyMany, count);

    public static string DeleteMany(int count) => Format(Strings.ItemDeleteMany, count);

    public static string PreviewMore(int count) => Format(Strings.PreviewMore, count);

    /// <summary>文件大小的显示:不足 1 KB 精确到字节,之后保留一位小数。进位按 1000,与资源管理器一致。</summary>
    public static string ByteSize(long bytes) => bytes switch
    {
        < 1_000 => Format(Strings.SizeBytes, bytes),
        < 1_000_000 => Format(Strings.SizeKilobytes, bytes / 1_000.0),
        < 1_000_000_000 => Format(Strings.SizeMegabytes, bytes / 1_000_000.0),
        _ => Format(Strings.SizeGigabytes, bytes / 1_000_000_000.0),
    };

    private static string Format(string pattern, double value) => string.Format(CultureInfo.CurrentCulture, pattern, value);

    public static string Format(string pattern, int value) => string.Format(CultureInfo.CurrentCulture, pattern, value);

    public static string Format(string pattern, string value) => string.Format(CultureInfo.CurrentCulture, pattern, value);

    /// <summary>托盘图标的提示文字;有新版本时多一行说明。</summary>
    public static string TrayTooltip(bool paused, string? availableVersion)
    {
        var usage = paused ? Strings.TrayTooltipPaused : Strings.TrayTooltip;
        return availableVersion is null ? usage : $"{usage}\n{Format(Strings.TrayUpdateAvailable, availableVersion)}";
    }

    /// <summary>托盘菜单第一项的标题,点它去看新版本;没有新版本时为 null,菜单里也就没有这一项。</summary>
    public static string? UpdateMenuTitle(string? availableVersion) =>
        availableVersion is null ? null : Format(Strings.TrayOpenUpdate, availableVersion);

    public static string KindName(ClipKind kind) => kind switch
    {
        ClipKind.Text => Strings.KindText,
        ClipKind.Link => Strings.KindLink,
        ClipKind.Code => Strings.KindCode,
        ClipKind.Color => Strings.KindColor,
        ClipKind.Image => Strings.KindImage,
        ClipKind.File => Strings.KindFile,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string PeriodName(DatePeriod period) => period switch
    {
        DatePeriod.Today => Strings.PeriodToday,
        DatePeriod.Yesterday => Strings.PeriodYesterday,
        DatePeriod.Last7Days => Strings.PeriodLast7Days,
        DatePeriod.Last30Days => Strings.PeriodLast30Days,
        _ => throw new ArgumentOutOfRangeException(nameof(period)),
    };

    public static string FieldName(ConditionField field) => field switch
    {
        ConditionField.CreationDate => Strings.ConditionCreationDate,
        ConditionField.SourceApp => Strings.ConditionFromApp,
        ConditionField.ContentType => Strings.ConditionContentType,
        ConditionField.TextContains => Strings.ConditionTextContains,
        ConditionField.FileExtension => Strings.ConditionFileExtension,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    public static string MatchName(SmartMatch match) => match switch
    {
        SmartMatch.All => Strings.MatchAll,
        SmartMatch.Any => Strings.MatchAny,
        _ => throw new ArgumentOutOfRangeException(nameof(match)),
    };

    public static string ColorName(ListColor color) => color switch
    {
        ListColor.Cyan => Strings.ColorCyan,
        ListColor.Blue => Strings.ColorBlue,
        ListColor.Purple => Strings.ColorPurple,
        ListColor.Pink => Strings.ColorPink,
        ListColor.Red => Strings.ColorRed,
        ListColor.Orange => Strings.ColorOrange,
        ListColor.Green => Strings.ColorGreen,
        ListColor.Gray => Strings.ColorGray,
        _ => throw new ArgumentOutOfRangeException(nameof(color)),
    };

    public static string ListStyleName(ListStyle style) => style switch
    {
        ListStyle.Cards => Strings.ListStyleCards,
        ListStyle.Compact => Strings.ListStyleCompact,
        ListStyle.Grid => Strings.ListStyleGrid,
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    public static string HotKeySlotName(HotKeySlot slot) => slot switch
    {
        HotKeySlot.Panel => Strings.ShortcutShowPanel,
        HotKeySlot.Cursor => Strings.ShortcutShowPanelAtCursor,
        HotKeySlot.PasteLatestPlainText => Strings.ShortcutPasteLatestPlain,
        HotKeySlot.Pause => Strings.ShortcutPauseResume,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    public static string ItemActionName(ClipItemAction action) => action switch
    {
        ClipItemAction.OpenLink => Strings.ActionOpenLink,
        ClipItemAction.ShowInFileExplorer => Strings.ActionShowInExplorer,
        ClipItemAction.SaveToFile => Strings.ActionSaveToFile,
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    /// <summary>列表为空时的提示:标题说明原因,提示(如果有)告诉用户下一步能做什么。</summary>
    public static (string Title, string? Hint) EmptyMessage(EmptyListState state) => state switch
    {
        EmptyListState.NothingCopied => (Strings.EmptyNothingCopiedTitle, null),
        EmptyListState.NoResults => (Strings.EmptyNoResultsTitle, null),
        EmptyListState.EmptyList => (Strings.EmptyListTitle, Strings.EmptyListHint),
        EmptyListState.NoMatches => (Strings.EmptySmartListTitle, Strings.EmptySmartListHint),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
