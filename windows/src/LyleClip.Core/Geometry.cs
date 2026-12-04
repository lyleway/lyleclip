namespace LyleClip.Core;

/// <summary>物理像素坐标的矩形,右、下边界不含。</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public int CenterY => Top + Height / 2;
}

/// <summary>一块显示器:可用区域(去掉任务栏)与缩放比例,区域为物理像素。</summary>
public readonly record struct ScreenArea(PixelRect WorkArea, double Scale);

/// <summary>鼠标所在的显示器,以及鼠标的位置(物理像素)。</summary>
public readonly record struct CursorScreen(ScreenArea Screen, int CursorX, int CursorY)
{
    public PixelRect WorkArea => Screen.WorkArea;

    public double Scale => Screen.Scale;
}
