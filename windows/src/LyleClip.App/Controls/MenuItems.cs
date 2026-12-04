using System.Windows.Controls;

namespace LyleClip.App.Controls;

/// <summary>菜单项的创建。点击时调用传入的动作,省去每项一个事件处理方法。</summary>
internal static class MenuItems
{
    public static MenuItem Create(string header, Action click, bool isEnabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = isEnabled };
        item.Click += (_, _) => click();
        return item;
    }
}
