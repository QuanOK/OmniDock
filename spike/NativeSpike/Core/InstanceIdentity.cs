// Nguồn: MultiDepLao src/MultiDepLao.Core/InstanceIdentity.cs (GPL-3.0) — viết lại theo skill an-toan-tien-trinh §3:
// od.pid (PID + thời điểm tạo + exe), exe dưới <root>\engines\, không phải tiến trình hiện tại/cha, cây con chốt theo PPID + thời điểm tạo.
using System.Text.Json;

namespace NativeSpike.Core;

/// <summary>Nội dung od.pid: JSON {"pid":n,"createdUtcTicks":n,"exe":"..."}.</summary>
public sealed record PidRecord(int Pid, DateTime CreatedUtc, string Exe)
{
    private sealed class Dto
    {
        public int Pid { get; set; }
        public long CreatedUtcTicks { get; set; }
        public string? Exe { get; set; }
    }

    /// <summary>null nếu thiếu/hỏng/thiếu trường.</summary>
    public static PidRecord? TryRead(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            var text = File.ReadAllText(file).Trim().TrimStart('﻿');
            var dto = JsonSerializer.Deserialize<Dto>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (dto == null || dto.Pid <= 0 || dto.CreatedUtcTicks <= 0 || dto.CreatedUtcTicks > DateTime.MaxValue.Ticks
                || string.IsNullOrWhiteSpace(dto.Exe)) return null;
            return new PidRecord(dto.Pid, new DateTime(dto.CreatedUtcTicks, DateTimeKind.Utc), dto.Exe);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    public string Serialize() => JsonSerializer.Serialize(new Dto { Pid = Pid, CreatedUtcTicks = CreatedUtc.ToUniversalTime().Ticks, Exe = Exe });

    public void WriteAtomic(string file) => AtomicFile.WriteAllText(file, Serialize());
}

public enum RefuseReason { None, NoPidFile, BadPidFile, NotRunning, AccessDenied, IdentityMismatch, OutsideEngines, ExeMismatch, SelfOrParent, NotInTree }

/// <summary>Tiến trình đã qua chốt: PID + thời điểm tạo + exe (đọc trực tiếp từ tiến trình).</summary>
public sealed record VerifiedProcess(int Pid, DateTime CreatedUtc, string ExePath);

public sealed record GateResult(VerifiedProcess? Process, RefuseReason Reason, string Detail)
{
    public bool Ok => Process != null;
    /// <summary>Tiến trình đã không còn (không phải từ chối, chỉ là không có gì để đóng).</summary>
    public bool Gone => Reason is RefuseReason.NoPidFile or RefuseReason.NotRunning;
    public static GateResult Pass(VerifiedProcess p) => new(p, RefuseReason.None, "ok");
    public static GateResult Fail(RefuseReason r, string d) => new(null, r, d);
}

/// <summary>
/// Chốt PID (skill an-toan-tien-trinh §3). Chỉ cho thao tác khi TẤT CẢ đúng: có od.pid, còn sống, thời điểm tạo khớp,
/// exe nằm dưới &lt;root&gt;\engines\ và trùng exe ghi trong od.pid, không phải tiến trình hiện tại / cha của nó.
/// </summary>
public sealed class PidGate
{
    /// <summary>Thời điểm tạo ghi từ cùng API (GetProcessTimes) nên khớp gần tuyệt đối; dung sai nhỏ cho làm tròn.</summary>
    public static readonly TimeSpan CreatedTolerance = TimeSpan.FromMilliseconds(500);

    private readonly SpikeRoot _root;
    private readonly IProcessProbe _probe;
    private readonly int _selfPid;

    public PidGate(SpikeRoot root, IProcessProbe probe, int? selfPid = null)
    { _root = root; _probe = probe; _selfPid = selfPid ?? Environment.ProcessId; }

    private int? ParentOfSelf(IReadOnlyDictionary<int, int>? map = null)
    {
        try { return (map ?? _probe.ParentMap()).TryGetValue(_selfPid, out var pp) ? pp : null; }
        catch { return null; }
    }

    /// <summary>PID là tiến trình hiện tại hoặc cha của nó (không bao giờ được đóng).</summary>
    public bool IsSelfOrParent(int pid) => pid == _selfPid || pid == ParentOfSelf();

    public GateResult VerifyAccount(AccountId acc)
    {
        string file;
        try { file = _root.PidFile(acc); }
        catch (ArgumentException e) { return GateResult.Fail(RefuseReason.BadPidFile, e.Message); }
        if (!File.Exists(file)) return GateResult.Fail(RefuseReason.NoPidFile, "thiếu od.pid");
        var rec = PidRecord.TryRead(file);
        if (rec == null) return GateResult.Fail(RefuseReason.BadPidFile, "od.pid hỏng");
        return VerifyRecord(rec);
    }

