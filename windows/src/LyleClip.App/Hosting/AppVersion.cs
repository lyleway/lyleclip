using System.Reflection;
using LyleClip.Core.Updates;

namespace LyleClip.App.Hosting;

/// <summary>本程序的版本号,定义在 windows/Directory.Build.props。</summary>
internal static class AppVersion
{
    public static string Text { get; } = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    /// <summary>用来和新发布比较的版本号;读不出合法的版本号时为 null。</summary>
    public static ReleaseVersion? Release => ReleaseVersion.TryParse(Text, out var version) ? version : null;
}
