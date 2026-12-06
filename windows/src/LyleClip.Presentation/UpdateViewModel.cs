using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Core.Updates;

namespace LyleClip.Presentation;

public enum UpdatePhase
{
    /// <summary>这次运行还没有检查过。</summary>
    Idle,
    Checking,

    /// <summary>读到了结果;有没有新版本看 <see cref="UpdateViewModel.Available"/>。</summary>
    Checked,
    Failed,
}

/// <summary>
/// 新版本的发现与提示:关于页与托盘只呈现它的状态。自动检查静悄悄地进行,失败了不打扰用户;
/// 只有用户亲手点"检查更新"时,失败才会显示出来。只在界面线程使用。
/// </summary>
public sealed class UpdateViewModel : ObservableObject, IDisposable
{
    private readonly ReleaseVersion? _current;
    private readonly SettingsStore _settings;
    private readonly LastCheckFile _lastCheck;
    private readonly Func<CancellationToken, Task<ReleaseInfo?>> _fetchLatest;
    private readonly Action<Uri> _open;
    private readonly TimeProvider _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private CancellationTokenSource? _automatic;
    private UpdatePhase _phase;
    private ReleaseInfo? _available;

    /// <param name="current">当前版本;读不出来时无从比较,宁可什么都不提示。</param>
    /// <param name="open">把发布页交给浏览器。</param>
    /// <param name="clock">现在几点,记录与比较上次检查的时间用。</param>
    /// <param name="delay">等待一段时间;测试里替换成立刻返回,不必真的等。</param>
    public UpdateViewModel(
        ReleaseVersion? current,
        SettingsStore settings,
        LastCheckFile lastCheck,
        Func<CancellationToken, Task<ReleaseInfo?>> fetchLatest,
        Action<Uri> open,
        TimeProvider? clock = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _current = current;
        _settings = settings;
        _lastCheck = lastCheck;
        _fetchLatest = fetchLatest;
        _open = open;
        _clock = clock ?? TimeProvider.System;
        _delay = delay ?? ((span, cancellation) => Task.Delay(span, cancellation));
        settings.Changed += OnSettingsChanged;
    }

    public UpdatePhase Phase
    {
        get => _phase;
        private set
        {
            if (!Set(ref _phase, value)) return;
            Raise(nameof(Status));
            Raise(nameof(IsChecking));
        }
    }

    /// <summary>比当前版本新的发布。检查失败时沿用此前确知的情况,不让一次断网抹掉已经发现的新版本。</summary>
    public ReleaseInfo? Available
    {
        get => _available;
        private set
        {
            if (Set(ref _available, value)) Raise(nameof(Status));
        }
    }

    public bool IsChecking => Phase == UpdatePhase.Checking;

    /// <summary>每次取用时按当前界面语言生成。</summary>
    public UpdateStatus Status => UpdateStatus.From(Phase, Available);

    /// <summary>按节奏在后台自动检查。已经在检查、或用户关闭了自动检查时什么都不做,可以放心重复调用。</summary>
    public void StartAutomaticChecks()
    {
        if (_automatic is not null || !_settings.Current.ChecksForUpdates) return;
        _automatic = new CancellationTokenSource();
        _ = RunAutomaticChecksAsync(_automatic.Token);
    }

    /// <summary>用户主动检查:立刻就问,不受节奏限制;没检查成功会明明白白告诉他。</summary>
    public Task CheckNowAsync() => RefreshAsync(userInitiated: true, CancellationToken.None);

    public void OpenAvailableRelease()
    {
        if (Available is { } release) _open(release.Url);
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        StopAutomaticChecks();
    }

    private void StopAutomaticChecks()
    {
        _automatic?.Cancel();
        _automatic?.Dispose();
        _automatic = null;
    }

    /// <summary>"自动检查更新"开关变化后:打开就开始按节奏检查;关闭就停下,并撤掉它带来的提示。</summary>
    private void OnSettingsChanged(AppSettings previous)
    {
        var enabled = _settings.Current.ChecksForUpdates;
        if (enabled == previous.ChecksForUpdates) return;
        if (enabled)
        {
            StartAutomaticChecks();
            return;
        }
        StopAutomaticChecks();
        Available = null;
        if (Phase != UpdatePhase.Checking) Phase = UpdatePhase.Idle;
    }

    private async Task RunAutomaticChecksAsync(CancellationToken cancellation)
    {
        var wait = UpdateSchedule.FirstDelay(_lastCheck.Read(), _clock.GetUtcNow());
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await _delay(wait, cancellation);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            wait = await RefreshAsync(userInitiated: false, cancellation) ? UpdateSchedule.Interval : UpdateSchedule.RetryInterval;
        }
    }

    /// <summary>
    /// 返回是否读到了结果。已经有一次检查在进行时不再重复发出:它的结果同样是我们要的。
    /// 失败只对用户亲手发起的检查显示:后台检查没成功(多半是没联网)时界面保持原样,不凭空冒出一条警告。
    /// </summary>
    private async Task<bool> RefreshAsync(bool userInitiated, CancellationToken cancellation)
    {
        if (Phase == UpdatePhase.Checking) return true;
        var before = Phase;
        Phase = UpdatePhase.Checking;
        try
        {
            var latest = await _fetchLatest(cancellation);
            Available = latest is not null && IsNewer(latest) ? latest : null;
            Phase = UpdatePhase.Checked;
            _lastCheck.Write(_clock.GetUtcNow());
            return true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // 只有关闭自动检查才会取消它:一切回到没检查过的样子
            Phase = UpdatePhase.Idle;
            return false;
        }
        catch (Exception error)
        {
            // 检查更新是锦上添花,任何原因没查成都只是"这次没查成":记下来,界面照常,稍后再试
            Log.Error("Checking for updates failed", error);
            Phase = userInitiated ? UpdatePhase.Failed : before;
            return false;
        }
    }

    private bool IsNewer(ReleaseInfo release) => _current is not null && release.Version.IsNewerThan(_current);
}
