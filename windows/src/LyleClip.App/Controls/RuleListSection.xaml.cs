using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LyleClip.App.Controls;

/// <summary>忽略规则里的一组文字条目:已有条目列表,加一个输入框添加新的。增删的落地由使用方通过事件完成。</summary>
internal sealed partial class RuleListSection : UserControl
{
    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IEnumerable<string>), typeof(RuleListSection), new PropertyMetadata(null, OnItemsChanged));

    public RuleListSection() => InitializeComponent();

    public event Action<string>? AddRequested;

    public event Action<string>? RemoveRequested;

    public IEnumerable<string>? Items
    {
        get => (IEnumerable<string>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public string Title
    {
        set => TitleText.Text = value;
    }

    public string Hint
    {
        set => HintText.Text = value;
    }

    public string PlaceholderText
    {
        set => Placeholder.Text = value;
    }

    /// <summary>输入内容能不能添加(非空、不重复、格式合法)。</summary>
    public Func<string, bool> CanAdd { get; set; } = static draft => draft.Trim().Length > 0;

    /// <summary>输入内容的格式有误,需要提示用户;只有正则这类有格式要求的条目用得上。</summary>
    public Func<string, bool> IsInvalid { get; set; } = static _ => false;

    private static void OnItemsChanged(DependencyObject section, DependencyPropertyChangedEventArgs e)
    {
        var target = (RuleListSection)section;
        target.Rules.ItemsSource = (IEnumerable<string>?)e.NewValue;
        // 条目增减后"是否重复"的判断结果变了
        target.Refresh();
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var draft = Input.Text;
        Placeholder.Visibility = draft.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        AddButton.IsEnabled = CanAdd(draft);
        InvalidText.Visibility = IsInvalid(draft) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        Submit();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Submit();

    private void Submit()
    {
        var draft = Input.Text;
        if (!CanAdd(draft)) return;
        Input.Clear();
        AddRequested?.Invoke(draft);
    }

    private void OnRemove(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke((string)((FrameworkElement)sender).Tag);
}
