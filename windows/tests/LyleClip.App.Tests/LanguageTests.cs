using System.Globalization;

namespace LyleClip.App.Tests;

public class LanguageTests
{
    /// <summary>
    /// 排进消息队列的回调不继承调用者的执行上下文,界面刷新、模型通知都走这条路。
    /// 选定的语言得对它们同样生效,否则中文界面里这些位置会悄悄显示英文。
    /// </summary>
    [Fact]
    public Task CallbacksQueuedOnTheDispatcherUseTheChosenLanguage() => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark: false, Appearance.Chinese);

        var queued = await Wpf.Dispatcher.InvokeAsync(() => CultureInfo.CurrentUICulture.Name);

        Assert.Equal(Appearance.Chinese, queued);
    });
}
