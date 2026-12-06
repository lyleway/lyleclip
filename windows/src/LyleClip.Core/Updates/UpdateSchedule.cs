namespace LyleClip.Core.Updates;

/// <summary>自动检查更新的节奏:启动后稍等片刻再查,之后每天一次;没查成功(多半是没联网)就隔一小时再试。</summary>
public static class UpdateSchedule
{
    /// <summary>启动时各项工作还在争抢资源,检查晚几秒对用户毫无影响。</summary>
    public static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// 启动后要等多久才做第一次检查:距上次成功的检查不满一天就等到满一天,但不短于 <see cref="StartupDelay"/>。
    /// 记录的时间在未来(系统时间被改过)时按没查过处理,否则要等到那个时间才会检查。
    /// </summary>
    public static TimeSpan FirstDelay(DateTimeOffset? lastCheck, DateTimeOffset now)
    {
        if (lastCheck is not { } last || last > now) return StartupDelay;
        var untilDue = Interval - (now - last);
        return untilDue > StartupDelay ? untilDue : StartupDelay;
    }
}
