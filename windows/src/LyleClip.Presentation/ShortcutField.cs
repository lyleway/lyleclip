using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>设置里的一个快捷键输入框:显示当前组合键,点击后录制新的。</summary>
public sealed class ShortcutField : ObservableObject
{
    private readonly SettingsStore _settings;
    private bool _isRecording;
    private string? _message;
    private bool _isUnavailable;

    internal ShortcutField(HotKeySlot slot, SettingsStore settings)
    {
        Slot = slot;
        _settings = settings;
    }

    public HotKeySlot Slot { get; }

    public string Title => UiText.HotKeySlotName(Slot);

    /// <summary>可选的快捷键允许清除;唤出面板的两个必须有值。</summary>
    public bool IsClearable => !Slot.IsRequired();

    public HotKeySpec? Spec => _settings.Current.Get(Slot);

    public bool IsRecording
    {
        get => _isRecording;
        set
        {
            if (!Set(ref _isRecording, value)) return;
            if (value) Message = null;
            Raise(nameof(ButtonText));
        }
    }

    /// <summary>输入框上的文字:录制时提示按键,否则显示当前组合键。</summary>
    public string ButtonText => IsRecording ? Strings.ShortcutTypePrompt : Spec is { } spec ? HotKeyDisplay.Format(spec) : Strings.ShortcutNotSet;

    /// <summary>组合键已被应用内别的快捷键占用时的说明;没有问题时为 null。</summary>
    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>快捷键已设置,但向系统注册没有成功:被 Windows 或别的程序占用。</summary>
    public bool IsUnavailable
    {
        get => _isUnavailable;
        internal set
        {
            if (Set(ref _isUnavailable, value)) Raise(nameof(UnavailableMessage));
        }
    }

    public string? UnavailableMessage => IsUnavailable && Spec is { } spec ? UiText.Format(Strings.ShortcutInUse, HotKeyDisplay.Format(spec)) : null;

    /// <summary>录制时的一次按键。返回值告诉界面这次按键的结果:继续等待(被拒绝)还是结束录制。</summary>
    public HotKeyRecording Capture(uint virtualKey, HotKeyModifiers modifiers)
    {
        var (result, spec) = HotKeyRecorder.Capture(virtualKey, modifiers, Spec, IsClearable, IsTaken);
        switch (result)
        {
            case HotKeyRecording.Accepted:
                Apply(spec);
                break;
            case HotKeyRecording.Cleared:
                Apply(null);
                break;
            case HotKeyRecording.Cancelled:
                IsRecording = false;
                break;
            case HotKeyRecording.Rejected:
                RejectWithReason(new HotKeySpec(virtualKey, modifiers));
                break;
            default:
                throw new InvalidOperationException($"Unknown recording result {result}");
        }
        return result;
    }

    internal void Refresh()
    {
        Raise(nameof(Spec));
        Raise(nameof(ButtonText));
        Raise(nameof(UnavailableMessage));
    }

    private bool IsTaken(HotKeySpec spec) => _settings.Current.AssignedHotKeys.Contains(spec);

    private void Apply(HotKeySpec? spec)
    {
        Message = null;
        _settings.Update(settings => settings.With(Slot, spec));
        IsRecording = false;
    }

    /// <summary>缺修饰键的按键只是还没按完,不必责备;与别的快捷键重复才说明原因。</summary>
    private void RejectWithReason(HotKeySpec candidate) =>
        Message = IsTaken(candidate) ? UiText.Format(Strings.ShortcutTaken, HotKeyDisplay.Format(candidate)) : null;
}
