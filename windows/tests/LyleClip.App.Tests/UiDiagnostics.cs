using System.Diagnostics;
using System.Text;

namespace LyleClip.App.Tests;

/// <summary>
/// 收集 WPF 自己的诊断:绑定路径写错、资源键不存在。这类错误界面不会报出来,控件只是显示成空白、文字颜色变成默认值,
/// 所以要靠这个监听器让它们在测试里现形。
/// </summary>
internal sealed class UiDiagnostics : TraceListener
{
    private static readonly UiDiagnostics Instance = Install();

    private readonly Lock _gate = new();
    private readonly StringBuilder _line = new();
    private readonly List<string> _entries = [];

    private static UiDiagnostics Install()
    {
        var listener = new UiDiagnostics();
        PresentationTraceSources.Refresh();
        foreach (var source in new[] { PresentationTraceSources.DataBindingSource, PresentationTraceSources.ResourceDictionarySource })
        {
            source.Listeners.Add(listener);
            source.Switch.Level = SourceLevels.Warning;
        }
        return listener;
    }

    /// <summary>丢弃此前收集的诊断,从现在开始重新收集。</summary>
    public static void Clear()
    {
        lock (Instance._gate) Instance._entries.Clear();
    }

    public static void AssertNone()
    {
        string[] entries;
        lock (Instance._gate) entries = [.. Instance._entries];
        Assert.True(entries.Length == 0, $"WPF reported {entries.Length} problem(s) in the user interface:{Environment.NewLine}{string.Join(Environment.NewLine, entries)}");
    }

    public override void Write(string? message)
    {
        lock (_gate) _line.Append(message);
    }

    public override void WriteLine(string? message)
    {
        lock (_gate)
        {
            _entries.Add(_line.Append(message).ToString());
            _line.Clear();
        }
    }
}
