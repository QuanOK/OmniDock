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
    [InlineData("CON.txt", "download.txt")]
    [InlineData("NUL", "download")]
    [InlineData("a/b/../c:d*e?f.pdf", "c_d_e_f.pdf")]
    public void BuildSafePath_SanitizesDangerousNamesAndStaysInsideAccountDir(string suggested, string expectedFileName)
    {
        var dir = TempAccountDownloadDir();
        var result = DownloadPath.BuildSafePath(dir, suggested, _ => false);

        Assert.True(SpikeRoot.IsUnder(result, dir));
        Assert.Equal(expectedFileName, Path.GetFileName(result));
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

    [Theory]
    [InlineData("report-SECRET-7f3a.txt", ".txt")]
    [InlineData(@"C:\tmp\photo.PNG", ".png")]
    [InlineData("noextension", "none")]
    [InlineData("", "none")]
    [InlineData("..", "none")]
    public void SafeExtension_ReturnsExtensionOnlyWithoutFilename(string input, string expectedExt)
    {
        var ext = DownloadPath.SafeExtension(input);
        Assert.Equal(expectedExt, ext);
        Assert.DoesNotContain("SECRET", ext, StringComparison.OrdinalIgnoreCase);
    }
}
