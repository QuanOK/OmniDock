using System.IO;
using WebSpike.Core;

namespace WebSpike.Tests;

public class DownloadPathTests
{
    private static string TempAccountDownloadDir() =>
        Path.Combine(Path.GetTempPath(), "WebSpike-Tests-" + Guid.NewGuid().ToString("N"), "downloads", "zalo-1");

    [Theory]
    [InlineData(@"..\..\x.exe", "x.exe")]
    [InlineData(@"C:\Windows\System32\x.dll", "x.dll")]
    [InlineData(@"C:\x", "x")]
    [InlineData(@"/etc/passwd", "passwd")]
    [InlineData("", "download")]
    [InlineData("   ", "download")]
    [InlineData("..", "download")]
    [InlineData(".", "download")]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("NUL", "_NUL")]
    [InlineData("nul.tar.gz", "_nul.tar.gz")]
    [InlineData("PRN.a.b", "_PRN.a.b")]
    [InlineData("COM0.log", "_COM0.log")]
    [InlineData("COM9.zip", "_COM9.zip")]
    [InlineData("LPT0", "_LPT0")]
    [InlineData("COM\u00B9.txt", "_COM\u00B9.txt")]
    [InlineData("COM\u00B2.pdf", "_COM\u00B2.pdf")]
    [InlineData("LPT\u00B3.doc", "_LPT\u00B3.doc")]
    [InlineData("CONIN$.txt", "_CONIN$.txt")]
    [InlineData("CONOUT$", "_CONOUT$")]
    [InlineData("a/b/../c:d*e?f.pdf", "c_d_e_f.pdf")]
    [InlineData("a.txt:stream", "a.txt_stream")]
    [InlineData("a.txt:Zone.Identifier:$DATA", "a.txt_Zone.Identifier_$DATA")]
    [InlineData("doc\u202Etxt.exe", "doctxt.exe")]
    public void BuildSafePath_SanitizesDangerousNamesAndStaysInsideAccountDir(string suggested, string expectedFileName)
    {
        var dir = TempAccountDownloadDir();
        var result = DownloadPath.BuildSafePath(dir, suggested, _ => false);

        Assert.True(SpikeRoot.IsUnder(result, dir));
        var fileName = Path.GetFileName(result);
        Assert.Equal(expectedFileName, fileName);
        Assert.DoesNotContain(":", fileName, StringComparison.Ordinal);
        Assert.DoesNotContain("\u202E", fileName, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildSafePath_Truncates300CharNameTo120KeepingExtension()
    {
        var dir = TempAccountDownloadDir();
        var longName = new string('a', 300) + ".pdf";
        var result = DownloadPath.BuildSafePath(dir, longName, _ => false);

        Assert.True(SpikeRoot.IsUnder(result, dir));
        var fileName = Path.GetFileName(result);
        Assert.True(fileName.Length <= DownloadPath.MaxFileNameLength);
        Assert.EndsWith(".pdf", fileName);
    }

    [Fact]
    public void BuildSafePath_Truncates300CharNameWithoutExtensionTo120()
    {
        var dir = TempAccountDownloadDir();
        var longName = new string('b', 300);
        var result = DownloadPath.BuildSafePath(dir, longName, _ => false);

        Assert.True(SpikeRoot.IsUnder(result, dir));
        var fileName = Path.GetFileName(result);
        Assert.Equal(DownloadPath.MaxFileNameLength, fileName.Length);
    }

    [Fact]
    public void BuildSafePath_AppendsNumberSuffixOnCollision()
    {
        var dir = TempAccountDownloadDir();
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.GetFullPath(Path.Combine(dir, "report.pdf")),
            Path.GetFullPath(Path.Combine(dir, "report (1).pdf")),
        };

        var result = DownloadPath.BuildSafePath(dir, "report.pdf", p => existing.Contains(p));

        Assert.True(SpikeRoot.IsUnder(result, dir));
        Assert.Equal("report (2).pdf", Path.GetFileName(result));
    }

    [Fact]
    public void DownloadPathTracker_ReservesDistinctPathsForConcurrentSameNameDownloads()
    {
        var tracker = new DownloadPathTracker();
        var dir = TempAccountDownloadDir();

        var p1 = tracker.ReservePath("zalo-1", dir, "report.pdf", _ => false);
        var p2 = tracker.ReservePath("zalo-1", dir, "report.pdf", _ => false);
        var p3 = tracker.ReservePath("zalo-1", dir, "report.pdf", _ => false);

        Assert.NotEqual(p1, p2);
        Assert.NotEqual(p2, p3);
        Assert.Equal("report.pdf", Path.GetFileName(p1));
        Assert.Equal("report (1).pdf", Path.GetFileName(p2));
        Assert.Equal("report (2).pdf", Path.GetFileName(p3));

        // Giải phóng p1 (ví dụ bị hủy, chưa tạo file trên đĩa) -> lần sau dùng lại được tên gốc.
        tracker.Release("zalo-1", p1);
        var p4 = tracker.ReservePath("zalo-1", dir, "report.pdf", _ => false);
        Assert.Equal("report.pdf", Path.GetFileName(p4));

        // Nếu p1 đã tồn tại trên đĩa -> không ghi đè, chuyển sang (3).
        var onDisk = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { p1 };
        tracker.Release("zalo-1", p4);
        var p5 = tracker.ReservePath("zalo-1", dir, "report.pdf", p => onDisk.Contains(p));
        Assert.Equal("report (3).pdf", Path.GetFileName(p5));
    }

    [Fact]
    public void DownloadPathTracker_IsolatesReservationsByAccount()
    {
        var tracker = new DownloadPathTracker();
        var dir1 = Path.Combine(Path.GetTempPath(), "WebSpike-Tests-" + Guid.NewGuid().ToString("N"), "downloads", "zalo-1");
        var dir2 = Path.Combine(Path.GetTempPath(), "WebSpike-Tests-" + Guid.NewGuid().ToString("N"), "downloads", "zalo-2");

        var p1 = tracker.ReservePath("zalo-1", dir1, "invoice.pdf", _ => false);
        var p2 = tracker.ReservePath("zalo-2", dir2, "invoice.pdf", _ => false);

        Assert.Equal("invoice.pdf", Path.GetFileName(p1));
        Assert.Equal("invoice.pdf", Path.GetFileName(p2));
        Assert.NotEqual(p1, p2);
    }

    [Theory]
    [InlineData("report-SECRET-7f3a.txt", ".txt")]
    [InlineData(@"C:\tmp\photo.PNG", ".png")]
    [InlineData("a.PDF", ".pdf")]
    [InlineData("archive.7z", ".7z")]
    [InlineData("video.WEBM", ".webm")]
    [InlineData("sheet.XLSX", ".xlsx")]
    [InlineData("Bien ban hop Mr. Nguyen Van A", "none")]
    [InlineData("a b.Nguyen Van A", "none")]
    [InlineData("Hop dong v1.final ky", "none")]
    [InlineData("scan.SECRET7f3a", "other")]
    [InlineData("report.SECRET7f3a", "other")]
    [InlineData("custom.foobar", "other")]
    [InlineData("a.txt:stream", "other")]
    [InlineData("noextension", "none")]
    [InlineData(".hidden", "none")]
    [InlineData("trailing.", "none")]
    [InlineData("", "none")]
    [InlineData("..", "none")]
    public void SafeExtension_WhitelistOnlyAndNeverLeaksFilename(string input, string expectedExt)
    {
        var ext = DownloadPath.SafeExtension(input);
        Assert.Equal(expectedExt, ext);
        Assert.DoesNotContain("SECRET", ext, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("7f3a", ext, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nguyen", ext, StringComparison.OrdinalIgnoreCase);
    }
}
