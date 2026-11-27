using System.IO;
using WebSpike.Core;

namespace WebSpike.Tests;

public class CatalogLogAndRamTests
{
    [Fact]
    public void AccountCatalog_Has10DefaultAccountsWithSpecUrls_AndPersistsToTempRoot()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "od-cat-" + Guid.NewGuid().ToString("N"));
        try
        {
            var root = new SpikeRoot(tempDir);
            var loaded = AccountCatalog.LoadOrCreate(root);

            Assert.Equal(10, loaded.Count);
            Assert.True(File.Exists(root.AccountsFile));
            Assert.Equal("https://chat.zalo.me/", loaded.Single(a => a.Id == "zalo-1").Url);
            Assert.Equal("https://www.facebook.com/messages/", loaded.Single(a => a.Id == "messenger-1").Url);
            Assert.Equal("https://teams.microsoft.com/v2/", loaded.Single(a => a.Id == "teams-1").Url);
            Assert.Equal("https://web.telegram.org/k/", loaded.Single(a => a.Id == "telegram-1").Url);
            Assert.Equal("https://web.telegram.org/a/", loaded.Single(a => a.Id == "telegram-2").Url);
            Assert.Equal("https://web.whatsapp.com/", loaded.Single(a => a.Id == "whatsapp-1").Url);

            // Đọc lại lần 2 từ đĩa
            var reloaded = AccountCatalog.LoadOrCreate(root);
            Assert.Equal(10, reloaded.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SafeLog_FormatsLinesPerSpecAndWritesMemCsv()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "od-log-" + Guid.NewGuid().ToString("N"));
        try
        {
            var root = new SpikeRoot(tempDir);
            var fixedTime = new DateTimeOffset(2026, 11, 27, 20, 0, 0, TimeSpan.FromHours(7));
            var log = new SafeLog(root, () => fixedTime);

            var badge = TitleBadge.Analyze("(3) Nguyễn Văn A SECRET-7f3a | Teams");
            log.LogTitle("teams-1", badge);
            log.LogNotify("teams-1", 1);
            log.LogMemory("teams-1", "udf", 5, 120.5, 180.2);

            var lines = File.ReadAllLines(root.WebLogFile);
            Assert.Equal(3, lines.Length);
            Assert.Equal("2026-11-27T20:00:00.000+07:00 INFO [teams-1] TITLE count=3 shape=\"(9) a-9a9a | a\" brand=Teams", lines[0]);
            Assert.Equal("2026-11-27T20:00:00.000+07:00 INFO [teams-1] NOTIFY n=1", lines[1]);
            Assert.Contains("MEM mode=udf procs=5 priv_mb=120.5 ws_mb=180.2", lines[2]);
            Assert.DoesNotContain("SECRET-7f3a", string.Join("\n", lines));

            var csvLines = File.ReadAllLines(root.WebMemCsvFile);
            Assert.Equal(2, csvLines.Length);
            Assert.StartsWith("timestamp,mode,scope,", csvLines[0]);
            Assert.Contains(",udf,teams-1,5,120.5,180.2,", csvLines[1]);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void FaviconUnreadDetector_DetectsDataUriBadgeAndKind()
    {
        Assert.Equal("data", FaviconUnreadDetector.KindOf("data:image/png;base64,abc"));
        Assert.Equal("http", FaviconUnreadDetector.KindOf("https://chat.zalo.me/favicon.png"));
        Assert.Equal("none", FaviconUnreadDetector.KindOf(null));

        var det = new FaviconUnreadDetector();
        Assert.False(det.HasUnread);
        Assert.True(det.OnFavicon("data:image/png;base64,AAA"));
        Assert.True(det.HasUnread);
        Assert.False(det.OnFavicon("data:image/png;base64,AAA")); // không đổi
        Assert.True(det.OnFavicon("https://chat.zalo.me/favicon.png"));
        Assert.False(det.HasUnread);
    }

    [Fact]
    public void RamEstimator_SplitRam_PreservesTotal()
    {
        var ids = new[] { "zalo-1", "zalo-2", "teams-1" };
        var own = new Dictionary<string, long> { ["zalo-1"] = 100, ["teams-1"] = 200 };
        var split = RamEstimator.SplitRam(ids, own, 600);

        // shared = 600 - 300 = 300 => mỗi TK +100
        Assert.Equal(200, split["zalo-1"]);
        Assert.Equal(100, split["zalo-2"]);
        Assert.Equal(300, split["teams-1"]);
        Assert.Equal(600, split.Values.Sum());
    }
}
