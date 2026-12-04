using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using LyleClip.App.Hosting;
using LyleClip.App.Theming;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Platform;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Tests;

/// <summary>
/// 测试进程里唯一的应用实例与界面线程。WPF 在一个进程里只允许创建一个 Application,界面测试因此共用它;
/// 界面线程与产品一样是 STA 并带消息循环,<c>await</c> 之后也回到这个线程。
/// </summary>
internal static class Wpf
{
    /// <summary>截图里的强调色固定为 Windows 默认的蓝色,各次运行才可以对比。</summary>
    private static readonly RgbaColor Accent = new(0, 120 / 255.0, 212 / 255.0);

    private static readonly List<Exception> UnhandledErrors = [];
    private static readonly Session Shared = Session.Start();

    public static Dispatcher Dispatcher => Shared.Dispatcher;

    public static ThemeManager Theme => Shared.Theme;

    /// <summary>
    /// 在界面线程上运行测试主体。每个测试都从英文、明亮的主题开始,结果不随开发机的系统语言、也不受上一个测试留下的主题影响。
    /// 结束时检查界面有没有悄悄出错:绑定失败、资源键不存在(控件显示成空白或默认色)、内容被布局裁掉,
    /// 以及界面事件里抛出的异常(产品会记录日志后吞掉,测试里要让它现形);然后关掉测试打开的所有窗口。
    /// </summary>
    public static Task RunAsync(Func<Task> body) => Shared.Dispatcher.InvokeAsync(async () =>
    {
        Use(dark: false, Appearance.English);
        UiDiagnostics.Clear();
        UnhandledErrors.Clear();
        try
        {
            await body();
            await IdleAsync();
            UiDiagnostics.AssertNone();
            Assert.Empty(UnhandledErrors.Select(error => error.ToString()));
            LayoutClipping.AssertNone();
        }
        finally
        {
            foreach (var window in Application.Current.Windows.OfType<Window>().ToList()) window.Close();
        }
        // 下一个测试要从一个干净的应用开始:窗口没关干净,它找到的就可能是这一个测试留下的
        Assert.Empty(Application.Current.Windows.OfType<Window>().Select(window => window.GetType().Name));
    }).Task.Unwrap();

    /// <summary>同 <see cref="RunAsync(Func{Task})"/>,主体是同步的。</summary>
    public static Task RunAsync(Action body) => RunAsync(() =>
    {
        body();
        return Task.CompletedTask;
    });

    /// <summary>
    /// 切换外观:Windows 的明暗主题(我们自绘的调色板与 Fluent 主题的标准控件一起切换)与界面语言。
    /// 语言要在窗口创建之前切换:文字在窗口创建时读取。与产品一样把语言设为线程的默认值:
    /// 排进消息队列的回调不继承测试的执行上下文,没有默认值就会回到系统语言。
    /// </summary>
    public static void Use(bool dark, string language)
    {
        UseTheme(dark);
        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
    }

    private static void UseTheme(bool dark)
    {
        Application.Current.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
        Shared.Theme.Apply(dark, Accent);
    }

    public static async Task ShowAsync(Window window)
    {
        window.Show();
        await IdleAsync();
    }

    /// <summary>等消息队列里已有的工作(布局、渲染、Loaded 事件)全部做完。</summary>
    public static async Task IdleAsync() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private sealed record Session(Dispatcher Dispatcher, ThemeManager Theme)
    {
        public static Session Start()
        {
            var ready = new TaskCompletionSource<Session>();
            var thread = new Thread(() =>
            {
                try
                {
                    var dispatcher = Dispatcher.CurrentDispatcher;
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
                    ready.SetResult(new Session(dispatcher, CreateApplication()));
                }
                catch (Exception error)
                {
                    ready.SetException(error);
                    return;
                }
                Dispatcher.Run();
            })
            {
                Name = "WPF test UI thread",
                IsBackground = true,
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return ready.Task.GetAwaiter().GetResult();
        }

        /// <summary>与 <c>Program.Main</c> 一样创建应用并加载资源,只是不进入 <c>Run</c>:消息循环由测试线程自己运行。</summary>
        private static ThemeManager CreateApplication()
        {
            var directory = Path.Combine(Path.GetTempPath(), $"lyleclip-ui-{Guid.NewGuid():N}");
            System.IO.Directory.CreateDirectory(directory);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteQuietly(directory);

            var paths = new AppPaths(directory);
            var instance = SingleInstance.TryAcquire($"LyleClip.UiTests.{Guid.NewGuid():N}")!;
            var app = new App(new Launch(instance, paths, new SettingsStore(paths.Settings), null));
            app.DispatcherUnhandledException += (_, e) => UnhandledErrors.Add(e.Exception);
            app.InitializeComponent();
            return new ThemeManager(new SystemTheme(new MessageWindow("LyleClip.UiTests", receivesBroadcasts: true)), app.Resources);
        }

        private static void DeleteQuietly(string directory)
        {
            try
            {
                System.IO.Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // 临时目录残留不影响结果
            }
        }
    }
}
