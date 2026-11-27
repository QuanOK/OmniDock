using NativeSpike.Core;

namespace NativeSpike.Tests;

public class ChildEnvironmentTests
{
    private static Dictionary<string, string> Env(params string[] names) => names.ToDictionary(n => n, n => "x", StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Strips_all_four_prefixes()
    {
        var e = ChildEnvironment.Stripped(Env("ELECTRON_RUN_AS_NODE", "VSCODE_PID", "NODE_OPTIONS", "CHROME_CRASHPAD_PIPE_NAME", "PATH"));
        Assert.Equal(new[] { "PATH" }, e.Keys.ToArray());
    }

    [Fact]
    public void Strips_case_insensitive()
    {
        var e = ChildEnvironment.Stripped(Env("electron_x", "Vscode_Injection", "node_debug", "Chrome_Something", "TEMP"));
        Assert.Single(e);
        Assert.True(e.ContainsKey("TEMP"));
    }

    [Fact]
    public void Keeps_names_that_only_look_similar()
    {
        var e = ChildEnvironment.Stripped(Env("NODEJS_HOME", "MYCHROME", "XELECTRON", "COMPUTERNAME"));
        Assert.Equal(4, e.Count);
    }

    [Fact]
    public void Isolated_profile_vars_under_account_dir()
    {
        using var t = new TestRoot();
        var dir = t.Root.AccountDir(AccountId.Parse("zalopc-1"));
        var e = ChildEnvironment.BuildIsolated(Env("ELECTRON_RUN_AS_NODE", "USERPROFILE", "APPDATA", "PATH"), dir, t.Root.Root);
        foreach (var v in ChildEnvironment.ProfileVars) Assert.True(SpikeRoot.IsUnder(e[v], dir) || e[v] == dir, v);
        Assert.Equal(dir, e["USERPROFILE"]);
        Assert.False(e.ContainsKey("ELECTRON_RUN_AS_NODE"));
        Assert.True(e.ContainsKey("PATH"));
        Assert.EndsWith(@"native\zalo\zalopc-1", dir);
    }

    [Fact]
    public void Isolated_rejects_profile_outside_root()
    {
        using var t = new TestRoot();
        Assert.Throws<ArgumentException>(() => ChildEnvironment.BuildIsolated(Env("PATH"), @"C:\Users\Someone", t.Root.Root));
        Assert.Throws<ArgumentException>(() => ChildEnvironment.BuildIsolated(Env("PATH"), Path.Combine(t.Dir, "..", "escape"), t.Root.Root));
    }
}

public class TelegramArgsTests
{
    [Fact]
    public void Has_workdir_and_noupdate()
    {
        using var t = new TestRoot();
        var dir = t.Root.AccountDir(AccountId.Parse("tgdesk-1"));
        var a = TelegramArgs.Build(dir, t.Root.Root);
        int i = a.ToList().IndexOf("-workdir");
        Assert.True(i >= 0);
        Assert.Equal(dir, a[i + 1]);
        Assert.Contains("-noupdate", a);
        Assert.True(TelegramArgs.IsSafe(a, t.Root.Root));
        Assert.EndsWith(@"native\telegram\tgdesk-1", dir);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_workdir_throws(string? w)
    {
        using var t = new TestRoot();
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(w, t.Root.Root));
    }

    [Fact]
    public void Workdir_outside_root_throws()
    {
        using var t = new TestRoot();
        var real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Telegram Desktop");
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(real, t.Root.Root));
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(t.Root.Root, t.Root.Root));               // chính gốc
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(Path.Combine(t.Dir, "native", "..", ".."), t.Root.Root));
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(t.Root.TelegramEngineDir, t.Root.Root));   // trong engines
        Assert.Throws<ArgumentException>(() => TelegramArgs.Build(t.Dir + "2", t.Root.Root));               // tiền tố giả
    }

    [Fact]
    public void IsSafe_rejects_missing_or_duplicate_workdir()
    {
        using var t = new TestRoot();
        Assert.False(TelegramArgs.IsSafe(new[] { "-noupdate" }, t.Root.Root));
        Assert.False(TelegramArgs.IsSafe(new[] { "-workdir" }, t.Root.Root));
        var d = Path.Combine(t.Dir, "native", "telegram", "tgdesk-1");
        Assert.False(TelegramArgs.IsSafe(new[] { "-workdir", d, "-workdir", @"C:\x", "-noupdate" }, t.Root.Root));
        Assert.False(TelegramArgs.IsSafe(new[] { "-workdir", d }, t.Root.Root));
    }
}

