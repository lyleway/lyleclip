using System.Collections.ObjectModel;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation;

/// <summary>面板的全部状态与操作,与窗口技术无关。只在界面线程使用。</summary>
public sealed partial class PanelViewModel : ObservableObject, IDisposable
{
    /// <summary>距离已加载列表末尾还剩多少张卡片时就预取下一页,滚动到底之前新内容已经就绪。</summary>
    private const int PrefetchDistance = 30;

    /// <summary>每次重新加载后需要通知界面重读的派生属性。</summary>
    private static readonly string[] ReloadedProperties =
    [
        nameof(Items),
        nameof(Lists),
        nameof(ItemCount),
        nameof(Scope),
        nameof(IsManualListScope),
        nameof(EmptyState),
        nameof(CanReorderItems),
        nameof(CanUndoDelete),
    ];

    private readonly Action<Action> _post;
    private readonly ClipSelection _selection = new();
    private readonly ClipListProjection _projection = new();

    /// <summary>当前已加载的条目上限:接近末尾时按页增长,查询变化时回到第一页。</summary>
    private int _loadedLimit = ItemQuery.PageSize;

    private bool _reloadQueued;
    private IReadOnlyList<ClipItem> _items = [];
    private IReadOnlyList<long> _ids = [];
    private IReadOnlyList<ClipList> _lists = [];
    private int _itemCount;
    private ListScope _scope = ListScope.All;
    private string _searchText = "";
    private bool _isPreviewing;
    private bool _isRecordingPaused;
    private int _lastDeletedCount;
    private bool _isPinned;

    /// <param name="post">把一件事排到界面线程稍后执行。存储在写操作内同步通知变化,延后刷新才不会在写入过程中重入。</param>
    public PanelViewModel(ClipStore store, SettingsStore settings, Action<Action> post)
    {
        Store = store;
        Settings = settings;
        _post = post;
        store.Changed += OnStoreChanged;
        settings.Changed += OnSettingsChanged;
        Reload();
    }

    public ClipStore Store { get; }

    public SettingsStore Settings { get; }

    public PanelActions Actions { get; } = new();

    /// <summary>请求搜索框重新获得焦点。</summary>
    public event Action? SearchFocusRequested;

    public IReadOnlyList<ClipItem> Items => _items;

    /// <summary>界面显示用的行;卡片与紧凑样式一行一张,网格样式一行 <see cref="Columns"/> 张。</summary>
    public ReadOnlyObservableCollection<ClipLine> Lines => _projection.Lines;

    public IReadOnlyList<ClipList> Lists => _lists;

    /// <summary>当前查询下的条目总数,可能多于已加载的条目数。</summary>
    public int ItemCount => _itemCount;

