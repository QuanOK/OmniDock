using System.Diagnostics;
using System.Text;
using System.Windows;
using NativeSpike.Core;
using NativeSpike.Win32;
using static NativeSpike.Win32.Native;

namespace NativeSpike.App;

/// <summary>
/// <c>--selftest</c>: gốc tạm, app giả (Dummy) chép vào &lt;gốc tạm&gt;\engines\dummy rồi chạy qua đúng đường Launcher;
/// kiểm môi trường cô lập, tìm cửa sổ, dán, làm sạch tiêu đề, chốt PID, đóng êm, TỪ CHỐI PID lạ. Mã thoát 0 = đạt.
/// </summary>
public static class SelfTest
{
    public const string DummyCmd = "OmniDock.NativeSpike.Dummy.Cmd";

    private sealed class Results
    {
        public readonly List<(string Name, bool Ok, bool Required, string Detail)> Items = new();
        public void Add(string name, bool ok, string detail = "", bool required = true) => Items.Add((name, ok, required, detail));
        public bool AllRequiredOk => Items.Where(i => i.Required).All(i => i.Ok);
    }

    internal static async Task<bool> WaitUntil(Func<bool> cond, TimeSpan timeout, Action? each = null, int stepMs = 200)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            each?.Invoke();
            if (cond()) return true;
            if (sw.Elapsed >= timeout) return false;
            await Task.Delay(stepMs);
        }
    }

    public static async Task RunAsync(MainWindow w, string tmpRoot)
    {
        var c = w.Controller;
        var res = new Results();
        var sw = Stopwatch.StartNew();
        AccountSlot? slot = null;
        int exit = 1;
        var watchdog = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(55) };
        watchdog.Tick += async (_, _) =>
        {
            watchdog.Stop();
            res.Add("watchdog_55s", false, "hết giờ");
            if (slot != null) await Cleanup(c, slot);
            Finish(w, tmpRoot, res, sw, 3);
        };
        watchdog.Start();
        try
        {
            var acc = AccountId.Parse("dummy-1");
            slot = c.SlotOf(acc);
            var root = c.Root;
            res.Add("root_is_temp", SpikeRoot.IsUnder(root.Root, Path.GetTempPath()) || root.Root.StartsWith(Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase), "");

            // 1. Chép app giả vào engines\dummy (exe phải nằm dưới engines để qua chốt PID).
            var src = Path.Combine(AppContext.BaseDirectory, "Dummy");
            Directory.CreateDirectory(root.DummyEngineDir);
            foreach (var f in Directory.EnumerateFiles(src, "NativeSpike.Dummy.*"))
                File.Copy(f, Path.Combine(root.DummyEngineDir, Path.GetFileName(f)), true);
            res.Add("dummy_copied", File.Exists(c.Launcher.DummyExe));

            // 2. Biến bẫy trong môi trường của chính spike: con KHÔNG được thấy (gỡ không phân biệt hoa thường).
            Environment.SetEnvironmentVariable("ELECTRON_RUN_AS_NODE", "1");
            Environment.SetEnvironmentVariable("vscode_selftest_trap", "1");
            Environment.SetEnvironmentVariable("Node_Options", "--selftest-trap");
            Environment.SetEnvironmentVariable("CHROME_SELFTEST_TRAP", "1");
            Environment.SetEnvironmentVariable("OneDriveSelftestTrap", @"C:\fake-onedrive");
            Environment.SetEnvironmentVariable("HOME", @"C:\fake-home");

            // 3. Bật qua đường Launcher.
            w.Select(slot);
            bool started = await c.StartAsync(slot);
            res.Add("launch", started && slot.Proc != null, slot.Status);
            if (!started || slot.Proc == null) { Finish(w, tmpRoot, res, sw, 1); return; }
            var proc = slot.Proc;

            // 4. od.pid + chốt PID.
            var gate = c.Gate.VerifyAccount(acc);
            res.Add("od_pid_verified", gate.Ok && gate.Process!.Pid == proc.Pid, gate.Reason.ToString());

            // 5. Môi trường con.
            var envFile = Path.Combine(root.AccountDir(acc), "dummy-env.txt");
            await WaitUntil(() => File.Exists(envFile), TimeSpan.FromSeconds(8));
            if (File.Exists(envFile))
            {
                var lines = File.ReadAllLines(envFile);
                var names = lines.Where(l => l.StartsWith("NAME ")).Select(l => l[5..]).ToList();
                var bad = names.Where(ChildEnvironment.ShouldStrip).ToList();
                res.Add("env_no_stripped_prefix", names.Count > 0 && bad.Count == 0, $"names={names.Count} bad={bad.Count}");
                var accDir = root.AccountDir(acc);
                var values = lines.Where(l => l.StartsWith("VALUE ")).Select(l => l[6..].Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "");
                bool profOk = ChildEnvironment.ProfileVars.All(v => values.TryGetValue(v, out var val)
                    && (SpikeRoot.IsUnder(val, accDir) || string.Equals(Path.GetFullPath(val), accDir, StringComparison.OrdinalIgnoreCase)));
                res.Add("env_profile_vars_under_account", profOk, $"vars={values.Count}");
                res.Add("env_homedrive_homepath_is_account", ChildEnvironment.HomePairIs(values, accDir));
                res.Add("env_no_onedrive", !names.Any(n => n.StartsWith(ChildEnvironment.OneDrivePrefix, StringComparison.OrdinalIgnoreCase)));
            }
            else { res.Add("env_no_stripped_prefix", false, "thiếu dummy-env.txt"); res.Add("env_profile_vars_under_account", false, "thiếu dummy-env.txt"); }

            // 6. Tìm cửa sổ + dán.
            bool glued = await WaitUntil(() => slot.Attached && c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(12), c.Tick, 250);
            var rep = c.LogGlue(slot, "selftest");
            res.Add("window_found", slot.MainHwnd != IntPtr.Zero, rep?.ClassName ?? "");
            res.Add("glue_rect_match", glued && rep is { RectMatch: true }, rep == null ? "" : $"rect={rep.Rect} target={rep.Target}");
            res.Add("glue_owner_is_host", rep is { OwnerIsHost: true });
            res.Add("glue_not_setparent_toplevel", rep is { TopLevel: true });
            res.Add("glue_frame_removed", rep is { Framed: false });

            // 7. Làm sạch tiêu đề "(2) Dummy".
            var t1 = TitleProbe.Read(slot.MainHwnd);
            res.Add("title_count_2", t1 is { Count: 2, Shape: "(9) a", Brand: null }, t1?.ToLogFields() ?? "null");

            // 8. Đổi tiêu đề (chứa chuỗi bí mật) → count=5, log không chứa chữ thô.
            uint cmd = RegisterWindowMessage(DummyCmd);
            PostMessage(slot.MainHwnd, cmd, (IntPtr)2, IntPtr.Zero);
            bool t5 = await WaitUntil(() => c.Titles.Last(acc.Value) is { Count: 5 }, TimeSpan.FromSeconds(4), () => c.ReadTitle(slot));
            res.Add("title_change_count_5", t5, c.Titles.Last(acc.Value)?.ToLogFields() ?? "null");

            // 9. Theo cửa sổ chủ khi di chuyển / đổi kích thước / thu nhỏ.
            w.Left += 40; w.Top += 25;
            bool moved = await WaitUntil(() => c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(3), null, 150);
            res.Add("follow_move", moved, c.CheckGlue(slot)?.Rect.ToString() ?? "");
            w.Width += 80; w.Height -= 40;
            bool resized = await WaitUntil(() => c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(3), null, 150);
            res.Add("follow_resize", resized, c.CheckGlue(slot)?.Rect.ToString() ?? "");
            w.WindowState = WindowState.Minimized;
            bool hid = await WaitUntil(() => !IsWindowVisible(slot.MainHwnd), TimeSpan.FromSeconds(3));
            res.Add("hide_on_host_minimize", hid);
            w.WindowState = WindowState.Normal;
            bool back = await WaitUntil(() => IsWindowVisible(slot.MainHwnd) && c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(4), null, 150);
            res.Add("show_on_host_restore", back);

            // 10. FLASH qua shell hook (thông tin: cửa sổ dán là tool window có owner, shell có thể không báo).
            PostMessage(slot.MainHwnd, cmd, (IntPtr)1, IntPtr.Zero);
            bool flashed = await WaitUntil(() => slot.Flashes > 0, TimeSpan.FromSeconds(2));
            res.Add("flash_while_glued", flashed, $"shell_hook={w.ShellHooked} flashes={slot.Flashes}", required: false);
            c.ToggleGlue(slot);                                   // tháo: cửa sổ về nguyên trạng (có nút taskbar)
            await Task.Delay(500);
            int before = slot.Flashes;
            PostMessage(slot.MainHwnd, cmd, (IntPtr)1, IntPtr.Zero);
            bool flashedFree = await WaitUntil(() => slot.Flashes > before, TimeSpan.FromSeconds(2));
            res.Add("flash_while_detached", flashedFree, $"flashes={slot.Flashes - before}", required: false);
            c.ToggleGlue(slot);                                   // gắn lại
            bool reglued = await WaitUntil(() => slot.Attached && c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(4), c.Tick, 200);
            res.Add("reattach_after_detach", reglued);
            // Thử nghiệm (thông tin): dán KHÔNG WS_EX_TOOLWINDOW (chỉ owner) thì shell có báo FLASH không.
            c.ToggleGlue(slot);
            await Task.Delay(300);
            if (slot.Glue != null) slot.Glue.UseToolWindow = false;
            c.ToggleGlue(slot);
            await WaitUntil(() => slot.Attached && c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(4), c.Tick, 200);
            await Task.Delay(300);
            before = slot.Flashes;
            PostMessage(slot.MainHwnd, cmd, (IntPtr)1, IntPtr.Zero);
            bool flashedOwned = await WaitUntil(() => slot.Flashes > before, TimeSpan.FromSeconds(2));
            res.Add("flash_glued_owner_only_no_toolwindow", flashedOwned, $"flashes={slot.Flashes - before} rect_match={c.CheckGlue(slot)?.RectMatch}", required: false);
            c.ToggleGlue(slot);
            await Task.Delay(300);
            if (slot.Glue != null) slot.Glue.UseToolWindow = true;
            c.ToggleGlue(slot);
            reglued = await WaitUntil(() => slot.Attached && c.CheckGlue(slot) is { RectMatch: true }, TimeSpan.FromSeconds(4), c.Tick, 200);
            res.Add("reattach_toolwindow", reglued);

            // 11. FOCUS (thông tin): foreground hiện tại có là cửa sổ TK không.
            res.Add("focus_info", true, $"fg_is_account={c.ForegroundIs(slot)}", required: false);

            // 12. RAM.
            var mem = c.Measure(slot, "selftest");
            res.Add("mem_measured", mem is { Procs: >= 1, PrivateBytes: > 0, WorkingSetBytes: > 0 }, mem == null ? "null" : $"procs={mem.Procs} private_mb={mem.PrivateMb:F1}");

            // 13. TỪ CHỐI PID không do spike chạy (chỉ kiểm logic, không đóng gì).
            var parentMap = WinProcessProbe.Instance.ParentMap();
            int parentPid = parentMap.TryGetValue(Environment.ProcessId, out var pp) ? pp : 0;
            var parentInfo = WinProcessProbe.Instance.Get(parentPid);
            var foreign = AccountId.Parse("dummy-2");
            Directory.CreateDirectory(root.AccountDir(foreign));
            if (parentInfo?.ExePath != null)
            {
                new PidRecord(parentPid, parentInfo.CreatedUtc, parentInfo.ExePath).WriteAtomic(root.PidFile(foreign));
                var g = c.Ctl.Verify(foreign);
                res.Add("refuse_parent_pid", !g.Ok && !g.Gone, g.Reason.ToString());
                // Đường đóng thật cũng phải từ chối (chốt từ chối TRƯỚC khi gửi WM_CLOSE / mở handle; PID cha vừa là
                // SelfOrParent vừa ngoài engines → hai điều kiện độc lập, TerminateVerified còn kiểm lần ba).
                var cg = await c.Ctl.CloseGracefulAsync(foreign, TimeSpan.FromSeconds(1));
                res.Add("refuse_graceful_close_foreign", cg == CloseOutcome.Refused, cg.ToString());
                var fk = await c.Ctl.ForceKillAsync(foreign);
                res.Add("refuse_force_kill_foreign", fk == CloseOutcome.Refused, fk.ToString());
                res.Add("parent_still_alive", WinProcessProbe.Instance.Get(parentPid) != null);
            }
            else res.Add("refuse_parent_pid", false, "không đọc được tiến trình cha");
            int grandPid = parentMap.TryGetValue(parentPid, out var gp) ? gp : 0;
            var grandInfo = WinProcessProbe.Instance.Get(grandPid);
            if (grandInfo?.ExePath != null)
            {
                new PidRecord(grandPid, grandInfo.CreatedUtc, grandInfo.ExePath).WriteAtomic(root.PidFile(foreign));
                var g2 = c.Ctl.Verify(foreign);
                res.Add("refuse_foreign_pid_outside_engines", !g2.Ok && !g2.Gone, g2.Reason.ToString());
            }
            else res.Add("refuse_foreign_pid_outside_engines", true, "không có tiến trình ông đọc được — bỏ qua", required: false);
            var selfInfo = WinProcessProbe.Instance.Get(Environment.ProcessId)!;
            new PidRecord(selfInfo.Pid, selfInfo.CreatedUtc, selfInfo.ExePath!).WriteAtomic(root.PidFile(foreign));
            var gs = c.Ctl.Verify(foreign);
            res.Add("refuse_self_pid", !gs.Ok && gs.Reason == RefuseReason.SelfOrParent, gs.Reason.ToString());
            var shifted = c.Gate.VerifyRecord(new PidRecord(proc.Pid, proc.CreatedUtc.AddSeconds(3), proc.ExePath));
            res.Add("refuse_created_mismatch", shifted.Reason == RefuseReason.IdentityMismatch, shifted.Reason.ToString());
            var wrongExe = c.Gate.VerifyRecord(new PidRecord(proc.Pid, proc.CreatedUtc, Path.Combine(root.EnginesDir, "other", "x.exe")));
            res.Add("refuse_exe_mismatch", wrongExe.Reason == RefuseReason.ExeMismatch, wrongExe.Reason.ToString());
            File.WriteAllText(root.PidFile(foreign), "{ hỏng");
            var gb = c.Ctl.Verify(foreign);
            res.Add("refuse_bad_pid_file", gb.Reason == RefuseReason.BadPidFile, gb.Reason.ToString());

            // 14. Đóng êm.
            var outcome = await c.CloseGracefulAsync(slot, TimeSpan.FromSeconds(10));
            res.Add("graceful_close", outcome == CloseOutcome.Closed, outcome.ToString());
            bool gone = c.Gate.Recheck(proc).Reason == RefuseReason.NotRunning;
            res.Add("process_gone", gone);
            if (!gone) await Cleanup(c, slot);

            // 14b. App phớt lờ WM_CLOSE (như Zalo thu xuống khay): Đóng êm hết giờ → Ép tắt qua chốt PID.
            bool restarted = await c.StartAsync(slot);
            var proc2 = slot.Proc;
            bool found2 = restarted && await WaitUntil(() => slot.MainHwnd != IntPtr.Zero, TimeSpan.FromSeconds(8), c.Tick, 250);
            if (found2 && proc2 != null)
            {
                PostMessage(slot.MainHwnd, cmd, (IntPtr)3, IntPtr.Zero);
                await Task.Delay(300);
                var o2 = await c.CloseGracefulAsync(slot, TimeSpan.FromSeconds(2));
                res.Add("ignore_close_graceful_timeout", o2 == CloseOutcome.Timeout, o2.ToString());
                var o3 = await c.ForceKillAsync(slot);
                res.Add("force_kill_own_dummy", o3 == CloseOutcome.Closed, o3.ToString());
                res.Add("force_kill_process_gone", c.Gate.Recheck(proc2).Reason == RefuseReason.NotRunning);
            }
            else res.Add("force_kill_own_dummy", false, "không chạy lại được Dummy");
            if (slot.Proc != null) await Cleanup(c, slot);

            // 15. Log: không có tiêu đề thô; có đủ sự kiện.
            var log = File.Exists(root.LogFile) ? File.ReadAllText(root.LogFile) : "";
            string[] secrets = { "(2) Dummy", "Secretxyz", "Nguyễn", "Văn" };
            res.Add("log_no_raw_title", log.Length > 0 && !secrets.Any(x => log.Contains(x, StringComparison.Ordinal)));
            res.Add("log_no_user_profile_path", !log.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase));
            foreach (var ev in new[] { "LAUNCH", "DETECT", "GLUE", "TITLE count=2", "TITLE count=5", "MEM", "REFUSE", "CLOSE", "REGWATCH" })
                res.Add("log_has_" + ev.Replace(' ', '_').Replace("=", ""), log.Contains(" " + ev, StringComparison.Ordinal));

            exit = res.AllRequiredOk ? 0 : 1;
        }
        catch (Exception ex)
        {
            res.Add("exception", false, $"{ex.GetType().Name} hresult=0x{ex.HResult:X8} at={ex.TargetSite?.Name}");
            if (slot != null) await Cleanup(c, slot);
            exit = 1;
        }
        watchdog.Stop();
        Finish(w, tmpRoot, res, sw, exit);
    }

    private static async Task Cleanup(SpikeController c, AccountSlot slot)
    {
        try
        {
            if (slot.Proc == null) return;
            var r = await c.CloseGracefulAsync(slot, TimeSpan.FromSeconds(5));
            if (r == CloseOutcome.Timeout || r == CloseOutcome.NoWindow) await c.ForceKillAsync(slot);
        }
        catch { }
    }

    private static bool _finished;

    private static void Finish(MainWindow w, string tmpRoot, Results res, Stopwatch sw, int exit)
    {
        if (_finished) return;
        _finished = true;
        var sb = new StringBuilder();
        sb.AppendLine($"NativeSpike selftest {DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz}");
        sb.AppendLine($"root=%TEMP%\\{Path.GetFileName(tmpRoot.TrimEnd('\\'))}");   // không ghi đường dẫn có tên người dùng
        foreach (var (name, ok, req, detail) in res.Items)
            sb.AppendLine($"{(ok ? "PASS" : req ? "FAIL" : "INFO")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
        int pass = res.Items.Count(i => i.Ok), fail = res.Items.Count(i => !i.Ok && i.Required);
        sb.AppendLine($"RESULT {(exit == 0 ? "PASS" : "FAIL")} pass={pass} fail={fail} exit={exit} elapsed_s={sw.Elapsed.TotalSeconds:F1}");
        try
        {
            var logs = Path.Combine(tmpRoot, "logs");
            Directory.CreateDirectory(logs);
            File.WriteAllText(Path.Combine(logs, "selftest.txt"), sb.ToString(), new UTF8Encoding(false));
        }
        catch { }
        try { Console.Out.Write(sb.ToString()); } catch { }
        w.Close();
        Application.Current.Shutdown(exit);
    }
}
