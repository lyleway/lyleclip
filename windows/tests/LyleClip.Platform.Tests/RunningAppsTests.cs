using LyleClip.Platform.Shell;

namespace LyleClip.Platform.Tests;

public class RunningAppsTests
{
    [Fact]
    public Task ListsOtherProgramsWindowsOncePerProgramSortedByName() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();

        var apps = RunningApps.List();

        var found = Assert.Single(apps, app => app.Id == TargetApp.ExecutableName);
        Assert.Contains("TestTarget", found.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(apps.Count, apps.Select(app => app.Id).Distinct().Count());
        Assert.Equal(apps.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase), apps);
        Assert.DoesNotContain(apps, app => app.Id == Path.GetFileName(Environment.ProcessPath)?.ToLowerInvariant());
    });
}