    public ListScope Scope => _scope;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!Set(ref _searchText, value)) return;
            _selection.ClearMarks();
            ResetPaging();
            Reload();
        }
    }

    public bool IsPreviewing
    {
        get => _isPreviewing;
        set => Set(ref _isPreviewing, value);
    }

    public bool IsRecordingPaused
    {
        get => _isRecordingPaused;
        set => Set(ref _isRecordingPaused, value);
    }

    /// <summary>最近一次删除的条目数,供页脚显示"撤销"。撤销、再次唤出面板或清空历史后归零。</summary>
    public int LastDeletedCount
    {
        get => _lastDeletedCount;
        private set
        {
            if (!Set(ref _lastDeletedCount, value)) return;
            NotifyStatusChanged();
        }
    }

    /// <summary>固定后面板留在屏幕上:点击别处、粘贴、拷贝都不会收起它,直到取消固定。不持久化,每次启动都是未固定。</summary>
    public bool IsPinned
    {
        get => _isPinned;
        private set => Set(ref _isPinned, value);
    }

    public ListStyle ListStyle => Settings.Current.ListStyle;

    /// <summary>一行几张卡片。方向键也据此移动。</summary>
    public int Columns => ListStyle == ListStyle.Grid ? 2 : 1;

    public bool CanUndoDelete => Store.HasTrash;

    public void Dispose()
    {
        Store.Changed -= OnStoreChanged;
        Settings.Changed -= OnSettingsChanged;
    }

    // MARK: - 数据

    public void Reload()
    {
        try
        {
            var lists = Store.Lists();
            var scope = Refreshed(_scope, lists);
            var query = new ItemQuery { Search = _searchText, Scope = scope, Limit = _loadedLimit };
            Apply(lists, scope, Store.Items(query), Store.Count(query));
        }
        catch (SqlException error)
        {
            Log.Error("Reloading the list failed", error);
        }
    }

    public void ShowScope(ListScope scope)
    {
        _scope = scope;
        _selection.Select(null);
        ResetPaging();
        Reload();
    }

    /// <summary>Ctrl+Tab / Ctrl+Shift+Tab:按标签栏的顺序(全部 → 各列表)循环切换,首尾相接。没有列表时无事可做。</summary>
    public void CycleScope(int offset)
    {
        if (_lists.Count == 0) return;
        List<ListScope> scopes = [ListScope.All, .. _lists.Select(ListScope.Of)];
        var current = Math.Max(scopes.IndexOf(_scope), 0);
        ShowScope(scopes[((current + offset) % scopes.Count + scopes.Count) % scopes.Count]);
    }

    /// <summary>
    /// 可见卡片的下标接近已加载列表末尾,且库里还有更多条目时,追加一页。
    /// 重复调用是安全的:追加后末尾离得更远,不会再次触发。
    /// </summary>
    public void LoadMoreIfNeeded(int visibleIndex)
    {
        if (visibleIndex < _items.Count - PrefetchDistance || _items.Count >= _itemCount) return;
        _loadedLimit += ItemQuery.PageSize;
        Reload();
    }

    /// <summary>每次唤出面板:先采集剪贴板,清空搜索、选中第一条、请求搜索框焦点。保留上次查看的列表。</summary>
    public void PrepareForShow()
    {
        Actions.CaptureClipboard();
        ResetPaging();
        SearchText = "";
        IsPreviewing = false;
        LastDeletedCount = 0;
        _selection.Select(null);
        Reload();
        RequestSearchFocus();
    }

    public void RequestSearchFocus() => SearchFocusRequested?.Invoke();

    public void TogglePin() => IsPinned = !IsPinned;

    // MARK: - Private

    private void ResetPaging() => _loadedLimit = ItemQuery.PageSize;

    /// <summary>列表可能被编辑过(改名、改规则),用库里最新的一份替换当前范围;列表已被删除则回到"全部"。</summary>
    private static ListScope Refreshed(ListScope scope, IReadOnlyList<ClipList> lists)
    {
        if (scope is not ListScope.ListOnly current) return scope;
        return lists.FirstOrDefault(list => list.Id == current.List.Id) is { } fresh ? ListScope.Of(fresh) : ListScope.All;
    }

    private void Apply(IReadOnlyList<ClipList> lists, ListScope scope, IReadOnlyList<ClipItem> items, int count)
    {
        _lists = lists;
        _scope = scope;
        _items = items;
        _ids = [.. items.Select(item => item.Id)];
        _itemCount = count;
        _selection.Prune(_ids);
        if (items.Count == 0) IsPreviewing = false;
        _projection.Update(items, Columns, _selection);
        foreach (var property in ReloadedProperties) Raise(property);
        NotifySelectionChanged();
    }

    private void OnStoreChanged()
    {
        if (_reloadQueued) return;
        _reloadQueued = true;
        _post(() =>
        {
            _reloadQueued = false;
            Reload();
        });
    }

    private void OnSettingsChanged(AppSettings previous)
    {
        if (previous.ListStyle == ListStyle) return;
        _projection.Update(_items, Columns, _selection);
        Raise(nameof(ListStyle));
        Raise(nameof(Columns));
    }

    /// <summary>执行一次存储操作,失败只记日志;返回是否成功,调用方据此决定要不要继续后续步骤。</summary>
    private static bool Run(string action, Action body)
    {
        try
        {
            body();
            return true;
        }
        catch (Exception error) when (error is SqlException or IOException or UnauthorizedAccessException)
        {
            Log.Error($"{action} failed", error);
            return false;
        }
    }
}
