namespace LyleClip.Presentation.Tests;

public sealed class PanelStatusTests : IDisposable
{
    private readonly UiCulture _culture = UiCulture.Use("en-US");
    private readonly PanelHarness _harness = PanelHarness.Create("a", "b", "c");

    public void Dispose()
    {
        _harness.Dispose();
        _culture.Dispose();
    }

    private PanelViewModel Model => _harness.Model;

    [Fact]
    public void TheFooterShowsTheItemCountByDefault()
    {
        Assert.Equal(FooterStatus.Count, Model.Footer);
        Assert.Equal("3 items", Model.StatusText);
    }

    [Fact]
    public void TheCountIsSingularForOneItem()
    {
        using var harness = PanelHarness.Create("only");
        Assert.Equal("1 item", harness.Model.StatusText);
    }

    [Fact]
    public void SelectingSeveralItemsShowsHowManyAreSelected()
    {
        Model.SelectAll();

        Assert.Equal(FooterStatus.Selection, Model.Footer);
        Assert.Equal("3 selected", Model.StatusText);
    }

    [Fact]
    public void SelectingOneItemKeepsTheCount()
    {
        Model.Select(_harness.Item("a"));

        Assert.Equal(FooterStatus.Count, Model.Footer);
        Assert.Equal("3 items", Model.StatusText);
    }

    [Fact]
    public void DeletingOffersUndoWithTheDeletedCount()
    {
        Model.Delete(_harness.Item("a"));

        Assert.Equal(FooterStatus.Deleted, Model.Footer);
        Assert.Equal("1 item deleted", Model.StatusText);
    }

    [Fact]
    public void DeletedWinsOverASelectionOfSeveralItems()
    {
        Model.Delete(_harness.Item("a"));
        Model.SelectAll();

        Assert.Equal(FooterStatus.Deleted, Model.Footer);
    }

    [Fact]
    public void UndoReturnsToTheCount()
    {
        Model.Delete(_harness.Item("a"));
        Model.UndoDelete();

        Assert.Equal(FooterStatus.Count, Model.Footer);
        Assert.Equal("3 items", Model.StatusText);
    }

    [Fact]
    public void ShowingThePanelAgainForgetsTheDeletion()
    {
        Model.Delete(_harness.Item("a"));
        Model.PrepareForShow();

        Assert.Equal(FooterStatus.Count, Model.Footer);
        Assert.Equal("2 items", Model.StatusText);
    }

    [Fact]
    public void EveryInputOfTheStatusNotifiesIt()
    {
        List<string?> changed = [];
        Model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Model.SelectAll();
        Assert.Contains(nameof(PanelViewModel.StatusText), changed);
        Assert.Contains(nameof(PanelViewModel.Footer), changed);

        changed.Clear();
        Model.Delete(Model.Items.ToList());
        Assert.Contains(nameof(PanelViewModel.StatusText), changed);

        changed.Clear();
        _harness.Store.Save(Make.Draft("d"));
        _harness.RunPosted();
        Assert.Contains(nameof(PanelViewModel.StatusText), changed);
    }
}
