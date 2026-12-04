using LyleClip.Core;
using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

public sealed class TextEditorModelTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("   \n\t ", false)]
    [InlineData("hello", true)]
    [InlineData("  padded  ", true)]
    public void ANewClipNeedsRealContent(string text, bool expected)
    {
        var model = TextEditorModel.ForNewClip();
        model.Text = text;
        Assert.Equal(expected, model.CanSave);
    }

    [Fact]
    public void ANewClipMustFitTheSizeLimit()
    {
        var model = TextEditorModel.ForNewClip();
        model.Text = new string('a', new CaptureLimits().MaxTextBytes + 1);
        Assert.False(model.CanSave);
    }

    [Fact]
    public void AnExistingTextOnlyHasToStayNonEmpty()
    {
        var model = TextEditorModel.ForExistingText("kept");
        Assert.Equal("kept", model.Text);
        Assert.True(model.CanSave);

        model.Text = "   ";
        Assert.True(model.CanSave);

        model.Text = "";
        Assert.False(model.CanSave);
    }

    [Fact]
    public void ChangingTheTextNotifiesCanSave()
    {
        var model = TextEditorModel.ForNewClip();
        List<string?> changed = [];
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        model.Text = "x";

        Assert.Contains(nameof(TextEditorModel.CanSave), changed);
    }
}

public sealed class ListEditorModelTests
{
    [Fact]
    public void TheNameIsTrimmedAndMustNotBeBlank()
    {
        var model = new ListEditorModel("", ListColor.Blue);
        Assert.False(model.CanSave);

        model.Name = "   ";
        Assert.False(model.CanSave);

        model.Name = "  Work  ";
        Assert.True(model.CanSave);
        Assert.Equal("Work", model.TrimmedName);
    }

    [Fact]
    public void TheColourIsKept()
    {
        var model = new ListEditorModel("Work", ListColor.Orange);
        Assert.Equal(ListColor.Orange, model.Color);
        model.Color = ListColor.Green;
        Assert.Equal(ListColor.Green, model.Color);
        Assert.Equal(ListColorNames.All, ListEditorModel.Colors);
    }

    [Fact]
    public void ChangingTheNameNotifiesCanSave()
    {
        var model = new ListEditorModel("", ListColor.Blue);
        List<string?> changed = [];
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        model.Name = "x";

        Assert.Contains(nameof(ListEditorModel.CanSave), changed);
    }
}

public sealed class ConditionDraftTests
{
    [Fact]
    public void ADraftStartsAsTodayDate() => Assert.Equal(new SmartCondition.CreationDate(DatePeriod.Today), new ConditionDraft().Condition);

    [Theory]
    [MemberData(nameof(Conditions))]
    public void ARestoredConditionComesBackUnchanged(SmartCondition condition) => Assert.Equal(condition, new ConditionDraft(condition).Condition);

    public static TheoryData<SmartCondition> Conditions =>
    [
        new SmartCondition.CreationDate(DatePeriod.Last30Days),
        new SmartCondition.SourceApp("code.exe"),
        new SmartCondition.ContentType(ClipKind.Image),
        new SmartCondition.TextContains("invoice"),
        new SmartCondition.FileExtension("pdf"),
    ];

    [Fact]
    public void AnUnfilledConditionIsIncomplete()
    {
        var draft = new ConditionDraft { Field = ConditionField.SourceApp };
        Assert.Null(draft.Condition);

        draft.Field = ConditionField.TextContains;
        Assert.Null(draft.Condition);

        draft.Field = ConditionField.FileExtension;
        Assert.Null(draft.Condition);
    }

    [Fact]
    public void SwitchingTheFieldKeepsWhatWasFilledInBefore()
    {
        var draft = new ConditionDraft { Field = ConditionField.SourceApp, AppId = "code.exe" };
        draft.Field = ConditionField.ContentType;
        draft.Kind = ClipKind.Link;
        draft.Field = ConditionField.SourceApp;

        Assert.Equal(new SmartCondition.SourceApp("code.exe"), draft.Condition);
        draft.Field = ConditionField.ContentType;
        Assert.Equal(new SmartCondition.ContentType(ClipKind.Link), draft.Condition);
    }

    [Fact]
    public void EditingAValueOrTheFieldNotifiesTheCondition()
    {
        var draft = new ConditionDraft();
        List<string?> changed = [];
        draft.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        draft.Period = DatePeriod.Yesterday;
        draft.Field = ConditionField.TextContains;
        draft.Text = "abc";

        Assert.Equal(3, changed.Count(name => name == nameof(ConditionDraft.Condition)));
    }

