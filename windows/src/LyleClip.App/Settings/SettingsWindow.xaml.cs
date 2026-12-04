using System.Windows;
using LyleClip.App.Dialogs;
using LyleClip.App.Imaging;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

/// <summary>设置窗口:通用、快捷键、忽略规则、存储、关于五页,每项设置改动即生效、即保存。</summary>
internal sealed partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel model, AppIconStore appIcons)
    {
        InitializeComponent();
        DataContext = model;
        Exclusions.AppIcons = appIcons;
        DialogSizing.LimitHeightToScreen(this);
        Closed += (_, _) => model.Dispose();
    }
}
