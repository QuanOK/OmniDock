using NativeSpike.Core;
using NativeSpike.Win32;

namespace NativeSpike.Tests;

public class ChildEnvironmentHomeTests
{
    [Fact]
    public void Home_vars_point_to_account_and_onedrive_removed()
    {
        using var t = new TestRoot();
        var dir = t.Root.AccountDir(AccountId.Parse("zalopc-2"));
        var cur = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["HOMEDRIVE"] = "C:", ["HOMEPATH"] = @"\Users\real", ["HOME"] = @"C:\Users\real",
            ["OneDrive"] = @"C:\Users\real\OneDrive", ["OneDriveCommercial"] = "x", ["onedriveconsumer"] = "y", ["PATH"] = "p",
        };
        var e = ChildEnvironment.BuildIsolated(cur, dir, t.Root.Root);
        Assert.Equal(dir, e["HOME"]);
        Assert.True(ChildEnvironment.HomePairIs(e, dir));
        Assert.Equal(dir, Path.GetFullPath(e["HOMEDRIVE"] + e["HOMEPATH"]));
        Assert.DoesNotContain(e.Keys, k => k.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase));
        Assert.True(e.ContainsKey("PATH"));
        foreach (var kv in e)
            if (kv.Value.Contains(@"\Users\real", StringComparison.OrdinalIgnoreCase)) Assert.Fail($"{kv.Key} còn trỏ về hồ sơ thật");
    }

    [Fact]
    public void HomePair_false_when_missing_or_other()
    {
        var d = new Dictionary<string, string> { ["HOMEDRIVE"] = "C:", ["HOMEPATH"] = @"\Users\real" };
        Assert.False(ChildEnvironment.HomePairIs(d, @"C:\root\native\zalo\zalopc-1"));
        Assert.False(ChildEnvironment.HomePairIs(new Dictionary<string, string>(), @"C:\x"));
    }
}

public class Round1GateTests : IDisposable
{
    private readonly TestRoot _t = new();
    private readonly FakeProbe _probe = new();
    private static readonly DateTime T0 = new(2026, 11, 28, 1, 0, 0, DateTimeKind.Utc);
    private string Exe => Path.Combine(_t.Root.ZaloNoCapRoot, "26.11.12", "Zalo.exe");
    public void Dispose() => _t.Dispose();

    [Fact]
    public void Invalid_exe_path_in_pid_file_refused_without_throwing()
    {
        var acc = AccountId.Parse("zalopc-1");
        _probe.Add(100, Exe, T0);
        Directory.CreateDirectory(_t.Root.AccountDir(acc));
        File.WriteAllText(_t.Root.PidFile(acc), "{\"pid\":100,\"createdUtcTicks\":" + T0.Ticks + ",\"exe\":\"C:\\\\x\\u0000y.exe\"}");
        var r = new PidGate(_t.Root, _probe, 9000).VerifyAccount(acc);
        Assert.False(r.Ok);
        Assert.Equal(RefuseReason.BadPidFile, r.Reason);
    }

    [Fact]
    public void Child_created_even_1ms_before_parent_not_in_tree()
    {
        _probe.Add(100, Exe, T0);
        _probe.Add(101, Exe, T0.AddMilliseconds(-1), ppid: 100);
        _probe.Add(102, Exe, T0, ppid: 100);   // cùng thời điểm: hợp lệ
        var refused = new List<(int, RefuseReason)>();
        var tree = new PidGate(_t.Root, _probe, 9000).VerifiedTree(new VerifiedProcess(100, T0, Exe), refused);
        Assert.Equal(new[] { 102, 100 }, tree.Select(p => p.Pid).ToArray());
        Assert.Contains((101, RefuseReason.NotInTree), refused);
    }

    [Fact]
    public void Parent_of_self_excluded_from_tree_and_flagged()
    {
        _probe.Add(9000, @"C:\x\NativeSpike.exe", T0.AddSeconds(5), ppid: 101);
        _probe.Add(100, Exe, T0);
        _probe.Add(101, Exe, T0.AddSeconds(1), ppid: 100);   // (giả định vô lý) cha của spike nằm dưới engines
        var g = new PidGate(_t.Root, _probe, 9000);
        Assert.True(g.IsSelfOrParent(101));
        Assert.DoesNotContain(g.VerifiedTree(new VerifiedProcess(100, T0, Exe)), p => p.Pid == 101);
    }

