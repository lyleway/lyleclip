using LyleClip.Core;

namespace LyleClip.Presentation;

/// <summary>弹出内容相对锚点向哪一侧展开。</summary>
public enum PopupSide
{
    Below,
    Above,
    LeftOf,
    RightOf,
}

public readonly record struct PopupAnchor(int X, int Y, PopupSide Side)
{
    /// <summary>
    /// 托盘图标在任务栏上,任务栏占着工作区之外的那一条边:菜单应当从任务栏的边缘向屏幕内部展开,而不是盖在任务栏上。
    /// 点击发生在工作区之内(用键盘唤出菜单)时就在点击处向下展开。坐标为物理像素。
    /// </summary>
    public static PopupAnchor For(int x, int y, PixelRect work) =>
        y >= work.Bottom ? new PopupAnchor(x, work.Bottom, PopupSide.Above)
        : y < work.Top ? new PopupAnchor(x, work.Top, PopupSide.Below)
        : x >= work.Right ? new PopupAnchor(work.Right, y, PopupSide.LeftOf)
        : x < work.Left ? new PopupAnchor(work.Left, y, PopupSide.RightOf)
        : new PopupAnchor(x, y, PopupSide.Below);
}
