using System.IO;
using System.Reflection;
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
            var cfg = AccountCatalog.LoadConfigOrCreate(root);

            Assert.Equal(10, cfg.Accounts.Count);
            Assert.Empty(cfg.ExtraAuthHosts);
            Assert.True(File.Exists(root.AccountsFile));
            Assert.Equal("https://chat.zalo.me/", cfg.Accounts.Single(a => a.Id == "zalo-1").Url);
            Assert.Equal("https://www.facebook.com/messages/", cfg.Accounts.Single(a => a.Id == "messenger-1").Url);
            Assert.Equal("https://teams.microsoft.com/v2/", cfg.Accounts.Single(a => a.Id == "teams-1").Url);
            Assert.Equal("https://web.telegram.org/k/", cfg.Accounts.Single(a => a.Id == "telegram-1").Url);
            Assert.Equal("https://web.telegram.org/a/", cfg.Accounts.Single(a => a.Id == "telegram-2").Url);
            Assert.Equal("https://web.whatsapp.com/", cfg.Accounts.Single(a => a.Id == "whatsapp-1").Url);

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
    public void AccountCatalog_LoadsAndSanitizesExtraAuthHostsFromJson()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "od-cat-sso-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            var root = new SpikeRoot(tempDir);
            File.WriteAllText(root.AccountsFile, """
                {
                  "extraAuthHosts": ["okta.com", ".ADFS.Corp.VN", "bad host/path", "invalid"],
                  "accounts": [
                    { "id": "teams-1", "platform": "teams", "url": "https://teams.microsoft.com/v2/", "extraAuthHosts": ["sso.example.org"] }
                  ]
                }
                """);

            var cfg = AccountCatalog.LoadConfigOrCreate(root);
            Assert.Single(cfg.Accounts);
            Assert.Equal(new[] { "okta.com", "adfs.corp.vn" }, cfg.ExtraAuthHosts);
            Assert.Equal(new[] { "sso.example.org" }, cfg.Accounts[0].ExtraAuthHosts);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void AccountCatalog_SupportsLegacyArrayFormat()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "od-cat-arr-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            var root = new SpikeRoot(tempDir);
            File.WriteAllText(root.AccountsFile, """
                [
                  { "id": "zalo-1", "platform": "zalo", "url": "https://chat.zalo.me/" }
                ]
                """);

            var cfg = AccountCatalog.LoadConfigOrCreate(root);
            Assert.Single(cfg.Accounts);
            Assert.Equal("zalo-1", cfg.Accounts[0].Id);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SafeLog_HasNoPublicMethodsAcceptingArbitraryStrings_AndTypesCannotBeForged()
    {
        // N1: Không phương thức public nào của SafeLog nhận chuỗi tự do.
        var publicMethods = typeof(SafeLog).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotEmpty(publicMethods);
        foreach (var m in publicMethods)
        {
            foreach (var p in m.GetParameters())
            {
                Assert.NotEqual(typeof(string), p.ParameterType);
            }
        }

        // TitleBadgeResult và LogValue không có constructor public.
        Assert.Empty(typeof(TitleBadgeResult).GetConstructors(BindingFlags.Public | BindingFlags.Instance));
        Assert.Empty(typeof(LogValue).GetConstructors(BindingFlags.Public | BindingFlags.Instance));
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
            var acc = AccountId.Parse("teams-1");

            var badge = TitleBadge.Analyze("(3) Nguyễn Văn A SECRET-7f3a | Teams");
            log.LogTitle(acc, badge);
            log.LogNotify(acc, 1);
            log.LogMemory(acc, IsolationMode.Udf, 5, 120.5, 180.2);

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
    public void SafeLog_CallingEveryPublicMethodWithSecretInputs_NeverLeaksSecretOr7f3a()
    {
        const string secret = "SECRET-7f3a";
        var tempDir = Path.Combine(Path.GetTempPath(), "od-log-all-" + Guid.NewGuid().ToString("N"));
        try
        {
            var root = new SpikeRoot(tempDir);
            var log = new SafeLog(root);
            var acc = AccountId.Parse("teams-1");

            // AccountId từ chối chuỗi bí mật có chữ hoa
            Assert.False(AccountId.TryParse(secret, out _));

            // Gọi MỌI phương thức public của SafeLog với đầu vào chứa SECRET-7f3a ở mọi tham số chuỗi nguồn.
            log.LogApp(AppLogAction.Start, IsolationMode.Udf);
            log.LogApp(AppLogAction.SelftestStart, IsolationMode.Profile);
            log.LogApp(AppLogAction.Exit, IsolationMode.Udf);
            log.LogAccountState(acc, AccountLogState.Starting);
            log.LogAccountState(acc, AccountLogState.Running, IsolationMode.Profile);
            log.LogTitle(acc, TitleBadge.Analyze($"(5) {secret} | Messenger"));
            log.LogFavicon(acc, FaviconUnreadDetector.KindEnumOf($"data:image/png;base64,{secret}"), true, true, 3);
            log.LogNotify(acc, 4);
            log.LogPermission(acc, LogValue.FromPermissionKind(secret), PermissionDecision.Default, LogValue.FromHost($"https://user:{secret}@chat.zalo.me/{secret}?q={secret}#{secret}"));
            log.LogScreenCapture(acc, PermissionDecision.Allow, LogValue.FromHost(secret));
            log.LogDownloadStart(acc, LogValue.FromExtension($"report.{secret}"));
            log.LogDownloadStart(acc, LogValue.FromExtension($"report.SECRET7f3a"));
            log.LogDownloadStart(acc, LogValue.FromExtension($"Bien ban {secret}.txt"));
            log.LogDownloadDone(acc, 1024, true, DownloadFinalState.Completed);
            log.LogNewWindow(acc, LogValue.FromHost($"https://teams.microsoft.com/{secret}?k={secret}"), NewWindowLogAction.ChildWindow);
            log.LogExternalScheme(acc, LogValue.FromExternalScheme($"{secret}://open/{secret}"), blocked: true);
            log.LogExternalScheme(acc, LogValue.FromExternalScheme($"msteams://l/chat/{secret}"), blocked: true);
            log.LogSleep(acc, SleepAction.Suspend, true);
            log.LogSleep(acc, SleepAction.Resume, true);
            log.LogLowMem(acc, true);
            log.LogError(acc, ErrorAction.Init, LogValue.FromExceptionType(secret), unchecked((int)0x80004005));
            log.LogError(LogScope.App, ErrorAction.OpenLogs, LogValue.FromException(new InvalidOperationException(secret)), unchecked((int)0x80131509));
            log.LogProcessFailed(acc, LogValue.FromProcessFailedKind(secret));
            log.LogSelftest(SelftestStatus.Pass, 0);
            log.LogMemory(LogScope.SharedTotal, IsolationMode.Profile, 7, 250.0, 390.5, MemoryLogNote.Accounts, 2);
            log.LogMemory(acc, IsolationMode.Profile, 0, 120.0, 195.2, MemoryLogNote.OwnPlusShared);

            var allLog = File.ReadAllText(root.WebLogFile);
            var allCsv = File.ReadAllText(root.WebMemCsvFile);

            Assert.Contains("EXTSCHEME scheme=other blocked=true", allLog);
            Assert.Contains("EXTSCHEME scheme=msteams blocked=true", allLog);
            Assert.Contains("DOWNLOAD start ext=other", allLog);
            Assert.Contains("DOWNLOAD start ext=.txt", allLog);

            Assert.DoesNotContain("SECRET", allLog, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("7f3a", allLog, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SECRET", allCsv, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("7f3a", allCsv, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Theory]
    [InlineData("msteams://l/chat/19:abc", "msteams")]
    [InlineData("MSTEAMS://open", "msteams")]
    [InlineData("zalo://conversation/secret", "zalo")]
    [InlineData("tg://resolve?domain=foo", "tg")]
    [InlineData("custom+app-1.0://payload", "custom+app-1.0")]
    [InlineData("SECRET-7f3a://payload", "other")]
    [InlineData("toolongschemename123://foo", "other")]
    [InlineData("1badscheme://foo", "other")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    public void LogValue_FromExternalScheme_SanitizesStrictly(string? uri, string expected)
    {
        var v = LogValue.FromExternalScheme(uri);
        Assert.Equal(expected, v.Value);
        Assert.DoesNotContain("payload", v.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", v.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FaviconUnreadDetector_DetectsDataUriBadgeAndKind()
    {
        Assert.Equal("data", FaviconUnreadDetector.KindOf("data:image/png;base64,abc"));
        Assert.Equal("http", FaviconUnreadDetector.KindOf("https://chat.zalo.me/favicon.png"));
        Assert.Equal("none", FaviconUnreadDetector.KindOf(null));
        Assert.Equal(FaviconKind.Data, FaviconUnreadDetector.KindEnumOf("data:image/png;base64,abc"));
        Assert.Equal(FaviconKind.Http, FaviconUnreadDetector.KindEnumOf("https://chat.zalo.me/favicon.png"));
        Assert.Equal(FaviconKind.Other, FaviconUnreadDetector.KindEnumOf("blob:https://chat.zalo.me/x"));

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