    [Fact]
    public async Task ProcessControl_close_and_force_refused_for_foreign_pid()
    {
        // PID giả không tồn tại ngoài đời; FakeProbe báo exe ngoài engines → chốt từ chối TRƯỚC mọi lời gọi Win32.
        const int foreign = 0x7FFFFF00;
        var acc = AccountId.Parse("tgdesk-1");
        var real = @"C:\Users\x\AppData\Roaming\Telegram Desktop\Telegram.exe";
        _probe.Add(foreign, real, T0);
        Directory.CreateDirectory(_t.Root.AccountDir(acc));
        new PidRecord(foreign, T0, real).WriteAtomic(_t.Root.PidFile(acc));
        var log = new SafeLog(_t.Root.LogFile);
        var ctl = new ProcessControl(_t.Root, new PidGate(_t.Root, _probe, 9000), log);
        Assert.Equal(CloseOutcome.Refused, await ctl.CloseGracefulAsync(acc, TimeSpan.FromMilliseconds(100)));
        Assert.Equal(CloseOutcome.Refused, await ctl.ForceKillAsync(acc));
        Assert.Equal(-1, ctl.PostClose(acc, out var gate));
        Assert.Equal(RefuseReason.OutsideEngines, gate.Reason);
        var text = File.ReadAllText(_t.Root.LogFile);
        Assert.Contains($"REFUSE pid={foreign} reason=OutsideEngines", text);
        Assert.DoesNotContain("Telegram Desktop", text);
    }

    [Fact]
    public async Task ProcessControl_missing_pid_is_already_gone()
    {
        var ctl = new ProcessControl(_t.Root, new PidGate(_t.Root, _probe, 9000), new SafeLog(_t.Root.LogFile));
        Assert.Equal(CloseOutcome.AlreadyGone, await ctl.ForceKillAsync(AccountId.Parse("zalopc-2")));
    }
}

public class TelegramArgsRound1Tests
{
    [Fact]
    public void IsSafe_rejects_engines_workdir_and_case_tricks()
    {
        using var t = new TestRoot();
        var eng = Path.Combine(t.Dir, "engines", "telegram");
        Assert.False(TelegramArgs.IsSafe(new[] { "-workdir", eng, "-noupdate" }, t.Root.Root));
        var d = Path.Combine(t.Dir, "native", "telegram", "tgdesk-1");
        Assert.False(TelegramArgs.IsSafe(new[] { "-workdir", d, "-WORKDIR", @"C:\x", "-noupdate" }, t.Root.Root));
        Assert.True(TelegramArgs.IsSafe(new[] { "-workdir", d, "-NoUpdate" }, t.Root.Root));
    }
}

public class TitleSanitizerRound1Tests
{
    [Fact]
    public void Non_bmp_digits_become_9()
    {
        Assert.Equal("9 a", TitleSanitizer.Shape("𝟏𝟐 Zalo"));
        Assert.Equal("(9) a", TitleSanitizer.Shape("(١٢) x"));
    }
}

public class ZaloInstallTests : IDisposable
{
    private readonly TestRoot _t = new();
    private readonly string _install;
    public ZaloInstallTests()
    {
        _install = Path.Combine(_t.Dir, "fake-install");
        foreach (var v in new[] { "26.9.10", "26.11.12", "26.10.20" })
        {
            var d = Path.Combine(_install, "Zalo-" + v);
            Directory.CreateDirectory(Path.Combine(d, "plugins", "capture"));
            Directory.CreateDirectory(Path.Combine(d, "resources"));
            File.WriteAllText(Path.Combine(d, "Zalo.exe"), "exe " + v);
            File.WriteAllText(Path.Combine(d, "resources", "app.asar"), "asar");
            File.WriteAllText(Path.Combine(d, "plugins", "capture", "ZaloCap.exe"), "cap");
        }
        Directory.CreateDirectory(Path.Combine(_install, "Zalo-bad"));
        Directory.CreateDirectory(Path.Combine(_install, "resources"));
    }
    public void Dispose() => _t.Dispose();

