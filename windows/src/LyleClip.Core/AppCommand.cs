namespace LyleClip.Core;

/// <summary>可以从命令行或另一个正在运行的实例下发给应用的命令,方便快捷方式、AutoHotkey、任务计划程序触发。</summary>
public enum AppCommand
{
    Show,
    ShowCursor,
    Toggle,
    Settings,
    Viewer,

    /// <summary>暂停与继续各自独立、可重复执行:自动化里"确保处于某个状态"不必先查询当前状态。</summary>
    Pause,
    Resume,
}

public static class AppCommands
{
    private const string UrlPrefix = "lyleclip://";
    private const string OptionPrefix = "--";

    private static readonly (AppCommand Command, string Name)[] Names =
    [
        (AppCommand.Show, "show"),
        (AppCommand.ShowCursor, "show-cursor"),
        (AppCommand.Toggle, "toggle"),
        (AppCommand.Settings, "settings"),
        (AppCommand.Viewer, "viewer"),
        (AppCommand.Pause, "pause"),
        (AppCommand.Resume, "resume"),
    ];

    public static string Name(this AppCommand command) => Names.Single(entry => entry.Command == command).Name;

    /// <summary>接受 <c>--show-cursor</c> 与 <c>lyleclip://show-cursor</c> 两种写法,不区分大小写;无法识别时为 null。</summary>
    public static AppCommand? Parse(string argument)
    {
        var name = argument.StartsWith(UrlPrefix, StringComparison.OrdinalIgnoreCase) ? argument[UrlPrefix.Length..].TrimEnd('/')
            : argument.StartsWith(OptionPrefix, StringComparison.Ordinal) ? argument[OptionPrefix.Length..]
            : null;
        return Names.Where(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)).Select(entry => (AppCommand?)entry.Command).FirstOrDefault();
    }

    /// <summary>命令行里第一个可识别的命令。</summary>
    public static AppCommand? FromArguments(IEnumerable<string> arguments) => arguments.Select(Parse).FirstOrDefault(command => command is not null);
}
