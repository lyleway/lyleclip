using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LyleClip.App.Controls;
using LyleClip.App.Imaging;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

internal sealed partial class ExclusionsPage : UserControl
{
    public ExclusionsPage()
    {
        InitializeComponent();
        Formats.CanAdd = draft => Model.CanAddFormat(draft);
        Formats.AddRequested += draft => Model.AddFormat(draft);
        Formats.RemoveRequested += format => Model.RemoveFormat(format);
        Patterns.CanAdd = draft => Model.CanAddPattern(draft);
        Patterns.IsInvalid = SettingsViewModel.IsInvalidPattern;
        Patterns.AddRequested += draft => Model.AddPattern(draft);
        Patterns.RemoveRequested += pattern => Model.RemovePattern(pattern);
    }

    public AppIconStore? AppIcons
    {
        set => ((AppIconConverter)Resources["Icon"]).Store = value;
    }

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

    /// <summary>候选是正在运行、还没被忽略的应用;不在运行的应用从文件对话框里选。</summary>
    private void OnAddApp(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
        foreach (var app in Model.AddableApps()) menu.Items.Add(MenuItems.Create(app.Name, () => Model.AddApp(app)));
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.ExclusionChooseApp, Model.ChooseAndAddApp));
        menu.IsOpen = true;
    }

    private void OnRemoveApp(object sender, RoutedEventArgs e) => Model.RemoveApp((string)((FrameworkElement)sender).Tag);

    private void OnRestoreDefaults(object sender, RoutedEventArgs e) => Model.RestoreDefaultExclusionRules();
}