    [Theory]
    [InlineData("Zalo-26.11.12", "26.11.12")]
    [InlineData("zalo-1.2", "1.2")]
    [InlineData("Zalo-x", null)]
    [InlineData("resources", null)]
    public void ParseVersion(string dir, string? v) => Assert.Equal(v == null ? null : Version.Parse(v), ZaloInstall.ParseVersion(dir));

    [Fact]
    public void FindLatest_numeric_order()
    {
        var z = new ZaloInstall(_t.Root, _install, _ => true);
        Assert.Equal("Zalo-26.11.12", z.FindLatest()!.DirName);   // 11 > 10 > 9 theo số, không theo chữ
    }

    [Fact]
    public async Task Copy_excludes_ZaloCap_and_marks_complete()
    {
        var z = new ZaloInstall(_t.Root, _install, _ => true);
        var exe = await z.EnsureNoCapCopyAsync();
        var dst = Path.GetDirectoryName(exe)!;
        Assert.Equal(Path.Combine(_t.Root.ZaloNoCapRoot, "26.11.12"), dst);
        Assert.True(File.Exists(Path.Combine(dst, "resources", "app.asar")));
        Assert.Empty(Directory.EnumerateFiles(dst, "ZaloCap.exe", SearchOption.AllDirectories));
        Assert.True(File.Exists(Path.Combine(dst, ZaloInstall.CompleteMarker)));
        Assert.False(File.Exists(Path.Combine(dst, ZaloInstall.CopyingMarker)));
        Assert.True(z.IsCopyComplete(dst));
        Assert.True(File.Exists(Path.Combine(_install, "Zalo-26.11.12", "plugins", "capture", "ZaloCap.exe")));   // nguồn không đổi
    }

    [Fact]
    public async Task Leftover_ZaloCap_in_copy_removed()
    {
        var z = new ZaloInstall(_t.Root, _install, _ => true);
        var dst = Path.Combine(_t.Root.ZaloNoCapRoot, "26.11.12", "plugins", "capture");
        Directory.CreateDirectory(dst);
        File.WriteAllText(Path.Combine(dst, "ZaloCap.exe"), "old");
        var exe = await z.EnsureNoCapCopyAsync();
        Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(exe)!, "ZaloCap.exe", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Unsigned_source_refused_and_nothing_copied()
    {
        var z = new ZaloInstall(_t.Root, _install, _ => false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => z.EnsureNoCapCopyAsync());
        Assert.False(Directory.Exists(_t.Root.ZaloNoCapRoot));
    }

    [Fact]
    public async Task Missing_install_throws()
    {
        var z = new ZaloInstall(_t.Root, Path.Combine(_t.Dir, "none"), _ => true);
        await Assert.ThrowsAsync<FileNotFoundException>(() => z.EnsureNoCapCopyAsync());
    }

    [Fact]
    public void Incomplete_copy_detected()
    {
        var z = new ZaloInstall(_t.Root, _install, _ => true);
        var d = Path.Combine(_t.Dir, "c");
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "Zalo.exe"), "x");
        Assert.False(z.IsCopyComplete(d));                                     // thiếu .od-complete
        File.WriteAllText(Path.Combine(d, ZaloInstall.CompleteMarker), "x");
        Assert.True(z.IsCopyComplete(d));
        File.WriteAllText(Path.Combine(d, ZaloInstall.CopyingMarker), "x");
        Assert.False(z.IsCopyComplete(d));                                     // đang chép dở
    }
}

public class AuthenticodeSubjectTests
{
    [Theory]
    [InlineData("CN=VNG GROUP JSC, O=VNG GROUP JSC, L=Ho Chi Minh, C=VN", "VNG GROUP JSC", "VNG GROUP JSC")]
    [InlineData("CN=Telegram FZ-LLC, O=\"Telegram FZ-LLC\", C=AE", "Telegram FZ-LLC", "Telegram FZ-LLC")]
    [InlineData("C=US", null, null)]
    public void Fields(string subject, string? org, string? cn)
    {
        Assert.Equal(org, Authenticode.OrganizationOf(subject));
        Assert.Equal(cn, Authenticode.CommonNameOf(subject));
    }

