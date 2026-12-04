using System.Windows;
using System.Windows.Media;

namespace LyleClip.App.Tests;

/// <summary>在可视树里找控件:界面测试按"用户看得到什么"断言,而不是翻内部状态。</summary>
internal static class VisualTree
{
    public static IEnumerable<T> Descendants<T>(this DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var nested in child.Descendants<T>()) yield return nested;
        }
    }

    /// <summary>逻辑树里的后代。窗口还没显示时视觉树是空的,逻辑树已经在了。</summary>
    public static IEnumerable<T> LogicalDescendants<T>(this DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var nested in child.LogicalDescendants<T>()) yield return nested;
        }
    }

    /// <summary>某个窗口里正在显示的所有文字。</summary>
    public static IReadOnlyList<string> Texts(this DependencyObject root) =>
    [
        .. root.Descendants<System.Windows.Controls.TextBlock>().Where(text => text.IsVisible).Select(text => text.Text).Where(text => text.Length > 0),
    ];
}
