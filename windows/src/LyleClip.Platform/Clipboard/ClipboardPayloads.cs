using LyleClip.Core.Clips;
using LyleClip.Core.Storage;

namespace LyleClip.Platform.Clipboard;

/// <summary>把历史条目整理成剪贴板内容。</summary>
internal static class ClipboardPayloads
{
    /// <summary>
    /// 单条时 <paramref name="mode"/> 决定是否带来源格式;多条时文本合并成一段(<paramref name="mode"/> 决定符号)。
    /// 一张图片且没有文件时写成图片格式;带着文件、或有多张图片时,图片并入文件列表:
    /// 剪贴板上只能有一张图片,而文件列表能让接收方拿到全部。
    /// 所有内容读取成功后才返回,读取失败不会碰用户当前的剪贴板。
    /// </summary>
    public static ClipboardPayload Build(ClipStore store, IReadOnlyList<ClipItem> items, PasteMode mode)
    {
        List<string> texts = [];
        List<string> files = [];
        List<string> images = [];
        RichClipboardData? rich = null;

        foreach (var item in items)
        {
            switch (item.Kind)
            {
                case ClipKind.Image:
                    images.Add(store.ImagePath(item) ?? throw new ContentUnavailableException(item.Id));
                    break;
                case ClipKind.File:
                    files.AddRange((store.FullContent(item.Id) ?? throw new ContentUnavailableException(item.Id)).Split('\n', StringSplitOptions.RemoveEmptyEntries));
                    break;
                default:
                    texts.Add(store.FullContent(item.Id) ?? throw new ContentUnavailableException(item.Id));
                    if (items.Count == 1 && mode.Style == PasteStyle.Original) rich = store.RichData(item.Id);
                    break;
            }
        }

        var payload = new ClipboardPayload
        {
            Text = texts.Count == 0 ? null : ClipTextJoiner.Join(texts, mode),
            Rtf = rich?.Rtf,
            Html = rich?.Html,
        };
        if (images.Count == 1 && files.Count == 0) return ImageFormats(payload, images[0], items);
        return payload with { Files = [.. files, .. images] };
    }

    private static ClipboardPayload ImageFormats(ClipboardPayload payload, string path, IReadOnlyList<ClipItem> items)
    {
        byte[] encoded;
        try
        {
            encoded = File.ReadAllBytes(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ContentUnavailableException(items.First(item => item.Kind == ClipKind.Image).Id);
        }
        var png = ClipboardImages.ToPng(encoded) ?? throw new ContentUnavailableException(items.First(item => item.Kind == ClipKind.Image).Id);
        return payload with { Png = png, DibV5 = ClipboardImages.ToDibV5(png) };
    }
}
