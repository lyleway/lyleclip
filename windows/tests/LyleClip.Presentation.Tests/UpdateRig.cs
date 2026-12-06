using LyleClip.Core.Settings;
using LyleClip.Core.Updates;

namespace LyleClip.Presentation.Tests;

/// <summary>
/// 装配齐全的 <see cref="UpdateViewModel"/>:设置与"上次检查"落在临时目录,时钟、等待与联网由测试掌控,不碰真实网络。
/// 自动检查的循环在后台运行:前 <see cref="InstantDelays"/> 次等待立刻返回,之后的等待一直等到被取消,
/// 循环于是恰好走几步就停在下一次等待上;立刻返回的联网让这几步在 <c>StartAutomaticChecks</c> 返回前就同步走完。
/// </summary>
internal sealed class UpdateRig : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly TestWorkspace _space = new();
    private readonly UiCulture _culture = UiCulture.Use("en-US");
    private readonly Lock _gate = new();
    private readonly List<UpdateViewModel> _models = [];
    private readonly List<TimeSpan> _delays = [];
    private readonly List<Uri> _opened = [];
    private readonly List<Func<ReleaseInfo?>> _outcomes = [];
    private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _fetches;

    public UpdateRig()
    {
        Settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
        LastCheck = new LastCheckFile(Path.Combine(_space.Directory, "last-update-check"));
        Clock = new ManualClock(Start);
    }

    public SettingsStore Settings { get; }

    public LastCheckFile LastCheck { get; }

    public ManualClock Clock { get; }

    public int InstantDelays { get; set; }

    /// <summary>为 true 时联网一直等到 <see cref="FinishHeldFetches"/> 才返回。</summary>
    public bool HoldsFetches { get; set; }

    /// <summary>为 true 时联网一直等到被取消。</summary>
    public bool HangsFetches { get; set; }

    public int Fetches => Volatile.Read(ref _fetches);

    public IReadOnlyList<TimeSpan> Delays
    {
        get
        {
            lock (_gate) return [.. _delays];
        }
    }

    public IReadOnlyList<Uri> Opened
    {
        get
        {
            lock (_gate) return [.. _opened];
        }
    }

    public static ReleaseVersion Version(string text) =>
        ReleaseVersion.TryParse(text, out var version) ? version : throw new InvalidOperationException($"'{text}' is not a version");

    public static ReleaseInfo Release(string version) => new(Version(version), new Uri($"https://github.com/lyleway/lyleclip/releases/tag/windows-v{version}"));

    /// <summary>接下来的一次联网读到这个版本(null 表示列表里没有这个平台的发布);用完最后一个结果后一直重复它。</summary>
    public void Succeeds(string? version)
    {
        lock (_gate) _outcomes.Add(() => version is null ? null : Release(version));
    }

    public void Fails(Exception? error = null)
    {
        lock (_gate) _outcomes.Add(() => throw error ?? new UpdateCheckException("offline"));
    }

    public void FinishHeldFetches() => _held.TrySetResult();

    public UpdateViewModel Create(string? current = "0.1.1")
    {
        var model = new UpdateViewModel(
            current is null ? null : Version(current),
            Settings,
            LastCheck,
            Fetch,
            url =>
            {
                lock (_gate) _opened.Add(url);
            },
            Clock,
            Delay);
        _models.Add(model);
        return model;
    }

    /// <summary>等后台的循环走到预期的一步;只在循环里的异步等待之后才需要,同步走完的步骤直接断言。</summary>
    public static async Task EventuallyAsync(Func<bool> condition, string expectation)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Timed out waiting until {expectation}");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    public void Dispose()
    {
        _held.TrySetResult();
        foreach (var model in _models) model.Dispose();
        _culture.Dispose();
        _space.Dispose();
    }

    private async Task<ReleaseInfo?> Fetch(CancellationToken cancellation)
    {
        var index = Interlocked.Increment(ref _fetches) - 1;
        Func<ReleaseInfo?> outcome;
        lock (_gate)
        {
            if (_outcomes.Count == 0) throw new InvalidOperationException("The test configured no outcome for the fetch");
            outcome = _outcomes[Math.Min(index, _outcomes.Count - 1)];
        }
        if (HangsFetches) await Task.Delay(Timeout.Infinite, cancellation);
        if (HoldsFetches) await _held.Task.WaitAsync(cancellation);
        return outcome();
    }

    private Task Delay(TimeSpan span, CancellationToken cancellation)
    {
        int calls;
        lock (_gate)
        {
            _delays.Add(span);
            calls = _delays.Count;
        }
        return calls <= InstantDelays ? Task.CompletedTask : Task.Delay(Timeout.Infinite, cancellation);
    }
}