    public GateResult VerifyRecord(PidRecord rec)
    {
        if (rec.Pid == _selfPid || rec.Pid == ParentOfSelf())
            return GateResult.Fail(RefuseReason.SelfOrParent, "là tiến trình hiện tại hoặc cha của nó");
        var info = _probe.Get(rec.Pid);
        if (info == null) return GateResult.Fail(RefuseReason.NotRunning, "tiến trình không còn");
        return Check(info, rec.CreatedUtc, rec.Exe);
    }

    private GateResult Check(ProcessInfo info, DateTime expectCreatedUtc, string? expectExe)
    {
        if (info.ExePath == null || info.CreatedUtc == DateTime.MinValue)
            return GateResult.Fail(RefuseReason.AccessDenied, "không đọc được tiến trình");
        if ((info.CreatedUtc - expectCreatedUtc).Duration() > CreatedTolerance)
            return GateResult.Fail(RefuseReason.IdentityMismatch, "thời điểm tạo lệch od.pid (PID tái dùng)");
        if (!SpikeRoot.IsUnder(info.ExePath, _root.EnginesDir))
            return GateResult.Fail(RefuseReason.OutsideEngines, "exe nằm ngoài engines");
        if (expectExe != null)
        {
            string a, b;
            try { a = Path.GetFullPath(expectExe); b = Path.GetFullPath(info.ExePath); }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            { return GateResult.Fail(RefuseReason.BadPidFile, "exe trong od.pid không hợp lệ"); }
            if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return GateResult.Fail(RefuseReason.ExeMismatch, "exe khác od.pid");
        }
        return GateResult.Pass(new VerifiedProcess(info.Pid, info.CreatedUtc, info.ExePath));
    }

    /// <summary>Kiểm lại một tiến trình đã chốt ngay trước thao tác (còn sống + cùng thời điểm tạo + exe).</summary>
    public GateResult Recheck(VerifiedProcess p)
    {
        if (p.Pid == _selfPid) return GateResult.Fail(RefuseReason.SelfOrParent, "là tiến trình hiện tại");
        var info = _probe.Get(p.Pid);
        if (info == null) return GateResult.Fail(RefuseReason.NotRunning, "tiến trình không còn");
        return Check(info, p.CreatedUtc, p.ExePath);
    }

    /// <summary>
    /// Cây tiến trình đã chốt của <paramref name="root"/>: con cháu theo PPID, mỗi con tạo SAU cha (chống PID tái dùng)
    /// và exe dưới engines. Thứ tự: lá trước, gốc cuối. Con không qua chốt bị bỏ qua (kèm lý do trong <paramref name="refused"/>).
    /// </summary>
    public IReadOnlyList<VerifiedProcess> VerifiedTree(VerifiedProcess root, List<(int Pid, RefuseReason Reason)>? refused = null,
        IReadOnlyDictionary<int, int>? parentMap = null)
    {
        var map = parentMap ?? _probe.ParentMap();
        int? selfParent = ParentOfSelf(map);
        var children = new Dictionary<int, List<int>>();
        foreach (var kv in map)
        {
            if (kv.Key == kv.Value) continue;
            if (!children.TryGetValue(kv.Value, out var l)) children[kv.Value] = l = new List<int>();
            l.Add(kv.Key);
        }
        var result = new List<(VerifiedProcess P, int Depth)> { (root, 0) };
        var seen = new HashSet<int> { root.Pid };
        var queue = new Queue<(VerifiedProcess P, int Depth)>();
        queue.Enqueue((root, 0));
        while (queue.Count > 0)
        {
            var (parent, depth) = queue.Dequeue();
            if (!children.TryGetValue(parent.Pid, out var kids)) continue;
            foreach (var kid in kids)
            {
                if (!seen.Add(kid)) continue;
                if (kid == _selfPid || kid == selfParent) { refused?.Add((kid, RefuseReason.SelfOrParent)); continue; }
                var info = _probe.Get(kid);
                if (info == null) continue;
                if (info.ExePath == null || info.CreatedUtc == DateTime.MinValue) { refused?.Add((kid, RefuseReason.AccessDenied)); continue; }
                // Trên Windows con luôn tạo sau (hoặc cùng lúc) cha; tạo trước cha = PPID trỏ tới PID đã tái dùng.
                if (info.CreatedUtc < parent.CreatedUtc) { refused?.Add((kid, RefuseReason.NotInTree)); continue; }
                if (!SpikeRoot.IsUnder(info.ExePath, _root.EnginesDir)) { refused?.Add((kid, RefuseReason.OutsideEngines)); continue; }
                var vp = new VerifiedProcess(kid, info.CreatedUtc, info.ExePath);
                result.Add((vp, depth + 1));
                queue.Enqueue((vp, depth + 1));
            }
        }
        return result.OrderByDescending(x => x.Depth).Select(x => x.P).ToList();
    }
}
