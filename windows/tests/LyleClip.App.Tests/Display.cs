namespace LyleClip.App.Tests;

/// <summary>屏幕上显示的内容是否健全:没有被布局裁掉,中文界面里也没有英文漏出来。</summary>
internal static class Display
{
    public static void AssertSound(string state = "at the end of the test")
    {
        LayoutClipping.AssertNone(state);
        LanguageLeaks.AssertNone(state);
    }
}
