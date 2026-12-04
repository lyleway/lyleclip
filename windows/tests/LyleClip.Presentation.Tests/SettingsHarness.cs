using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

/// <summary>落盘到临时目录的设置存储,以及被替换了宿主动作的设置视图模型。动作要先配置,再读取 <see cref="Model"/>。</summary>
internal sealed class SettingsHarness : IDisposable
{
    private readonly TestWorkspace _space = new();
    private readonly UiCulture _culture = UiCulture.Use("en-US");
    private SettingsViewModel? _model;

    public SettingsHarness()
    {
        Store = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
    }

    public SettingsStore Store { get; }

    public SettingsActions Actions { get; } = new();

    public SettingsViewModel Model => _model ??= new SettingsViewModel(Store, Actions);

    /// <summary>设置里的某个快捷键输入框。</summary>
    public ShortcutField Field(HotKeySlot slot) => Model.Shortcuts.Single(field => field.Slot == slot);

    public List<string?> ChangedProperties()
    {
        List<string?> names = [];
        Model.PropertyChanged += (_, args) => names.Add(args.PropertyName);
        return names;
    }

    public void Dispose()
    {
        _model?.Dispose();
        _culture.Dispose();
        _space.Dispose();
    }

    public static AppIdentity App(string id, string name) => new(id, name);
}
