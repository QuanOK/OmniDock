using System.Diagnostics;
using System.Text;
using System.Windows;
using NativeSpike.Core;
using NativeSpike.Win32;
using static NativeSpike.Win32.Native;

namespace NativeSpike.App;

/// <summary>
/// <c>--smoke zalopc-1,zalopc-2,...</c>: chạy đúng các đường mã của nút trên gốc thật: Bật → chờ cửa sổ → dán → đo →
/// Đóng êm → Ép tắt nếu cần → thoát. KHÔNG gõ/bấm gì vào cửa sổ app nhắn tin. Tóm tắt: &lt;root&gt;\logs\smoke.txt.
/// </summary>
public static class Smoke
{
    private sealed class Row
    {
        public string Acc = "";
        public string Launch = "-", Window = "-", Glue = "-", Pid = "-", Mem = "-", Title = "-", Data = "-", Close = "-", Gone = "-";
        public bool Ok;
        public bool Skipped;
    }

    public static async Task RunAsync(MainWindow w, IReadOnlyList<AccountId> list)
    {
        var c = w.Controller;
        var sw = Stopwatch.StartNew();
        var rows = new List<Row>();
        var started = new List<AccountSlot>();
        bool finished = false;
        var watchdog = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(6) };
        watchdog.Tick += async (_, _) =>
        {
            watchdog.Stop();
            c.Log.Warn(null, "SMOKE", "event=watchdog");
            foreach (var s in started) await CloseOne(c, s, new Row());
            if (!finished) { finished = true; Write(c, rows, sw, 3, "watchdog"); w.Close(); Application.Current.Shutdown(3); }
        };
        watchdog.Start();
        c.Log.Info(null, "SMOKE", $"event=begin accounts={string.Join("+", list)}");
        try
        {
            // 1. Bật lần lượt.
            foreach (var acc in list)
            {
                var s = c.SlotOf(acc);
                var row = new Row { Acc = acc.Value };
                rows.Add(row);
                w.Select(s);
                bool ok = await c.StartAsync(s);
                row.Launch = ok ? $"ok pid={s.Proc!.Pid}" : s.Status;
                if (!ok) { row.Skipped = s.Status == "Chưa có engine"; continue; }
                started.Add(s);
                // chờ cửa sổ đầu tiên trước khi bật TK sau (tránh hai Zalo tranh nhau lúc khởi động)
                await SelfTest.WaitUntil(() => s.Attached, TimeSpan.FromSeconds(60), c.Tick, 500);
            }

            // 2. Mỗi TK: chọn, chờ ổn định, kiểm dán/PID/RAM/tiêu đề.
            foreach (var s in started)
            {
                var row = rows.First(r => r.Acc == s.Acc.Value);
                w.Select(s);
                await SelfTest.WaitUntil(() => s.Attached && c.CheckGlue(s) is { RectMatch: true }, TimeSpan.FromSeconds(45), c.Tick, 500);
                await Task.Delay(2500);          // để app tự đổi cửa sổ (splash → QR) nếu có
                await SelfTest.WaitUntil(() => s.Attached && c.CheckGlue(s) is { RectMatch: true }, TimeSpan.FromSeconds(10), c.Tick, 500);
                var rep = c.LogGlue(s, "smoke");
                row.Window = s.MainHwnd != IntPtr.Zero ? $"ok class={rep?.ClassName} {rep?.Rect.Width}x{rep?.Rect.Height} fixed={rep?.Fixed}" : "KHÔNG";
                row.Glue = rep == null ? "KHÔNG" : $"match={rep.RectMatch} owner_host={rep.OwnerIsHost} toplevel={rep.TopLevel} framed={rep.Framed}";
                var g = c.Gate.VerifyAccount(s.Acc);
                var tree = g.Ok ? c.Ctl.TreePids(g.Process!) : new HashSet<uint>();
                bool winInTree = s.MainHwnd != IntPtr.Zero && tree.Contains(PidOf(s.MainHwnd));
                row.Pid = g.Ok ? $"ok root={g.Process!.Pid} tree={tree.Count} window_in_tree={winInTree}" : $"FAIL {g.Reason}";
                var m = c.Measure(s, "smoke");
                row.Mem = m == null ? "null" : $"private={m.PrivateMb:F0}MB ws={m.WorkingSetMb:F0}MB procs={m.Procs}";
                var t = c.Titles.Last(s.Acc.Value);
                row.Title = t?.ToLogFields() ?? "null";
                // Dữ liệu nằm trong thư mục TK: Telegram → <acc>\tdata (theo -workdir); Zalo → <acc>\AppData\Roaming\ZaloData.
                var accDir = c.Root.AccountDir(s.Acc);
                bool dataIn = await SelfTest.WaitUntil(() => Directory.Exists(s.Acc.Platform == NativePlatform.TelegramDesktop
                    ? Path.Combine(accDir, "tdata") : Path.Combine(accDir, "AppData", "Roaming", "ZaloData")), TimeSpan.FromSeconds(10), null, 500);
                row.Data = $"in_account_dir={dataIn}";
                c.Log.Info(s.Acc.Value, "SMOKE", $"event=data in_account_dir={(dataIn ? "true" : "false")}");
                row.Ok = rep is { RectMatch: true, OwnerIsHost: true, TopLevel: true } && g.Ok && winInTree && m is { PrivateBytes: > 0 } && dataIn;
            }

            // 3. Song song: mọi TK đã bật còn sống cùng lúc?
            bool allAlive = started.All(s => s.Proc != null && c.Gate.Recheck(s.Proc).Ok);
            c.Log.Info(null, "SMOKE", $"event=parallel alive={started.Count(s => s.Proc != null)} of={started.Count} all={(allAlive ? "true" : "false")}");

            // 4. Chọn lần lượt để kiểm TK không chọn bị ẩn.
            foreach (var s in started)
            {
                w.Select(s);
                await Task.Delay(800);
                c.Tick();
                var others = started.Where(o => o != s && o.MainHwnd != IntPtr.Zero).All(o => !IsWindowVisible(o.MainHwnd) || o.Glue is { UserHidden: true });
                c.Log.Info(s.Acc.Value, "SMOKE", $"event=select shown_match={(c.CheckGlue(s) is { RectMatch: true } ? "true" : "false")} others_hidden={(others ? "true" : "false")}");
            }

            // 5. Đóng từng TK: Đóng êm, nếu không thoát thì Ép tắt (cùng đường mã của nút).
            foreach (var s in started)
            {
                var row = rows.First(r => r.Acc == s.Acc.Value);
                await CloseOne(c, s, row);
            }
            int exit = rows.Where(r => !r.Skipped).All(r => r.Ok) ? 0 : 1;
            finished = true;
            watchdog.Stop();
            var flagged = c.Reg.Check(c.Log, null, "smoke_end");
            Write(c, rows, sw, exit, $"parallel_all_alive={allAlive} regwatch_flagged={(flagged.Count == 0 ? "none" : string.Join(",", flagged))}");
            w.Close();
            Application.Current.Shutdown(exit);
        }
        catch (Exception ex)
        {
            c.Log.Error(null, "SMOKE", $"event=exception error={ex.GetType().Name}");
            foreach (var s in started) await CloseOne(c, s, new Row());
            if (!finished) { finished = true; Write(c, rows, sw, 1, $"exception {ex.GetType().Name} hresult=0x{ex.HResult:X8}"); w.Close(); Application.Current.Shutdown(1); }
        }
    }

    private static async Task CloseOne(SpikeController c, AccountSlot s, Row row)
    {
        try
        {
            var proc = s.Proc;
            if (proc == null) { if (row.Close == "-") row.Close = "đã tắt"; return; }
            var r = await c.CloseGracefulAsync(s, TimeSpan.FromSeconds(10));
            row.Close = "graceful=" + r;
            if (r is CloseOutcome.Timeout or CloseOutcome.NoWindow)
            {
                var f = await c.ForceKillAsync(s);
                row.Close += " force=" + f;
            }
            await Task.Delay(1500);
            var tree = c.Gate.VerifiedTree(proc);
            bool rootGone = c.Gate.Recheck(proc).Reason == RefuseReason.NotRunning;
            row.Gone = $"root_gone={rootGone} tree_left={(rootGone ? 0 : tree.Count)}";
            if (!rootGone) row.Ok = false;
        }
        catch (Exception ex) { row.Close = "exception " + ex.GetType().Name; row.Ok = false; }
    }

    private static void Write(SpikeController c, List<Row> rows, Stopwatch sw, int exit, string note)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"NativeSpike smoke {DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz} elapsed_s={sw.Elapsed.TotalSeconds:F0} exit={exit} {note}");
        foreach (var r in rows)
        {
            sb.AppendLine($"[{r.Acc}] {(r.Skipped ? "SKIP" : r.Ok ? "PASS" : "FAIL")}");
            sb.AppendLine($"  launch: {r.Launch}");
            sb.AppendLine($"  window: {r.Window}");
            sb.AppendLine($"  glue:   {r.Glue}");
            sb.AppendLine($"  pid:    {r.Pid}");
            sb.AppendLine($"  mem:    {r.Mem}");
            sb.AppendLine($"  title:  {r.Title}");
            sb.AppendLine($"  data:   {r.Data}");
            sb.AppendLine($"  close:  {r.Close} {r.Gone}");
        }
        try { File.WriteAllText(Path.Combine(c.Root.LogsDir, "smoke.txt"), sb.ToString(), new UTF8Encoding(false)); } catch { }
        c.Log.Info(null, "SMOKE", $"event=end exit={exit}");
    }
}
