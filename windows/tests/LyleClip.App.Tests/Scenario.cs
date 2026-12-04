using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LyleClip.App.Imaging;
using LyleClip.App.Panel;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 一套带样例数据的运行环境:落盘的库、设置、面板模型,以及卡片绘制用的共享对象。
/// 样例覆盖每一种内容类型,长度从一个词到一整段,界面的各种排版情况都能在截图里看到。
/// </summary>
internal sealed class Scenario : IDisposable
{
    public const string LongText =
        "Meeting notes — Windows release.\n\n"
        + "The clipboard history should feel instant: opening the panel, searching and pasting must never wait for the database. "
        + "Everything is stored locally; nothing leaves this computer. Pinned items stay on top, and smart lists collect items by rules "
        + "such as the source application or the kind of content.\n\n"
        + "Open questions: (1) default shortcut conflicts with other tools, (2) how the panel behaves on a second monitor, "
        + "(3) whether the OCR language packs are installed on a fresh Windows 11 machine.";

    public const string CodeText = "func greet(name: String) -> String {\n    let message = \"Hello, \\(name)!\"\n    return message\n}";

    private readonly TestWorkspace _space = new();

    public Scenario()
    {
        Store = _space.OpenOnDisk();
        Settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
        Model = new PanelViewModel(Store, Settings, refresh => Wpf.Dispatcher.InvokeAsync(refresh));
        Icons = new AppIconStore(Path.Combine(_space.Directory, "app-icons"));
        Services = new CardServices(Model, Icons, new FileIcons(), new ThumbnailCache());
    }

    public ClipStore Store { get; }

    public SettingsStore Settings { get; }

    public PanelViewModel Model { get; }

    public AppIconStore Icons { get; }

    public CardServices Services { get; }

    public string Directory => _space.Directory;

    /// <summary>每种内容类型各一条,最后存入的最新。</summary>
    public void SeedSamples()
    {
        var folder = System.IO.Directory.CreateDirectory(Path.Combine(Directory, "Project files"));
        var document = Path.Combine(folder.FullName, "Release plan.docx");
        File.WriteAllText(document, "plan");
        var offset = 0;
        DateTimeOffset Next() => Samples.At(offset++ * 60);

        Store.Batch(() =>
        {
            Store.Save(Make.Draft(LongText, source: "winword.exe", date: Next()));
            Store.Save(Make.Draft("https://github.com/lyleway/lyleclip/releases", source: "chrome.exe", date: Next()));
            Store.Save(Make.Draft(CodeText, ClipKind.Code, source: "code.exe", date: Next()));
            Store.Save(Make.Draft("#0F8BFF", ClipKind.Color, source: "figma.exe", date: Next()));
            Store.Save(Make.Draft(string.Join('\n', document, folder.FullName), ClipKind.File, source: "explorer.exe", date: Next()));
            Store.Save(ImageDraft(Next()));
            Store.Save(Make.Draft("hello@example.com", source: "outlook.exe", date: Next()));
            Store.Save(Make.Draft("Thanks!", source: "slack.exe", date: Next()));
        });
        Model.Reload();
    }

    public void Dispose()
    {
        Model.Dispose();
        _space.Dispose();
    }

    private static ClipDraft ImageDraft(DateTimeOffset date)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new LinearGradientBrush(Colors.DeepSkyBlue, Colors.MediumPurple, 45), null, new Rect(0, 0, 640, 400));
            context.DrawEllipse(Brushes.White, null, new Point(320, 200), 90, 90);
        }
        var bitmap = new RenderTargetBitmap(640, 400, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        var data = stream.ToArray();
        return new ClipDraft(ClipKind.Image, "", ClipBuilder.Hash(ClipKind.Image, "sample-image"), date)
        {
            ImageData = data,
            ImageExtension = "png",
            SourceAppId = "snippingtool.exe",
            SourceName = "snippingtool.exe",
        };
    }
}
