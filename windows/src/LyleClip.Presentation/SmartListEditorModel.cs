using System.Collections.ObjectModel;
using LyleClip.Core;
using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>智能列表编辑器:名称、颜色,以及"满足全部 / 任一条件"的一组条件。</summary>
public sealed class SmartListEditorModel : ListEditorModel
{
    private readonly IReadOnlyList<AppIdentity> _apps;
    private SmartMatch _match;

    /// <param name="list">要编辑的智能列表;null 表示新建。</param>
    /// <param name="apps">历史里出现过的来源应用,供"来源应用"条件选择。</param>
    public SmartListEditorModel(ClipList? list, IReadOnlyList<AppIdentity> apps)
        : base(list?.Name ?? "", list?.Color ?? ListColor.Purple)
    {
        _apps = apps;
        _match = list?.Rules?.Match ?? SmartMatch.All;
        var existing = list?.Rules?.Conditions.Select(condition => new ConditionDraft(condition)).ToList() ?? [];
        Rows = new ObservableCollection<ConditionDraft>(existing.Count > 0 ? existing : [new ConditionDraft()]);
    }

    public static IReadOnlyList<SmartMatch> Matches { get; } = Enum.GetValues<SmartMatch>();

    public SmartMatch Match
    {
        get => _match;
        set => Set(ref _match, value);
    }

    public ObservableCollection<ConditionDraft> Rows { get; }

    /// <summary>最后一行不能删:至少留一行让用户填写。</summary>
    public bool CanRemoveRows => Rows.Count > 1;

    /// <summary>在某一行下面插入一行空白条件。</summary>
    public void AddRowAfter(ConditionDraft row)
    {
        var index = Rows.IndexOf(row);
        Rows.Insert(index < 0 ? Rows.Count : index + 1, new ConditionDraft());
        Raise(nameof(CanRemoveRows));
    }

    public void RemoveRow(ConditionDraft row)
    {
        if (!CanRemoveRows) return;
        Rows.Remove(row);
        Raise(nameof(CanRemoveRows));
    }

    /// <summary>
    /// 某一行"来源应用"可选的应用。已保存的规则可能引用历史里已经没有的应用,
    /// 它仍要出现在选项里,否则选择器会显示空白。
    /// </summary>
    public IReadOnlyList<AppIdentity> AppChoices(ConditionDraft row) =>
        row.AppId.Length == 0 || _apps.Any(app => app.Id == row.AppId) ? _apps : [new AppIdentity(row.AppId, row.AppId), .. _apps];

    /// <summary>保存用的规则:没填完整的条件被忽略。</summary>
    public SmartListRules Rules => new() { Match = _match, Conditions = [.. Rows.Select(row => row.Condition).OfType<SmartCondition>()] };
}
