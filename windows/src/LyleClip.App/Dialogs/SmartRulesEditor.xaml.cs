using System.Windows.Controls;

namespace LyleClip.App.Dialogs;

/// <summary>智能列表的条件部分:"满足全部 / 任一条件"加上一组条件行。DataContext 是 <see cref="Presentation.SmartListEditorModel"/>。</summary>
internal sealed partial class SmartRulesEditor : UserControl
{
    public SmartRulesEditor() => InitializeComponent();
}
