namespace LyleClip.Core.Storage;

/// <summary>还没做过文字识别的图片。</summary>
public sealed record PendingImage(long Id, string Path);

/// <summary>图片文字识别(OCR)结果的存取:识别出的文字并入搜索列,让截图可以按图中文字搜到。</summary>
public sealed partial class ClipStore
{
    /// <summary>还没识别过的图片,最新的优先(用户最可能马上搜到的是刚复制的)。</summary>
    public IReadOnlyList<PendingImage> ImagesAwaitingRecognition(int limit) => Db.Query(
        "SELECT id, image_file FROM clips WHERE kind = 'image' AND ocr_text IS NULL AND image_file IS NOT NULL ORDER BY date DESC, id DESC LIMIT ?",
        [SqlValue.Integer(limit)],
        row => (Id: row.Integer(0), File: row.Text(1) ?? ""))
        .Where(image => PlainFileName.IsValid(image.File))
        .Select(image => new PendingImage(image.Id, Path.Combine(ImagesDirectory, image.File)))
        .ToList();

    /// <summary>记录识别结果;空串表示这张图识别过但没有文字,以免反复识别。条目已被删除时什么也不做。</summary>
    public void SetRecognizedText(string text, long id)
    {
        var row = Db.Query(
            "SELECT content, title FROM clips WHERE id = ?",
            [SqlValue.Integer(id)],
            row => (Content: row.Text(0) ?? "", Title: row.Text(1))).FirstOrNull();
        if (row is not { } stored) return;
        Db.Execute(
            "UPDATE clips SET ocr_text = ?, search_text = ? WHERE id = ?",
            SqlValue.Text(text), SqlValue.Text(SearchText(stored.Content, stored.Title, text)), SqlValue.Integer(id));
        NotifyChange();
    }
}
