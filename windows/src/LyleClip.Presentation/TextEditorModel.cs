using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>文本编辑器:新建文本剪贴要求有实际内容并在大小限制之内,编辑已有文本只要求不为空。</summary>
public sealed class TextEditorModel : ObservableObject
{
    private readonly Func<string, bool> _canSave;
    private string _text;

    private TextEditorModel(string text, Func<string, bool> canSave)
    {
        _text = text;
        _canSave = canSave;
    }

    public static TextEditorModel ForNewClip() => new("", static text => ClipBuilder.Draft(text) is not null);

    public static TextEditorModel ForExistingText(string text) => new(text, static text => text.Length > 0);

    public string Text
    {
        get => _text;
        set
        {
            if (!Set(ref _text, value)) return;
            Raise(nameof(CanSave));
        }
    }

    public bool CanSave => _canSave(_text);
}
