using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LyleClip.Platform.Clipboard;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>剪贴板查看器:列出剪贴板上每一种数据格式及其内容,帮助理解"复制"实际放了什么。</summary>
internal sealed partial class ClipboardViewerWindow : Window
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly DispatcherTimer _timer = new() { Interval = PollInterval };
    private uint _lastChange;
    private bool _isReading;

    public ClipboardViewerWindow()
    {
        InitializeComponent();
        // 剪贴板内容随时会变;轮询变化计数(一个整数)比反复读取全部数据便宜得多
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            await RefreshAsync();
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private async Task RefreshAsync()
    {
        var change = ClipboardInspector.ChangeCount;
        if (_isReading || change == _lastChange) return;
        _isReading = true;
        try
        {
            // 读取要等剪贴板空闲,图片还要转码,都不能占用界面线程
            var entries = await Task.Run(ClipboardInspector.Read);
            _lastChange = change;
            Show(entries);
        }
        finally
        {
            _isReading = false;
        }
    }

    /// <summary>剪贴板变了之后保持原来选中的格式;它不在了就选第一个。</summary>
    private void Show(IReadOnlyList<ClipboardEntry> entries)
    {
        var selected = (Entries.SelectedItem as EntryRow)?.Entry.Format;
        var rows = entries.Select(entry => new EntryRow(entry)).ToList();
        Entries.ItemsSource = rows;
        Entries.SelectedItem = rows.FirstOrDefault(row => row.Entry.Format == selected) ?? rows.FirstOrDefault();
        ShowDetail((Entries.SelectedItem as EntryRow)?.Entry, isEmpty: rows.Count == 0);
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ShowDetail((Entries.SelectedItem as EntryRow)?.Entry, isEmpty: Entries.Items.Count == 0);

    private void ShowDetail(ClipboardEntry? entry, bool isEmpty)
    {
        var image = entry?.ImagePng is { } png ? Decode(png) : null;
        DetailImage.Source = image;
        DetailImage.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        var text = image is null ? entry?.TextPreview : null;
        DetailText.Text = text ?? "";
        DetailText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        DetailMessage.Text = isEmpty ? Strings.ViewerEmpty : Strings.ViewerBinary;
        DetailMessage.Visibility = image is null && text is null && (isEmpty || entry is not null) ? Visibility.Visible : Visibility.Collapsed;
    }

    private static BitmapImage? Decode(byte[] png)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = new MemoryStream(png);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception error) when (error is NotSupportedException or FileFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>列表里一行:格式名与大小。大小在这里算好,模板里直接绑定。</summary>
    private sealed record EntryRow(ClipboardEntry Entry)
    {
        public string Format => Entry.Format;

        public string Size => UiText.ByteSize(Entry.ByteCount);
    }
}
