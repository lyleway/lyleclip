using System.Globalization;

namespace LyleClip.App.Tests;

public class LanguageTests
{
    /// <summary>
    /// 消息循环里的回调(界面刷新、模型通知、绑定求值)用的是界面线程自己的语言,而不是排队的那条执行流的。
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
