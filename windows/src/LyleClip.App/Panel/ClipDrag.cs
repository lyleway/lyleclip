using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 把卡片拖出去:面板内部用它在手动列表里排序、拖到顶部标签加入列表;拖到别的应用时交出条目的内容。
/// </summary>
internal static class ClipDrag
{
    /// <summary>面板内部识别拖动来源用的格式,值是条目编号。</summary>
    private const string IdFormat = "LyleClip.ClipId";

    /// <summary>
    /// 只允许复制:资源管理器等目标对文件拖放默认是"移动",
    /// 一次手滑就会把剪贴板里的文件、或我们自己保存的图片搬走。面板内部的排序与加入列表也把它当作放下的信号。
    /// </summary>
    public const DragDropEffects Effects = DragDropEffects.Copy;

    public static long? IdFrom(IDataObject data) =>
        data.GetDataPresent(IdFormat) && data.GetData(IdFormat) is string text && long.TryParse(text, out var id) ? id : null;

    public static void Start(DependencyObject source, PanelViewModel model, ClipItem item)
    {
        var data = new DataObject();
        data.SetData(IdFormat, item.Id.ToString(CultureInfo.InvariantCulture));
        AddContent(data, model, item);
        DragDrop.DoDragDrop(source, data, Effects);
    }

    private static void AddContent(DataObject data, PanelViewModel model, ClipItem item)
    {
        switch (item.Kind)
        {
            case ClipKind.Image:
                if (model.Store.ImagePath(item) is { } image) data.SetFileDropList(FileList(image));
                break;
            case ClipKind.File:
                var existing = CardText.FilePaths(item.Preview).Where(path => File.Exists(path) || Directory.Exists(path)).ToArray();
                if (existing.Length > 0) data.SetFileDropList(FileList(existing));
                break;
            default:
                data.SetText(model.Store.FullContent(item.Id) ?? item.Preview, TextDataFormat.UnicodeText);
                break;
        }
    }

    private static StringCollection FileList(params string[] paths)
    {
        var list = new StringCollection();
        list.AddRange(paths);
        return list;
    }
}
