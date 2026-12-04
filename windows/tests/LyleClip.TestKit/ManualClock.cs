namespace LyleClip.TestKit;

/// <summary>由测试推进的时钟,让依赖时间窗口的行为不必真的等待。</summary>
public sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public void Advance(TimeSpan duration) => _now += duration;

    public override DateTimeOffset GetUtcNow() => _now;
}
