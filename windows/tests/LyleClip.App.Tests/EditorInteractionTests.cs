using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using LyleClip.App.Dialogs;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.DesktopKit;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>编辑器窗口:真实键盘输入文字,保存与放弃,列表颜色,智能列表的条件行。</summary>
public class EditorInteractionTests
{
    private static readonly AppIdentity[] Apps = [new("chrome.exe", "Google Chrome"), new("code.exe", "Visual Studio Code")];

    [Fact]
    public Task TheTextEditorSavesWhatWasTypedWithCtrlEnter() => Wpf.RunAsync(async () =>
    {
        string? saved = null;
        var window = new TextEditorWindow("New text clip", TextEditorModel.ForNewClip(), text => saved = text);
        await Wpf.ShowAsync(window);
        var save = window.ButtonLabeled(Strings.Save);
        Assert.False(save.IsEnabled, "an empty clip cannot be saved");

        await Desktop.BringToFrontAsync(new WindowInteropHelper(window).Handle);
        await UiThread.WaitUntilAsync(() => window.Editor.IsKeyboardFocused, "the editor to have the keyboard focus");
        Desktop.Type("Hello world");
        await UiThread.WaitUntilAsync(() => window.Editor.Text == "Hello world", "the typed text to reach the editor");
        Assert.True(save.IsEnabled);

        Desktop.Chord(VirtualKey.Control, VirtualKey.Enter);
        await UiThread.WaitUntilAsync(() => saved is not null, "Ctrl+Enter to save");
        Assert.Equal("Hello world", saved);
        await UiThread.WaitUntilAsync(() => !window.IsVisible, "the editor to close after saving");
    });

    [Fact]
    public Task EscapeClosesAnEditorWithoutSaving() => Wpf.RunAsync(async () =>
    {
        var saved = false;
        var window = new TextEditorWindow("Edit text", TextEditorModel.ForExistingText("draft"), _ => saved = true);
        await Wpf.ShowAsync(window);
        await Desktop.BringToFrontAsync(new WindowInteropHelper(window).Handle);
        await UiThread.WaitUntilAsync(() => window.Editor.IsKeyboardFocused, "the editor to have the keyboard focus");

        Desktop.Chord(VirtualKey.Escape);

        await UiThread.WaitUntilAsync(() => !window.IsVisible, "Escape to close the editor");
        Assert.False(saved);
    });

    [Fact]
    public Task TheTitleEditorSavesTheEditedTitle() => Wpf.RunAsync(async () =>
    {
        string? saved = null;
        var window = new TitleEditorWindow("Old title", title => saved = title);
        await Wpf.ShowAsync(window);

        window.Input.Text = "New title";
        await Ui.ClickAsync(window.ButtonLabeled(Strings.Save));

        Assert.Equal("New title", saved);
        Assert.False(window.IsVisible);
    });

    [Fact]
    public Task AListNeedsANameAndKeepsTheChosenColor() => Wpf.RunAsync(async () =>
    {
        var model = new ListEditorModel("", ListColor.Blue);
        var saved = false;
        var window = new ListEditorWindow("New list", model, () => saved = true);
        await Wpf.ShowAsync(window);
        var save = window.ButtonLabeled(Strings.Save);
        Assert.False(save.IsEnabled, "a list without a name cannot be saved");

        window.NameBox.Text = "Work";
        window.Descendants<ListBox>().Single().SelectedItem = ListColor.Green;
        await Wpf.IdleAsync();
        Assert.True(save.IsEnabled);
        Assert.Equal(Visibility.Collapsed, window.NamePlaceholder.Visibility);
        await Ui.ClickAsync(save);

        Assert.True(saved);
        Assert.Equal("Work", model.TrimmedName);
        Assert.Equal(ListColor.Green, model.Color);
    });

    [Fact]
    public Task SmartRulesShowTheValueEditorOfEachFieldAndRowsCanBeAddedAndRemoved() => Wpf.RunAsync(async () =>
    {
        var model = new SmartListEditorModel(null, Apps);
        var window = new ListEditorWindow("New smart list", model, () => { });
        await Wpf.ShowAsync(window);
        Assert.Single(Rows(window));
        Assert.False(Rows(window)[0].RemoveButton.IsEnabled, "the only row cannot be removed");

        // 每种条件字段只露出自己的取值控件
        var draft = model.Rows[0];
        foreach (var field in ConditionDraft.Fields)
        {
            draft.Field = field;
            await Wpf.IdleAsync();
            var row = Rows(window)[0];
            Assert.Equal(field == ConditionField.CreationDate, row.PeriodBox.IsVisible);
            Assert.Equal(field == ConditionField.SourceApp, row.AppBox.IsVisible);
            Assert.Equal(field == ConditionField.ContentType, row.KindBox.IsVisible);
            Assert.Equal(field is ConditionField.TextContains or ConditionField.FileExtension, row.Input.IsVisible);
        }

        draft.Field = ConditionField.TextContains;
        await Wpf.IdleAsync();
        var textRow = Rows(window)[0];
        Assert.Equal(Visibility.Visible, textRow.Placeholder.Visibility);
        textRow.Input.Text = "release";
        Assert.Equal(Visibility.Collapsed, textRow.Placeholder.Visibility);
        await Ui.ClickAsync(Rows(window)[0].Descendants<Button>().Single(button => button.ToolTip as string == Strings.EditorAddCondition));
        Assert.Equal(2, Rows(window).Count);
        Assert.All(Rows(window), row => Assert.True(row.RemoveButton.IsEnabled));
        // 新加的一行带着默认条件(创建日期 = 今天),它是完整的,所以也算数
        Assert.Equal(new SmartCondition[] { new SmartCondition.TextContains("release"), new SmartCondition.CreationDate(DatePeriod.Today) }, model.Rules.Conditions);

        await Ui.ClickAsync(Rows(window)[1].RemoveButton);
        Assert.Single(Rows(window));
    });

    [Fact]
    public Task TheAppChoiceOfAConditionListsKnownApps() => Wpf.RunAsync(async () =>
    {
        var model = new SmartListEditorModel(null, Apps);
        model.Rows[0].Field = ConditionField.SourceApp;
        var window = new ListEditorWindow("New smart list", model, () => { });
        await Wpf.ShowAsync(window);

        var choices = Rows(window).Single().AppBox.Items.Cast<AppIdentity>().Select(app => app.Name).ToList();

        Assert.Equal(new[] { Strings.EditorChooseApp, "Google Chrome", "Visual Studio Code" }, choices);
    });

    private static List<ConditionRow> Rows(Window window) => [.. window.Descendants<ConditionRow>()];
}