public class AccountIdTests
{
    [Theory]
    [InlineData("zalopc-1", NativePlatform.ZaloPc)]
    [InlineData("zalopc-2", NativePlatform.ZaloPc)]
    [InlineData("tgdesk-1", NativePlatform.TelegramDesktop)]
    [InlineData("tgdesk-2", NativePlatform.TelegramDesktop)]
    [InlineData("dummy-1", NativePlatform.Dummy)]
    public void Valid(string s, NativePlatform p)
    {
        Assert.True(AccountId.TryParse(s, out var id));
        Assert.Equal(p, id!.Platform);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ZaloPC-1")]
    [InlineData("zalopc-1/../x")]
    [InlineData("..")]
    [InlineData(@"zalopc-1\x")]
    [InlineData("zalopc_1")]
    [InlineData("teams-1")]
    [InlineData("zalopc-1 ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void Invalid(string? s) => Assert.False(AccountId.TryParse(s, out _));

    [Fact]
    public void Native_list_is_four() =>
        Assert.Equal(new[] { "zalopc-1", "zalopc-2", "tgdesk-1", "tgdesk-2" }, AccountId.NativeAccounts.Select(a => a.Value));
}

public class SpikeRootTests
{
    [Fact]
    public void Env_override_used()
    {
        using var t = new TestRoot();
        var r = SpikeRoot.FromEnvironment(n => n == SpikeRoot.EnvVar ? t.Dir : null);
        Assert.Equal(Path.GetFullPath(t.Dir).TrimEnd('\\'), r.Root);
    }

    [Fact]
    public void Default_is_localappdata()
    {
        var r = SpikeRoot.FromEnvironment(_ => null);
        Assert.EndsWith(@"\OmniDock-Spike", r.Root);
    }

    [Theory]
    [InlineData("..")]
    [InlineData(@"..\x")]
    [InlineData(@"logs\..\..\x")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"\Windows")]
    public void Under_blocks_escape(string part)
    {
        using var t = new TestRoot();
        Assert.Throws<ArgumentException>(() => t.Root.Under(part));
    }

    [Fact]
    public void IsUnder_strict_and_no_prefix_trick()
    {
        Assert.True(SpikeRoot.IsUnder(@"C:\root\a", @"C:\root"));
        Assert.False(SpikeRoot.IsUnder(@"C:\root", @"C:\root"));
        Assert.False(SpikeRoot.IsUnder(@"C:\root2\a", @"C:\root"));
        Assert.False(SpikeRoot.IsUnder(@"C:\root\..\x", @"C:\root"));
        Assert.False(SpikeRoot.IsUnder(@"relative\a", @"C:\root"));
        Assert.True(SpikeRoot.IsUnder(@"c:\ROOT\a", @"C:\root"));
    }

    [Fact]
    public void Paths_layout()
    {
        using var t = new TestRoot();
        Assert.Equal(Path.Combine(t.Dir, "engines", "telegram", "Telegram.exe"), t.Root.TelegramExe);
        Assert.Equal(Path.Combine(t.Dir, "native", "telegram", "tgdesk-2", "od.pid"), t.Root.PidFile(AccountId.Parse("tgdesk-2")));
        Assert.Equal(Path.Combine(t.Dir, "logs", "native-mem.csv"), t.Root.MemCsv);
    }
}

public class TitleSanitizerTests
{
    [Fact]
    public void Spec_example_vietnamese()
    {
        var i = TitleSanitizer.Sanitize("(12) Nguyễn Văn A | Messenger");
        Assert.Equal(12, i.Count);
        Assert.Equal("(9) a | a", i.Shape);
        Assert.Equal("Messenger", i.Brand);
        Assert.Equal("count=12 shape=\"(9) a | a\" brand=Messenger", i.ToLogFields());
    }

    [Fact]
    public void Telegram_count_at_end()
    {
        var i = TitleSanitizer.Sanitize("Telegram (5)");
        Assert.Equal(5, i.Count);
        Assert.Equal("a (9)", i.Shape);
        Assert.Equal("Telegram", i.Brand);
    }

    [Fact]
    public void Zalo_plain()
    {
        var i = TitleSanitizer.Sanitize("Zalo");
        Assert.Null(i.Count);
        Assert.Equal("a", i.Shape);
        Assert.Equal("Zalo", i.Brand);
        Assert.Equal("count=null shape=\"a\" brand=Zalo", i.ToLogFields());
    }

    [Theory]
    [InlineData("[3] Teams", 3)]
    [InlineData("(99+) Hộp thư", 99)]
    [InlineData("  (7) x", 7)]
    [InlineData("Chat (4+)", 4)]
    [InlineData("(2) Dummy", 2)]
    public void Count_forms(string title, int expected) => Assert.Equal(expected, TitleSanitizer.Count(title));

    [Theory]
    [InlineData("Năm 2026 (abc)")]
    [InlineData("(3] x")]
    [InlineData("a (5) b")]
    [InlineData("")]
    public void No_count(string title) => Assert.Null(TitleSanitizer.Count(title));

    [Fact]
    public void Decomposed_vietnamese_is_one_run()
    {
        var nfd = "Nguyễn Thị Ánh".Normalize(System.Text.NormalizationForm.FormD);
        Assert.Equal("a", TitleSanitizer.Shape(nfd));
        Assert.Equal("a", TitleSanitizer.Shape("Nguyễn Thị Ánh"));
    }

    [Fact]
    public void Brand_whole_word_only()
    {
        Assert.Null(TitleSanitizer.Brand("Teamster Zalora"));
        Assert.Equal("Teams", TitleSanitizer.Brand("Chat | Microsoft Teams"));
        Assert.Equal("WhatsApp", TitleSanitizer.Brand("(1) whatsapp"));
    }

    [Fact]
    public void Shape_truncated_to_40()
    {
        var s = TitleSanitizer.Shape(string.Concat(Enumerable.Repeat("a1-", 40)));
        Assert.True(s.Length <= TitleSanitizer.MaxShape);
        Assert.StartsWith("a9-a9-", s);
    }

    [Fact]
    public void Control_chars_and_quotes_safe()
    {
        var i = TitleSanitizer.Sanitize("Tên\n\"x\"\\");
        Assert.DoesNotContain('\n', i.Shape);
        Assert.Contains("shape=\"a?\\\"a\\\"\\\\\"", i.ToLogFields());
    }

    [Theory]
    [InlineData("(12) Nguyễn Văn A | Messenger")]
    [InlineData("Привет мир — Telegram")]
    [InlineData("微信 消息 (3)")]
    [InlineData("שלום (2)")]
    [InlineData("😀 Ánh 💬 Zalo ✔")]
    [InlineData("Ǆemal ǅ x ꙮ 𝒜𝒷𝒸")]
    [InlineData("Đặng Thị Ngọc Hằng đã gửi ảnh")]
    public void Shape_has_no_letter_except_a(string title)
    {
        var shape = TitleSanitizer.Shape(title);
        for (int i = 0; i < shape.Length; i++)
            if (char.IsLetter(shape, i)) Assert.Equal('a', shape[i]);
        Assert.DoesNotContain("Nguy", shape);
    }

    [Fact]
    public void Tracker_only_on_change()
    {
        var t = new TitleTracker();
        Assert.True(t.Update("zalopc-1", TitleSanitizer.Sanitize("Zalo")));
        Assert.False(t.Update("zalopc-1", TitleSanitizer.Sanitize("Zalo")));
        Assert.False(t.Update("zalopc-1", TitleSanitizer.Sanitize("Viber")));   // cùng count + shape
        Assert.True(t.Update("zalopc-1", TitleSanitizer.Sanitize("(1) Zalo")));
        Assert.True(t.Update("tgdesk-1", TitleSanitizer.Sanitize("(1) Zalo")));
    }
}

public class SafeLogTests
{
    [Fact]
    public void Line_format_matches_spec()
    {
        var t = new DateTimeOffset(2026, 11, 27, 20, 0, 0, TimeSpan.FromHours(7));
        var line = SafeLog.FormatLine(t, "INFO", "teams-1", "TITLE", TitleSanitizer.Sanitize("(3) Nguyễn | Teams").ToLogFields());
        Assert.Equal("2026-11-27T20:00:00.000+07:00 INFO [teams-1] TITLE count=3 shape=\"(9) a | a\" brand=Teams", line);
    }

    [Fact]
    public void Writes_one_line_per_event()
    {
        using var root = new TestRoot();
        var log = new SafeLog(root.Root.LogFile);
        log.Info("zalopc-1", "MEM", "procs=3\nprivate_mb=1");
        log.Warn(null, "REFUSE", "pid=1 reason=OutsideEngines");
        var lines = File.ReadAllLines(root.Root.LogFile);
        Assert.Equal(2, lines.Length);
        Assert.Contains("[zalopc-1] MEM procs=3 private_mb=1", lines[0]);
        Assert.Contains("WARN REFUSE pid=1", lines[1]);
    }
}