    [Fact]
    public void FieldsAndPeriodsCoverEveryValue()
    {
        Assert.Equal(Enum.GetValues<ConditionField>(), ConditionDraft.Fields);
        Assert.Equal(Enum.GetValues<DatePeriod>(), ConditionDraft.Periods);
    }
}

public sealed class SmartListEditorModelTests
{
    private static readonly AppIdentity Code = new("code.exe", "Code");
    private static readonly AppIdentity Notepad = new("notepad.exe", "Notepad");

    [Fact]
    public void ANewListStartsWithOneRowMatchingAll()
    {
        var model = new SmartListEditorModel(null, [Code]);

        Assert.Single(model.Rows);
        Assert.Equal(SmartMatch.All, model.Match);
        Assert.Equal("", model.Name);
        Assert.False(model.CanSave);
        Assert.False(model.CanRemoveRows);
    }

    [Fact]
    public void AnExistingListIsRestoredWithItsRules()
    {
        var rules = new SmartListRules
        {
            Match = SmartMatch.Any,
            Conditions = [new SmartCondition.SourceApp("code.exe"), new SmartCondition.TextContains("TODO")],
        };
        var model = new SmartListEditorModel(new ClipList(3, "Todo", ListColor.Red, rules), [Code]);

        Assert.Equal("Todo", model.Name);
        Assert.Equal(ListColor.Red, model.Color);
        Assert.Equal(2, model.Rows.Count);
        Assert.Equal(rules, model.Rules);
    }

    [Fact]
    public void RulesLeaveOutRowsThatAreNotFilledIn()
    {
        var model = new SmartListEditorModel(null, [Code]);
        model.Rows[0].Field = ConditionField.TextContains;
        model.AddRowAfter(model.Rows[0]);
        model.Rows[1].Field = ConditionField.ContentType;
        model.Rows[1].Kind = ClipKind.Image;

        Assert.Equal([new SmartCondition.ContentType(ClipKind.Image)], model.Rules.Conditions);
    }

    [Fact]
    public void MatchIsPartOfTheRules()
    {
        var model = new SmartListEditorModel(null, [])
        {
            Match = SmartMatch.Any,
        };
        Assert.Equal(SmartMatch.Any, model.Rules.Match);
        Assert.Equal(Enum.GetValues<SmartMatch>(), SmartListEditorModel.Matches);
    }

    [Fact]
    public void ARowIsInsertedRightBelowTheOneItWasAddedFrom()
    {
        var model = new SmartListEditorModel(null, []);
        model.AddRowAfter(model.Rows[0]);
        var first = model.Rows[0];
        var last = model.Rows[1];

        model.AddRowAfter(first);

        Assert.Equal(3, model.Rows.Count);
        Assert.Same(first, model.Rows[0]);
        Assert.Same(last, model.Rows[2]);
        Assert.True(model.CanRemoveRows);
    }

    [Fact]
    public void TheLastRowCannotBeRemoved()
    {
        var model = new SmartListEditorModel(null, []);
        model.AddRowAfter(model.Rows[0]);
        var survivor = model.Rows[1];

        model.RemoveRow(model.Rows[0]);
        Assert.False(model.CanRemoveRows);
        model.RemoveRow(survivor);

        Assert.Same(survivor, Assert.Single(model.Rows));
    }

    [Fact]
    public void RowChangesNotifyCanRemoveRows()
    {
        var model = new SmartListEditorModel(null, []);
        List<string?> changed = [];
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        model.AddRowAfter(model.Rows[0]);
        model.RemoveRow(model.Rows[0]);

        Assert.Equal(2, changed.Count(name => name == nameof(SmartListEditorModel.CanRemoveRows)));
    }

    [Fact]
    public void AppChoicesAreTheKnownApps()
    {
        var model = new SmartListEditorModel(null, [Code, Notepad]);
        Assert.Equal([Code, Notepad], model.AppChoices(model.Rows[0]));
    }

    [Fact]
    public void ASavedAppMissingFromTheHistoryStaysSelectable()
    {
        var rules = new SmartListRules { Conditions = [new SmartCondition.SourceApp("gone.exe")] };
        var model = new SmartListEditorModel(new ClipList(1, "Old", ListColor.Gray, rules), [Code]);

        Assert.Equal([new AppIdentity("gone.exe", "gone.exe"), Code], model.AppChoices(model.Rows[0]));
    }
}
