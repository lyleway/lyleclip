using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public class ClassifierTests
{
    public static TheoryData<string> CodeSamples { get; } =
    [
        "def hello_world():\n    print(\"Hello, World!\")",
        "import UIKit\n\nclass A: UIViewController {\n    override func viewDidLoad() {\n        super.viewDidLoad()\n    }\n}",
        "const x = 1;\nfunction f(a, b) {\n  return a + b;\n}",
        "{\"a\": 1, \"b\": [1, 2, 3]}",
        "<div class=\"a\">\n  <span>hi</span>\n</div>",
        "SELECT id, name FROM users WHERE id = 1;",
        "#include <stdio.h>\nint main() {\n  return 0;\n}",
    ];

    public static TheoryData<string> ProseSamples { get; } =
    [
        "Hello, this is a simple text message....",
        "Your feedback is crucial to us, so please feel free to contact us at any time.",
        "return to sender",
        "class of 2019 reunion",
        "今天下午三点开会,请带上电脑。",
        "Dear [Recipient's Name],\n\nI hope this email finds you well.",
        "Meeting notes:\n- buy milk\n- call Bob",
        "see you at 5pm (or later)",
        "foo(bar) is a function name",
    ];

    public static TheoryData<string> LongUnbrokenSamples { get; } =
    [
        new string('x', 8_000),
        string.Concat(Enumerable.Repeat("deadbeef", 1_000)),
        string.Concat(Enumerable.Repeat("0123456789", 800)),
    ];

    [Theory]
    [MemberData(nameof(CodeSamples))]
    public void DetectsCode(string sample) => Assert.Equal(ClipKind.Code, ContentClassifier.Classify(sample));

    [Theory]
    [MemberData(nameof(ProseSamples))]
    public void KeepsProseAsText(string sample) => Assert.Equal(ClipKind.Text, ContentClassifier.Classify(sample));

    /// <summary>采集在界面线程上执行,分类耗时若随单词长度平方增长,复制一串长哈希或 DNA 序列就会冻结整个应用。</summary>
    [Theory]
    [MemberData(nameof(LongUnbrokenSamples))]
    public void ClassifiesLongUnbrokenTextQuickly(string sample)
    {
        var kind = ClipKind.Code;
        var cost = CpuTime.Of(() => kind = ContentClassifier.Classify(sample));
        Assert.Equal(ClipKind.Text, kind);
        Assert.True(cost < 1, $"classification took {cost:F2}s of CPU");
    }

    [Fact]
    public void BoundsWorkAcrossSeveralLongLines()
    {
        var sample = string.Join('\n', Enumerable.Repeat(new string('x', 5_000), 3));
        var cost = CpuTime.Of(() => ContentClassifier.Classify(sample));
        Assert.True(cost < 1, $"classification took {cost:F2}s of CPU");
    }

    [Fact]
    public void ClassifiesOverlongCodeLineByItsHead()
    {
        var minified = "function f(a,b){return a+b;}" + string.Concat(Enumerable.Repeat("var x=1;", 2_000));
        Assert.Equal(ClipKind.Code, ContentClassifier.Classify(minified));
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://localhost:3000/path?q=1")]
    [InlineData("mailto:a@b.com")]
    [InlineData("  https://a.com/x  ")]
    public void DetectsLinks(string sample) => Assert.Equal(ClipKind.Link, ContentClassifier.Classify(sample));

    [Theory]
    [InlineData("https://")]
    [InlineData("hello world")]
    [InlineData("see https://a.com")]
    [InlineData("ftp:/broken")]
    public void RejectsNonLinks(string sample) => Assert.NotEqual(ClipKind.Link, ContentClassifier.Classify(sample));

    [Fact]
    public void ParsesHexColorChannels()
    {
        var color = ColorParser.Parse("#5F2EEA");
        Assert.NotNull(color);
        Assert.Equal(95.0 / 255, color.Value.Red, 1e-9);
        Assert.Equal(46.0 / 255, color.Value.Green, 1e-9);
        Assert.Equal(234.0 / 255, color.Value.Blue, 1e-9);
        Assert.Equal(1, color.Value.Alpha);
    }

    [Fact]
    public void ExpandsShortHexAndReadsAlpha()
    {
        Assert.Equal(new RgbaColor(1, 1, 1, 1), ColorParser.Parse("#fff"));
        var translucent = ColorParser.Parse("#00000080");
        Assert.NotNull(translucent);
        Assert.Equal(128.0 / 255, translucent.Value.Alpha, 1e-9);
        Assert.NotNull(ColorParser.Parse("#f008"));
    }

    [Fact]
    public void ParsesFunctionalNotation()
    {
        var color = ColorParser.Parse("rgba(95, 46, 234, 0.5)");
        Assert.NotNull(color);
        Assert.Equal(95.0 / 255, color.Value.Red, 1e-9);
        Assert.Equal(0.5, color.Value.Alpha);
        Assert.NotNull(ColorParser.Parse("RGB(1 2 3)"));
    }

    [Theory]
    [InlineData("#GGG")]
    [InlineData("123456")]
    [InlineData("#12345")]
    [InlineData("rgb(300, 0, 0)")]
    [InlineData("color: #fff")]
    [InlineData("#")]
    [InlineData("rgba(1,2,3,2)")]
    public void RejectsInvalidColors(string sample) => Assert.Null(ColorParser.Parse(sample));

    [Theory]
    [InlineData("#ffffff", true)]
    [InlineData("#ffff00", true)]
    [InlineData("#000000", false)]
    [InlineData("#0000ff", false)]
    [InlineData("#5F2EEA", false)]
    [InlineData("#000000", true, 0.2)]
    [InlineData("#000000", false, 0.9)]
    public void TextOnAColorUsesWhicheverContrastsMore(string value, bool prefersDark, double? alpha = null)
    {
        var parsed = ColorParser.Parse(value)!.Value;
        var color = alpha is { } opacity ? parsed with { Alpha = opacity } : parsed;
        Assert.Equal(prefersDark, color.PrefersDarkText);
    }

    [Fact]
    public void ColorTakesPrecedenceOverOtherKinds() => Assert.Equal(ClipKind.Color, ContentClassifier.Classify("#5F2EEA"));
}
