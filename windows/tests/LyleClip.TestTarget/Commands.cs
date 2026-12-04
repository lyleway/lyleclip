using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LyleClip.TestTarget;

/// <summary>按名字改写剪贴板,模拟别的应用的各种复制行为。</summary>
internal static class Commands
{
    /// <summary>返回值是命令的结果文本(只有查询类命令有),写入 <c>result.txt</c>。</summary>
    public static string Execute(string name, string argument)
    {
        switch (name)
        {
            case "copy-text":
                Set(new DataObject(DataFormats.UnicodeText, argument));
                break;
            case "copy-text-flushed":
                Set(new DataObject(DataFormats.UnicodeText, argument), flush: true);
                break;
            case "copy-text-flushed-after":
                return FlushedAfterPause(argument);
            case "copy-rich":
                Set(Rich(argument));
                break;
            case "copy-secret":
                Set(Secret(exclude: true, historyAllowed: false));
                break;
            case "copy-history-disabled":
                Set(Secret(exclude: false, historyAllowed: false));
                break;
            case "copy-image":
                Set(Image());
                break;
            case "copy-files":
                Set(Files(argument));
                break;
            case "describe-clipboard":
                return Describe();
            case "describe-journal":
                return Journal.Text;
        }
        return "";
    }

    /// <summary>
    /// 先声明剪贴板内容,被别的事占住一阵,再把数据整体刷新进去:应用在这两步之间耽搁一会儿是常有的事(第一次调用时的即时编译、
    /// 垃圾回收、界面忙)。<paramref name="argument"/> 形如 <c>等法:毫秒:文本</c>,等法见 <see cref="Pause"/>。
    /// 刷新不重试,被挡住的失败原样回传。返回 "耗时毫秒;结果"。
    /// </summary>
    private static string FlushedAfterPause(string argument)
    {
        var parts = argument.Split(':', 3);
        var started = Stopwatch.GetTimestamp();
        var outcome = "ok";
        try
        {
            System.Windows.Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, parts[2]), copy: false);
            Pause(parts[0], int.Parse(parts[1], CultureInfo.InvariantCulture));
            System.Windows.Clipboard.Flush();
        }
        catch (COMException error)
        {
            outcome = $"clipboard failed: {error.HResult:X}";
        }
        return string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0};{outcome}");
    }

    /// <summary>
    /// 三种被占住的方式:<c>sleep</c> 线程在睡,<c>spin</c> 线程在算、不处理消息,<c>pump</c> 线程在空转消息循环(界面空闲)。
    /// </summary>
    private static void Pause(string how, int milliseconds)
    {
        var started = Stopwatch.GetTimestamp();
        switch (how)
        {
            case "sleep":
                Thread.Sleep(milliseconds);
                break;
            case "spin":
                while (Stopwatch.GetElapsedTime(started).TotalMilliseconds < milliseconds)
                {
                }
                break;
            case "pump":
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Normal, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
                Dispatcher.PushFrame(frame);
                timer.Stop();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(how), how, "Unknown way of being busy");
        }
    }

    private static string Escape(string value) => value.Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>以一个普通应用(WPF)的视角读剪贴板:它能不能读出文本、HTML、图片和文件,是不是预期的内容。</summary>
    private static string Describe()
    {
        var lines = new List<string>
        {
            "text=" + Escape(System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : "-"),
            "html=" + Escape(System.Windows.Clipboard.GetData(DataFormats.Html) as string ?? "-"),
            "rtf=" + Escape(System.Windows.Clipboard.GetData(DataFormats.Rtf) as string ?? "-"),
            "files=" + (System.Windows.Clipboard.ContainsFileDropList() ? string.Join('|', System.Windows.Clipboard.GetFileDropList().Cast<string>()) : "-"),
        };
        if (System.Windows.Clipboard.ContainsImage() && System.Windows.Clipboard.GetImage() is { } image)
        {
            var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
            converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
            lines.Add($"image={converted.PixelWidth}x{converted.PixelHeight};first={string.Join(',', pixels[..4])};last={string.Join(',', pixels[^4..])}");
        }
        else
        {
            lines.Add("image=-");
        }
        return string.Join('\n', lines);
    }

    private static DataObject Rich(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        data.SetData(DataFormats.Html, HtmlFormat($"<b>{text}</b>"));
        data.SetData(DataFormats.Rtf, $@"{{\rtf1\ansi {text}}}");
        return data;
    }

    /// <summary>WPF 的 <c>DataFormats.Html</c> 要求调用方自己给出带偏移头的 CF_HTML 文本。测试内容都是 ASCII,字符数即字节数。</summary>
    private static string HtmlFormat(string fragment)
    {
        const string Prefix = "<html><body><!--StartFragment-->";
        const string Suffix = "<!--EndFragment--></body></html>";
        static string Header(int startHtml, int endHtml, int startFragment, int endFragment) =>
            string.Create(CultureInfo.InvariantCulture, $"Version:0.9\r\nStartHTML:{startHtml:D10}\r\nEndHTML:{endHtml:D10}\r\nStartFragment:{startFragment:D10}\r\nEndFragment:{endFragment:D10}\r\n");
        var headerLength = Header(0, 0, 0, 0).Length;
        var startFragment = headerLength + Prefix.Length;
        var endFragment = startFragment + fragment.Length;
        return Header(headerLength, endFragment + Suffix.Length, startFragment, endFragment) + Prefix + fragment + Suffix;
    }

    private static DataObject Secret(bool exclude, bool historyAllowed)
    {
        var data = new DataObject();
        data.SetText("s3cret-value");
        if (exclude) data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(BitConverter.GetBytes(1)));
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(historyAllowed ? 1 : 0)));
        return data;
    }

    /// <summary>4×2 像素:左半红、右半蓝,测试据此核对解码后的颜色。</summary>
    private static DataObject Image()
    {
        var pixels = new byte[4 * 2 * 4];
        for (var index = 0; index < 8; index++)
        {
            var isLeft = index % 4 < 2;
            pixels[index * 4] = (byte)(isLeft ? 0 : 255);
            pixels[index * 4 + 2] = (byte)(isLeft ? 255 : 0);
            pixels[index * 4 + 3] = 255;
        }
        var data = new DataObject();
        data.SetImage(BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgra32, null, pixels, 16));
        return data;
    }

    private static DataObject Files(string paths)
    {
        var list = new System.Collections.Specialized.StringCollection();
        list.AddRange(paths.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var data = new DataObject();
        data.SetFileDropList(list);
        return data;
    }

    /// <summary>
    /// 剪贴板可能被别的程序短暂占用,重试几次。<paramref name="flush"/> 为 true 时把数据整体刷新到系统剪贴板,
    /// 效果是一次复制触发两次剪贴板变化(设置一次、刷新一次),不少应用就是这样工作的;默认按需提供数据,一次变化。
    /// </summary>
    private static void Set(DataObject data, bool flush = false)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(data, copy: flush);
                return;
            }
            catch (COMException) when (attempt < 20)
            {
                Thread.Sleep(50);
            }
        }
    }
}
