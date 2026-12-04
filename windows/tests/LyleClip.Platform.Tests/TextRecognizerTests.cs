using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LyleClip.Platform.Ocr;

namespace LyleClip.Platform.Tests;

public sealed class TextRecognizerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"lyleclip-ocr-{Guid.NewGuid():N}");

    public TextRecognizerTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>白底黑字的图,文字靠左上。字号取大,让识别结果不取决于引擎的细微差别。</summary>
    private string RenderText(string text, int width, int height)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 56, Brushes.Black, 1.0);
            context.DrawText(formatted, new Point(24, 16));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.png");
        using var file = File.Create(path);
        encoder.Save(file);
        return path;
    }

    private static void RequireOcr() => Assert.SkipUnless(TextRecognizer.IsAvailable, "This machine has no OCR language installed");

    [Fact]
    public Task ReadsTheTextInAnImage() => UiThread.RunAsync(async () =>
    {
        RequireOcr();
        var path = RenderText("Hello Clipboard 12345", 900, 120);

        var text = await new TextRecognizer().RecognizeAsync(path);

        Assert.NotNull(text);
        Assert.Contains("Hello", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("12345", text, StringComparison.Ordinal);
    });

    [Fact]
    public Task AnImageWithoutTextGivesAnEmptyString() => UiThread.RunAsync(async () =>
    {
        RequireOcr();
        var path = RenderText("", 400, 200);

        Assert.Equal("", await new TextRecognizer().RecognizeAsync(path));
    });

    [Fact]
    public Task AnImageLargerThanTheEngineLimitIsScaledDownAndStillRead() => UiThread.RunAsync(async () =>
    {
        RequireOcr();
        var path = RenderText("Wide picture 777", (int)Windows.Media.Ocr.OcrEngine.MaxImageDimension + 600, 120);

        var text = await new TextRecognizer().RecognizeAsync(path);

        Assert.NotNull(text);
        Assert.Contains("777", text, StringComparison.Ordinal);
    });

    [Fact]
    public Task AMissingOrBrokenFileIsAFailureNotAnException() => UiThread.RunAsync(async () =>
    {
        RequireOcr();
        var recognizer = new TextRecognizer();
        var broken = Path.Combine(_directory, "broken.png");
        await File.WriteAllBytesAsync(broken, [1, 2, 3, 4, 5, 6, 7, 8], TestContext.Current.CancellationToken);

        Assert.Null(await recognizer.RecognizeAsync(Path.Combine(_directory, "missing.png")));
        Assert.Null(await recognizer.RecognizeAsync(broken));
    });

    [Fact]
    public Task TheRecognizerKeepsWorkingForManyImagesAndItsMemoryUseIsRecorded() => UiThread.RunAsync(async () =>
    {
        RequireOcr();
        var recognizer = new TextRecognizer();
        var path = RenderText("Memory check 2024", 3000, 2000);
        GC.Collect();
        var cold = Process.GetCurrentProcess().PrivateMemorySize64;
        await recognizer.RecognizeAsync(path);
        GC.Collect();
        var before = Process.GetCurrentProcess().PrivateMemorySize64;
        var timer = Stopwatch.StartNew();
        var peak = before;

        for (var round = 0; round < 20; round++)
        {
            var text = await recognizer.RecognizeAsync(path);
            Assert.Contains("2024", text ?? "", StringComparison.Ordinal);
            peak = Math.Max(peak, Process.GetCurrentProcess().PrivateMemorySize64);
        }

        GC.Collect();
        var after = Process.GetCurrentProcess().PrivateMemorySize64;
        Measurements.Record("ocr.3000x2000.msPerImage", (timer.ElapsedMilliseconds / 20.0).ToString("F0", CultureInfo.InvariantCulture));
        Measurements.Record("ocr.privateMemoryBeforeFirstImageMB", (cold / 1_048_576).ToString(CultureInfo.InvariantCulture));
        Measurements.Record("ocr.privateMemoryAfterFirstImageMB", (before / 1_048_576).ToString(CultureInfo.InvariantCulture));
        Measurements.Record("ocr.privateMemoryPeakMB", (peak / 1_048_576).ToString(CultureInfo.InvariantCulture));
        Measurements.Record("ocr.privateMemoryAfterMB", (after / 1_048_576).ToString(CultureInfo.InvariantCulture));
        // 20 张之后内存没有随图片数持续增长:允许的余量是几百 MB 的引擎缓存,而不是每张图泄漏一份
        Assert.True(after - before < 400_000_000, $"Private memory grew from {before / 1_048_576} MB to {after / 1_048_576} MB");
    });
}