    [Fact]
    public void Zalo_and_Telegram_matchers()
    {
        Assert.True(Authenticode.SubjectOrgContains("CN=VNG GROUP JSC, O=VNG GROUP JSC", Authenticode.ZaloSignerOrg));
        Assert.False(Authenticode.SubjectOrgContains("CN=VNG GROUP JSC, O=Evil Corp", Authenticode.ZaloSignerOrg));  // chỉ O=
        Assert.True(Authenticode.IsTelegramSubject("CN=Telegram FZ-LLC, O=Telegram FZ-LLC, C=AE"));
        Assert.True(Authenticode.IsTelegramSubject("CN=Telegram FZ-LLC, C=AE"));
        Assert.False(Authenticode.IsTelegramSubject("CN=Telegram Messenger Fan, O=Someone"));
        Assert.False(Authenticode.IsTelegramSubject(null));
    }

    [Fact]
    public void Unsigned_file_fails()
    {
        using var t = new TestRoot();
        var f = Path.Combine(t.Dir, "fake.exe");
        File.WriteAllText(f, "MZ không có chữ ký");
        Assert.False(Authenticode.VerifyTelegram(f));
        Assert.False(Authenticode.VerifyZalo(f));
        Assert.False(Authenticode.VerifyZalo(Path.Combine(t.Dir, "missing.exe")));
    }
}

public class AtomicFileTests
{
    [Fact]
    public void Write_overwrite_and_no_tmp_left()
    {
        using var t = new TestRoot();
        var f = Path.Combine(t.Dir, "od.pid");
        AtomicFile.WriteAllText(f, "a");
        AtomicFile.WriteAllText(f, "bb");
        Assert.Equal("bb", File.ReadAllText(f));
        Assert.Empty(Directory.EnumerateFiles(t.Dir, "*.tmp"));
    }

    [Fact]
    public void Parallel_writes_end_consistent()
    {
        using var t = new TestRoot();
        var f = Path.Combine(t.Dir, "x.json");
        Parallel.For(0, 40, i => AtomicFile.WriteAllText(f, "v" + i));
        Assert.Matches("^v[0-9]+$", File.ReadAllText(f));
        Assert.Empty(Directory.EnumerateFiles(t.Dir, "*.tmp"));
    }
}

public class RegWatchPureTests
{
    private const string Root = @"C:\Users\u\AppData\Local\OmniDock-Spike";
    private static readonly string[] Real = { @"C:\Users\u\AppData\Local\Programs\Zalo", @"C:\Users\u\AppData\Roaming\Telegram Desktop" };

    [Theory]
    [InlineData("\"C:\\a b\\Zalo.exe\" \"--\" \"%1\"", "C:\\a b\\Zalo.exe")]
    [InlineData("C:\\x\\Telegram.exe -- %1", "C:\\x\\Telegram.exe")]
    [InlineData("", null)]
    public void ExeOf(string cmd, string? exe) => Assert.Equal(exe, RegWatch.ExeOf(cmd));

    [Fact]
    public void Classify()
    {
        Assert.Equal("missing", RegWatch.Classify(new RegWatch.Entry(false, null), Root, Real));
        Assert.Equal("spike", RegWatch.Classify(new RegWatch.Entry(true, $"\"{Root}\\engines\\zalo-nocap\\Zalo.exe\" \"--\" \"%1\""), Root, Real));
        Assert.Equal("real", RegWatch.Classify(new RegWatch.Entry(true, "\"C:\\Users\\u\\AppData\\Local\\Programs\\Zalo\\Zalo.exe\" \"--\" \"%1\""), Root, Real));
        Assert.Equal("real", RegWatch.Classify(new RegWatch.Entry(true, "\"C:\\Users\\u\\AppData\\Roaming\\Telegram Desktop\\Telegram.exe\" -- \"%1\""), Root, Real));
        Assert.Equal("other", RegWatch.Classify(new RegWatch.Entry(true, "\"C:\\Other\\x.exe\""), Root, Real));
        Assert.Equal("other", RegWatch.Classify(new RegWatch.Entry(true, null), Root, Real));
    }

    [Fact]
    public void SafeName_strips_odd_chars() => Assert.Equal("Telegram_Desktop", RegWatch.SafeName("Telegram Desktop"));
}
