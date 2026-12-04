using System.Globalization;
using LyleClip.Core.Settings;
using StartupCulture = LyleClip.App.Hosting.UiCulture;

namespace LyleClip.App.Tests;

/// <summary>界面语言在程序启动时确定,之后创建的每个窗口、每个线程读到的都是它。</summary>
public class UiCultureTests
{
    [Theory]
    [InlineData(AppLanguage.English, "en")]
    [InlineData(AppLanguage.SimplifiedChinese, "zh-Hans")]
    public void AnExplicitLanguageReachesTheStartingThreadAndThreadsCreatedLater(AppLanguage language, string expected)
    {
        var systemDefault = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            var starting = OnNewThread(() =>
            {
                StartupCulture.Apply(language);
                return CultureInfo.CurrentUICulture.Name;
            });
            var later = OnNewThread(() => CultureInfo.CurrentUICulture.Name);

            Assert.Equal(expected, starting);
            Assert.Equal(expected, later);
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentUICulture = systemDefault;
        }
    }

    [Fact]
    public void FollowingTheSystemLeavesTheCultureToTheSystem()
    {
        var systemDefault = CultureInfo.DefaultThreadCurrentUICulture;

        var (before, after) = OnNewThread(() =>
        {
            var before = CultureInfo.CurrentUICulture;
            StartupCulture.Apply(AppLanguage.System);
            return (before, CultureInfo.CurrentUICulture);
        });

        Assert.Equal(before, after);
        Assert.Equal(systemDefault, CultureInfo.DefaultThreadCurrentUICulture);
    }

    /// <summary>在全新的线程上执行:改动的语言不会留在测试框架的线程上,影响之后的测试。</summary>
    private static T OnNewThread<T>(Func<T> body)
    {
        var result = new TaskCompletionSource<T>();
        var thread = new Thread(() =>
        {
            try
            {
                result.SetResult(body());
            }
            catch (Exception error)
            {
                result.SetException(error);
            }
        });
        thread.Start();
        return result.Task.GetAwaiter().GetResult();
    }
}
