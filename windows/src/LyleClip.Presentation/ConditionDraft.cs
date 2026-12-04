using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

public enum ConditionField
{
    CreationDate,
    SourceApp,
    ContentType,
    TextContains,
    FileExtension,
}

/// <summary>
/// 智能列表编辑器里的一行条件。各字段的取值分开保存,切换字段再切回来不会丢失已经填的内容。
/// </summary>
public sealed class ConditionDraft : ObservableObject
{
    private ConditionField _field;
    private DatePeriod _period = DatePeriod.Today;
    private string _appId = "";
    private ClipKind _kind = ClipKind.Text;
    private string _text = "";

    public ConditionDraft()
    {
    }

    public ConditionDraft(SmartCondition condition)
    {
        switch (condition)
        {
            case SmartCondition.CreationDate date: (_field, _period) = (ConditionField.CreationDate, date.Period); break;
            case SmartCondition.SourceApp app: (_field, _appId) = (ConditionField.SourceApp, app.AppId); break;
            case SmartCondition.ContentType type: (_field, _kind) = (ConditionField.ContentType, type.Kind); break;
            case SmartCondition.TextContains contains: (_field, _text) = (ConditionField.TextContains, contains.Text); break;
            case SmartCondition.FileExtension extension: (_field, _text) = (ConditionField.FileExtension, extension.Extension); break;
            default: throw new ArgumentOutOfRangeException(nameof(condition));
        }
    }

    public static IReadOnlyList<ConditionField> Fields { get; } = Enum.GetValues<ConditionField>();

    public static IReadOnlyList<DatePeriod> Periods { get; } = Enum.GetValues<DatePeriod>();

    public static IReadOnlyList<ClipKind> Kinds { get; } = Enum.GetValues<ClipKind>();

    public ConditionField Field
    {
        get => _field;
        set
        {
            if (!Set(ref _field, value)) return;
            Raise(nameof(Condition));
        }
    }

    public DatePeriod Period
    {
        get => _period;
        set => SetValue(ref _period, value);
    }

    public string AppId
    {
        get => _appId;
        set => SetValue(ref _appId, value);
    }

    public ClipKind Kind
    {
        get => _kind;
        set => SetValue(ref _kind, value);
    }

    /// <summary>"文本包含"与"文件扩展名"共用这一个输入框,各自的取值在切换字段后仍保留。</summary>
    public string Text
    {
        get => _text;
        set => SetValue(ref _text, value);
    }

    /// <summary>条件尚未填完整(没选应用、没输入文字)时为 null,保存时被忽略。</summary>
    public SmartCondition? Condition => _field switch
    {
        ConditionField.CreationDate => new SmartCondition.CreationDate(_period),
        ConditionField.SourceApp => _appId.Length == 0 ? null : new SmartCondition.SourceApp(_appId),
        ConditionField.ContentType => new SmartCondition.ContentType(_kind),
        ConditionField.TextContains => _text.Length == 0 ? null : new SmartCondition.TextContains(_text),
        ConditionField.FileExtension => _text.Length == 0 ? null : new SmartCondition.FileExtension(_text),
        _ => throw new InvalidOperationException($"Unknown field {_field}"),
    };

    private void SetValue<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (Set(ref field, value, property)) Raise(nameof(Condition));
    }
}
