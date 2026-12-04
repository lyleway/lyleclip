using LyleClip.Core.Clips;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreRecognitionTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    [Fact]
    public void RecognizedTextMakesAnImageSearchable()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("receipt"));
        Assert.Empty(Search(store, "invoice"));

        store.SetRecognizedText("Invoice 2024 Total 99", id);
        Assert.Equal([id], Search(store, "invoice total"));
    }

    [Fact]
    public void OnlyUnrecognizedImagesAreQueuedNewestFirst()
    {
        var store = _space.Store();
        var oldest = store.Save(Make.ImageDraft("a", Base));
        var newest = store.Save(Make.ImageDraft("b", At(20)));
        var middle = store.Save(Make.ImageDraft("c", At(10)));
        store.Save(Make.Draft("text clips are never recognized"));

        Assert.Equal([newest, middle, oldest], store.ImagesAwaitingRecognition(10).Select(image => image.Id));
        Assert.Equal([newest, middle], store.ImagesAwaitingRecognition(2).Select(image => image.Id));

        store.SetRecognizedText("done", newest);
        Assert.Equal([middle, oldest], store.ImagesAwaitingRecognition(10).Select(image => image.Id));
    }

    [Fact]
    public void ImagesWithoutAnyTextAreNotQueuedAgain()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("landscape"));
        store.SetRecognizedText("", id);
        Assert.Empty(store.ImagesAwaitingRecognition(10));
    }

    [Fact]
    public void PendingImagesPointAtTheirFilesOnDisk()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("on-disk"));
        var pending = Assert.Single(store.ImagesAwaitingRecognition(1));
        Assert.True(File.Exists(pending.Path));
    }

    [Fact]
    public void EditingTheTitleKeepsRecognizedTextSearchable()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("whiteboard"));
        store.SetRecognizedText("quarterly roadmap", id);

        store.SetTitle("Planning", id);
        Assert.Equal([id], Search(store, "roadmap"));
        Assert.Equal([id], Search(store, "planning"));
    }

    [Fact]
    public void RecognizingAnItemThatWasDeletedIsHarmless()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("gone"));
        store.Delete(id);

        store.SetRecognizedText("late result", id);
        Assert.Equal(0, store.Count(new ItemQuery()));
    }

    [Fact]
    public void RecognizedTextSurvivesTrashAndRestore()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("kept"));
        store.SetRecognizedText("remember me", id);

        store.MoveToTrash([id]);
        store.RestoreFromTrash();
        Assert.Equal([id], Search(store, "remember"));
        Assert.Empty(store.ImagesAwaitingRecognition(10));
    }
}
