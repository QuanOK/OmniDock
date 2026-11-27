// Ý tưởng đóng êm từ MultiDepLao src/MultiDepLao.Win32/GracefulCloser.cs (GPL-3.0); đo RAM theo ProcessTree.cs.
using System.Diagnostics;
using System.Runtime.InteropServices;
using NativeSpike.Core;
using static NativeSpike.Win32.Native;

namespace NativeSpike.Win32;

public sealed record MemSample(int Procs, long PrivateBytes, long WorkingSetBytes)
{
    public double PrivateMb => PrivateBytes / 1048576.0;
    public double WorkingSetMb => WorkingSetBytes / 1048576.0;
}

public enum CloseOutcome { Closed, AlreadyGone, Refused, Timeout, NoWindow, Busy }

/// <summary>
/// MỌI thao tác đóng/tắt tiến trình đi qua lớp này và qua <see cref="PidGate"/> (skill an-toan-tien-trinh §3–4):
/// đóng êm = WM_CLOSE tới cửa sổ top-level của PID gốc đã chốt; ép tắt = TerminateProcess trên handle đã kiểm lại
/// (thời điểm tạo + exe dưới engines) từng PID đã chốt, lá trước gốc sau. Không có đường đóng theo tên/class.
/// </summary>
public sealed class ProcessControl
{
    private readonly SpikeRoot _root;
    private readonly PidGate _gate;
    private readonly SafeLog _log;

    public ProcessControl(SpikeRoot root, PidGate gate, SafeLog log) { _root = root; _gate = gate; _log = log; }

    public PidGate Gate => _gate;

    /// <summary>Chốt PID của TK; từ chối thì ghi <c>REFUSE pid=… reason=…</c>.</summary>
    public GateResult Verify(AccountId acc)
    {
        var r = _gate.VerifyAccount(acc);
        if (!r.Ok && !r.Gone)
        {
            int? pid = null;
            try { pid = PidRecord.TryRead(_root.PidFile(acc))?.Pid; } catch { }
            _log.Warn(acc.Value, "REFUSE", $"pid={(pid?.ToString() ?? "null")} reason={r.Reason}");
        }
        return r;
    }

    /// <summary>Gửi WM_CLOSE tới mọi cửa sổ top-level của PID gốc đã chốt. Trả về số cửa sổ đã gửi; -1 nếu chốt sai.</summary>
    public int PostClose(AccountId acc, out GateResult gate)
    {
        gate = Verify(acc);
        if (!gate.Ok) return -1;
        var p = gate.Process!;
        int sent = 0;
        foreach (var h in WindowFinder.TopLevelOf((uint)p.Pid))
        {
            if (PidOf(h) != (uint)p.Pid) continue;
            if (PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) sent++;
        }
        _log.Info(acc.Value, "CLOSE", $"mode=graceful pid={p.Pid} wm_close_sent={sent}");
        return sent;
    }

    public async Task<CloseOutcome> CloseGracefulAsync(AccountId acc, TimeSpan timeout, CancellationToken ct = default)
    {
        int sent = PostClose(acc, out var gate);
        if (gate.Gone) return CloseOutcome.AlreadyGone;
        if (!gate.Ok) return CloseOutcome.Refused;
        if (sent == 0) return CloseOutcome.NoWindow;
        var outcome = await WaitGoneAsync(gate.Process!, timeout, ct) ? CloseOutcome.Closed : CloseOutcome.Timeout;
        _log.Info(acc.Value, "CLOSE", $"mode=graceful result={outcome}");
        return outcome;
    }

    /// <summary>Ép tắt: chốt gốc, chốt từng con (PPID + thời điểm tạo sau cha + exe dưới engines), tắt lá trước gốc sau.</summary>
    public async Task<CloseOutcome> ForceKillAsync(AccountId acc, CancellationToken ct = default)
    {
        var gate = Verify(acc);
        if (gate.Gone) return CloseOutcome.AlreadyGone;
        if (!gate.Ok) return CloseOutcome.Refused;
        var refused = new List<(int Pid, RefuseReason Reason)>();
        var tree = _gate.VerifiedTree(gate.Process!, refused);
        foreach (var (pid, reason) in refused) _log.Warn(acc.Value, "REFUSE", $"pid={pid} reason={reason} scope=child");
        int killed = 0;
        foreach (var p in tree) if (TerminateVerified(acc, p)) killed++;
        var ok = await WaitGoneAsync(gate.Process!, TimeSpan.FromSeconds(5), ct);
        _log.Info(acc.Value, "CLOSE", $"mode=force tree={tree.Count} terminated={killed} result={(ok ? "Closed" : "Timeout")}");
        return ok ? CloseOutcome.Closed : CloseOutcome.Timeout;
    }

    /// <summary>Mở handle, kiểm lại danh tính TRÊN CÙNG handle (chống PID tái dùng giữa kiểm và tắt), rồi TerminateProcess.</summary>
    private bool TerminateVerified(AccountId acc, VerifiedProcess p)
    {
        if (_gate.IsSelfOrParent(p.Pid)) { _log.Warn(acc.Value, "REFUSE", $"pid={p.Pid} reason=SelfOrParent"); return false; }
        var h = OpenProcess(PROCESS_TERMINATE | PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, false, p.Pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            var info = WinProcessProbe.Read(h, p.Pid);
            if (info == null) return false;
            bool same = info.ExePath != null
                && (info.CreatedUtc - p.CreatedUtc).Duration() <= PidGate.CreatedTolerance
                && string.Equals(info.ExePath, p.ExePath, StringComparison.OrdinalIgnoreCase)
                && SpikeRoot.IsUnder(info.ExePath, _root.EnginesDir);
            if (!same) { _log.Warn(acc.Value, "REFUSE", $"pid={p.Pid} reason=IdentityMismatch scope=terminate"); return false; }
            bool ok = TerminateProcess(h, 1);
            if (!ok) _log.Warn(acc.Value, "TERMINATE", $"pid={p.Pid} win32={Marshal.GetLastWin32Error()}");
            return ok;
        }
        finally { CloseHandle(h); }
    }

    public async Task<bool> WaitGoneAsync(VerifiedProcess p, TimeSpan timeout, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            if (_gate.Recheck(p).Reason == RefuseReason.NotRunning) return true;
            if (sw.Elapsed >= timeout) return false;
            await Task.Delay(150, ct);
        }
    }

    /// <summary>Tổng private + working set theo cây tiến trình đã chốt.</summary>
    public MemSample Measure(VerifiedProcess root)
    {
        var tree = _gate.VerifiedTree(root);
        long priv = 0, ws = 0; int n = 0;
        foreach (var p in tree)
        {
            var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Pid);
            if (h == IntPtr.Zero) continue;
            try
            {
                if (GetProcessMemoryInfo(h, out var c, (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>()))
                { priv += (long)c.PrivateUsage; ws += (long)c.WorkingSetSize; n++; }
            }
            finally { CloseHandle(h); }
        }
        return new MemSample(n, priv, ws);
    }

    /// <summary>Tập PID của cây đã chốt (để lọc cửa sổ / thông báo).</summary>
    public HashSet<uint> TreePids(VerifiedProcess root) => _gate.VerifiedTree(root).Select(p => (uint)p.Pid).ToHashSet();
}
