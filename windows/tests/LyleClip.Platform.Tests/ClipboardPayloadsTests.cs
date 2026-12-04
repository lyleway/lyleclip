using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using LyleClip.Platform.Clipboard;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Platform.Tests;

public sealed class ClipboardPayloadsTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    private static ClipDraft ImageOf(byte[] png) =>
        new(ClipKind.Image, "", ClipBuilder.Hash(ClipKind.Image, Convert.ToHexString(png)), DateTimeOffset.UtcNow) { ImageData = png, ImageExtension = "png" };

    private static ClipDraft Files(params string[] paths) => Make.Draft(string.Join('\n', paths), ClipKind.File);

    private (ClipStore Store, IReadOnlyList<ClipItem> Items) Saved(params ClipDraft[] drafts)
    {
        var store = _space.Store();
        foreach (var draft in drafts) store.Save(draft);
        // 最新的在前;按保存顺序取回,让测试读起来与草稿的顺序一致
        return (store, [.. All(store).Reverse()]);
    }

    [Fact]
    public void ASingleRichTextCarriesItsSourceFormatsOnlyWhenPastedAsOriginal()
    {
        var rich = Make.Draft("hello") with { Rtf = [1, 2], Html = [3, 4] };
        var (store, items) = Saved(rich);

        var original = ClipboardPayloads.Build(store, items, PasteMode.Original);
        var plain = ClipboardPayloads.Build(store, items, PasteMode.PlainText);

        Assert.Equal("hello", original.Text);
        Assert.Equal([1, 2], original.Rtf);
        Assert.Equal([3, 4], original.Html);
        Assert.Equal("hello", plain.Text);
        Assert.Null(plain.Rtf);
        Assert.Null(plain.Html);
    }

    [Fact]
    public void SeveralTextsAreJoinedAndNeverCarryRichFormats()
    {
        var (store, items) = Saved(Make.Draft("alpha") with { Html = [9] }, Make.Draft("beta"));

        var payload = ClipboardPayloads.Build(store, items, PasteMode.List(ListMarker.Dash));

        Assert.Equal(ClipTextJoiner.Join(["alpha", "beta"], PasteMode.List(ListMarker.Dash)), payload.Text);
        Assert.Null(payload.Html);
    }

    [Fact]
    public void ASingleImageIsOfferedAsPngAndDibV5()
    {
        var png = TestImages.Png(2, 2, TestImages.Quadrants);
        var (store, items) = Saved(ImageOf(png));

        var payload = ClipboardPayloads.Build(store, items, PasteMode.Original);

        Assert.Equal(png, payload.Png);
        Assert.NotNull(payload.DibV5);
        Assert.Empty(payload.Files);
        Assert.Null(payload.Text);
    }

    [Fact]
    public void SeveralImagesAreOfferedAsFilesBecauseOnlyOneImageFitsOnTheClipboard()
    {
        var (store, items) = Saved(ImageOf(TestImages.SolidPng(1, 2, 3)), ImageOf(TestImages.SolidPng(4, 5, 6)));

        var payload = ClipboardPayloads.Build(store, items, PasteMode.Original);

        Assert.Null(payload.Png);
        Assert.Equal(2, payload.Files.Count);
        Assert.All(payload.Files, path => Assert.True(File.Exists(path), path));
    }

    [Fact]
    public void FilesComeFirstAndAnImageJoinsThemInTheList()
    {
        var (store, items) = Saved(Files(@"C:\a.txt", @"C:\b.txt"), ImageOf(TestImages.SolidPng(1, 2, 3)));

        var payload = ClipboardPayloads.Build(store, items, PasteMode.Original);

        Assert.Null(payload.Png);
        Assert.Equal(@"C:\a.txt", payload.Files[0]);
        Assert.Equal(@"C:\b.txt", payload.Files[1]);
        Assert.Equal(3, payload.Files.Count);
    }

    [Fact]
    public void AnImageFileThatWasDeletedMakesTheContentUnavailable()
    {
        var (store, items) = Saved(ImageOf(TestImages.SolidPng(1, 2, 3)));
        File.Delete(store.ImagePath(items[0])!);

        Assert.Throws<ContentUnavailableException>(() => ClipboardPayloads.Build(store, items, PasteMode.Original));
    }

    [Fact]
    public void AnImageFileThatCannotBeDecodedMakesTheContentUnavailable()
    {
        var (store, items) = Saved(Make.ImageDraft("not really a picture"));

        Assert.Throws<ContentUnavailableException>(() => ClipboardPayloads.Build(store, items, PasteMode.Original));
    }

    [Fact]
    public void ADeletedEntryMakesTheContentUnavailable()
    {
        var (store, items) = Saved(Make.Draft("gone soon"));
        store.Delete(items[0].Id);

        Assert.Throws<ContentUnavailableException>(() => ClipboardPayloads.Build(store, items, PasteMode.Original));
    }
}
