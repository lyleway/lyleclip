using LyleClip.App.Panel;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.DesktopKit;
using LyleClip.Platform.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 一个真正显示在桌面上、拿到了键盘焦点的面板,外加记录下宿主被要求做的事(粘贴、关闭、开窗口……)。
/// 测试用真实的键盘与鼠标输入操作它,看到的就是用户会看到的。
/// </summary>
internal sealed class PanelHarness : IDisposable
{
    private readonly ForegroundTracker _foreground = new();

    private PanelHarness(ListStyle style)
    {
        Scenario.Settings.Update(settings => settings with { ListStyle = style });
        Scenario.SeedSamples();
        Panel = new PanelController(Scenario.Services, Wpf.Theme, _foreground);
        Model.Actions.Paste = (items, mode) => Pasted.Add((items, mode));
        Model.Actions.Dismiss = Panel.Dismiss;
        Model.Actions.OpenSettings = () => SettingsOpened++;
    }

    public Scenario Scenario { get; } = new();

    public PanelController Panel { get; }

    public PanelViewModel Model => Scenario.Model;

    public List<(IReadOnlyList<ClipItem> Items, PasteMode Mode)> Pasted { get; } = [];

    public int SettingsOpened { get; private set; }

    /// <summary>唤出面板并等到它真的成了前台窗口、焦点在搜索框里:此后发出的键盘输入才会落到它身上。</summary>
    public static async Task<PanelHarness> OpenAsync(ListStyle style = ListStyle.Cards)
    {
        var harness = new PanelHarness(style);
        try
        {
            harness.Panel.Show(atCursor: false);
            await Wpf.IdleAsync();
            await Desktop.BringToFrontAsync(harness.Panel.Window.Handle);
            await UiThread.WaitUntilAsync(() => harness.Panel.Window.Header.Search.IsKeyboardFocused, "the search box to have the keyboard focus");
            return harness;
        }
        catch
        {
            harness.Dispose();
            throw;
        }
    }

    /// <summary>模型里排在第 <paramref name="index"/> 位的条目所在的卡片。</summary>
    public ClipCard CardOf(int index)
    {
        var id = Model.Items[index].Id;
        return Panel.Window.List.Descendants<ClipCard>().Single(card => card.ItemId == id);
    }

    public void Dispose()
    {
        Panel.Dispose();
        _foreground.Dispose();
        Scenario.Dispose();
    }
}
