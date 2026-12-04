using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>面板窗口的位置与大小。长度常量是界面单位(DIP),结果是物理像素:缩放比例按面板即将出现的显示器取。</summary>
public static class PanelGeometry
{
    public const double Width = 300;

    public const double MaxHeight = 720;

    private const double Margin = 8;

    /// <summary>在光标处唤出时,面板顶边比光标高这么多:光标落在第一张卡片附近,鼠标不必大幅移动就能点到它。</summary>
    private const double CursorRise = 40;

    public static PixelRect Frame(CursorScreen screen, PanelPlacement placement, bool atCursor)
    {
        var work = screen.WorkArea;
        var margin = Pixels(Margin, screen.Scale);
        var width = Pixels(Width, screen.Scale);
        var height = Math.Max(0, Math.Min(work.Height - 2 * margin, Pixels(MaxHeight, screen.Scale)));

        var left = (atCursor, placement) switch
        {
            (true, _) => screen.CursorX - width / 2,
            (false, PanelPlacement.Left) => work.Left + margin,
            _ => work.Right - margin - width,
        };
        var top = atCursor ? screen.CursorY - Pixels(CursorRise, screen.Scale) : work.Top + margin;

        left = Clamp(left, work.Left + margin, work.Right - margin - width);
        top = Clamp(top, work.Top + margin, work.Bottom - margin - height);
        return new PixelRect(left, top, left + width, top + height);
    }

    public static int Pixels(double length, double scale) => (int)Math.Round(length * scale);

    /// <summary>可用区域比面板还小时上界会小于下界:此时贴着下界,保证左上角总是可见。</summary>
    private static int Clamp(int value, int low, int high) => Math.Max(low, Math.Min(value, high));
}
