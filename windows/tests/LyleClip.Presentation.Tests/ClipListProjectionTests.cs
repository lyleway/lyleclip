namespace LyleClip.Presentation.Tests;

public sealed class ClipListProjectionTests
{
    [Fact]
    public void RowsAreTheSameObjectsBeforeAndAfterAReload()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var before = panel.Model.Lines.SelectMany(line => line.Cells).ToList();

        panel.Store.Save(Make.Draft("d", date: Samples.At(10)));
        panel.Model.Reload();

        var after = panel.Model.Lines.SelectMany(line => line.Cells).ToList();
        Assert.Equal(["d", "c", "b", "a"], after.Select(row => row.Item.Preview));
        Assert.All(before, row => Assert.Contains(row, after));
    }

    [Fact]
    public void OnlyTheFirstNineRowsCarryAQuickPasteNumber()
    {
        using var panel = PanelHarness.Bulk(12);
        var rows = panel.Model.Lines.SelectMany(line => line.Cells).ToList();

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, null, null, null], rows.Select(row => row.Shortcut));
    }

    [Fact]
    public void LinesAreUpdatedInPlaceAndOnlyTheOnesThatChangedNotify()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var lines = panel.Model.Lines.ToList();
        var notified = new List<int>();
        for (var index = 0; index < lines.Count; index++)
        {
            var captured = index;
            lines[index].PropertyChanged += (_, _) => notified.Add(captured);
        }

        panel.Store.Delete(panel.Item("a").Id);
        panel.Model.Reload();

        Assert.Equal(2, panel.Model.Lines.Count);
        Assert.Empty(notified);
        Assert.Same(lines[0], panel.Model.Lines[0]);
    }

    [Fact]
    public void ARowReportsATitleChangeToItsCard()
    {
        using var panel = PanelHarness.Create("a");
        var row = panel.Model.Lines[0].Cells[0];
        var changed = new List<string?>();
        row.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        panel.Store.SetTitle("Greeting", row.Id);
        panel.Model.Reload();

        Assert.Equal([nameof(ClipRow.Item)], changed);
        Assert.Equal("Greeting", row.Item.Title);
    }

    [Fact]
    public void AnOddItemCountLeavesTheLastGridLineShort()
    {
        using var panel = PanelHarness.Bulk(5);
        panel.SetListStyle(Core.Settings.ListStyle.Grid);

        Assert.Equal([2, 2, 1], panel.Model.Lines.Select(line => line.Cells.Count));
    }
}
