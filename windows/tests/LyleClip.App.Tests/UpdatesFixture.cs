using LyleClip.Core.Updates;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 设置窗口"关于"页用的更新状态:联网与打开浏览器都是替身,由测试决定读到什么。
/// 与产品一样与场景共用同一份设置,所以页面上的开关真的会影响它。
/// </summary>
internal sealed class UpdatesFixture : IDisposable
{
    public UpdatesFixture(Scenario scenario)
    {
        Model = new UpdateViewModel(
            Version("0.1.1"),
            scenario.Settings,
            new LastCheckFile(Path.Combine(scenario.Directory, "last-update-check")),
            _ => Answer(),
            Opened.Add);
    }

    /// <summary>下一次联网怎么回答;默认读到列表里没有这个平台的发布。</summary>
    public Func<Task<ReleaseInfo?>> Answer { get; set; } = static () => Task.FromResult<ReleaseInfo?>(null);

    /// <summary>被交给浏览器打开的页面。</summary>
    public List<Uri> Opened { get; } = [];

    public UpdateViewModel Model { get; }

    public SettingsActions Actions => new() { Updates = Model };

    public static ReleaseInfo Release(string version) =>
        new(Version(version), new Uri($"https://github.com/lyleway/lyleclip/releases/tag/windows-v{version}"));

    public void Dispose() => Model.Dispose();

    private static ReleaseVersion Version(string text) =>
        ReleaseVersion.TryParse(text, out var version) ? version : throw new InvalidOperationException($"'{text}' is not a version");
}
