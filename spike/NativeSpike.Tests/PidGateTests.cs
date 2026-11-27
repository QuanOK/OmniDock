using NativeSpike.Core;

namespace NativeSpike.Tests;

public class PidGateTests : IDisposable
{
    private readonly TestRoot _t = new();
    private readonly FakeProbe _probe = new();
    private readonly AccountId _acc = AccountId.Parse("zalopc-1");
    private static readonly DateTime T0 = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
    private const int Self = 9000;

    private string Exe => Path.Combine(_t.Root.ZaloNoCapRoot, "26.11.12", "Zalo.exe");
    private PidGate Gate() => new(_t.Root, _probe, Self);

    public PidGateTests() { _probe.Add(Self, @"C:\x\NativeSpike.exe", T0, ppid: 8000); _probe.Add(8000, @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", T0.AddHours(-1)); }

    public void Dispose() => _t.Dispose();

    private void WritePid(int pid, DateTime created, string exe)
    {
        Directory.CreateDirectory(_t.Root.AccountDir(_acc));
        new PidRecord(pid, created, exe).WriteAtomic(_t.Root.PidFile(_acc));
    }

    [Fact]
    public void Valid_record_passes()
    {
        _probe.Add(100, Exe, T0);
        WritePid(100, T0, Exe);
        var r = Gate().VerifyAccount(_acc);
        Assert.True(r.Ok, r.Detail);
        Assert.Equal(100, r.Process!.Pid);
    }

    [Fact]
    public void Created_time_mismatch_refused()
    {
        _probe.Add(100, Exe, T0.AddSeconds(5));   // PID tái dùng
        WritePid(100, T0, Exe);
        Assert.Equal(RefuseReason.IdentityMismatch, Gate().VerifyAccount(_acc).Reason);
    }

    [Fact]
    public void Exe_outside_engines_refused()
    {
        var real = @"C:\Users\x\AppData\Local\Programs\Zalo\Zalo-26.11.12\Zalo.exe";
        _probe.Add(100, real, T0);
        WritePid(100, T0, real);
        var r = Gate().VerifyAccount(_acc);
        Assert.False(r.Ok);
        Assert.Equal(RefuseReason.OutsideEngines, r.Reason);
        Assert.False(r.Gone);
    }

    [Fact]
    public void Exe_differs_from_record_refused()
    {
        _probe.Add(100, Exe, T0);
        WritePid(100, T0, Path.Combine(_t.Root.EnginesDir, "other", "Zalo.exe"));
        Assert.Equal(RefuseReason.ExeMismatch, Gate().VerifyAccount(_acc).Reason);
    }

    [Theory]
    [InlineData("{ hỏng")]
    [InlineData("1234")]
    [InlineData("{\"pid\":0,\"createdUtcTicks\":1,\"exe\":\"x\"}")]
    [InlineData("{\"pid\":5,\"createdUtcTicks\":0,\"exe\":\"x\"}")]
    [InlineData("{\"pid\":5,\"createdUtcTicks\":638000000000000000}")]
    [InlineData("")]
    public void Broken_pid_file_refused(string content)
    {
        Directory.CreateDirectory(_t.Root.AccountDir(_acc));
        File.WriteAllText(_t.Root.PidFile(_acc), content);
        var r = Gate().VerifyAccount(_acc);
        Assert.Equal(RefuseReason.BadPidFile, r.Reason);
        Assert.False(r.Gone);
    }

    [Fact]
    public void Missing_pid_file_is_gone_not_refused()
    {
        var r = Gate().VerifyAccount(_acc);
        Assert.Equal(RefuseReason.NoPidFile, r.Reason);
        Assert.True(r.Gone);
    }

    [Fact]
    public void Dead_process_is_gone()
    {
        WritePid(100, T0, Exe);
        var r = Gate().VerifyAccount(_acc);
        Assert.Equal(RefuseReason.NotRunning, r.Reason);
        Assert.True(r.Gone);
    }

    [Fact]
    public void Self_and_parent_refused()
    {
        WritePid(Self, T0, @"C:\x\NativeSpike.exe");
        Assert.Equal(RefuseReason.SelfOrParent, Gate().VerifyAccount(_acc).Reason);
        WritePid(8000, T0.AddHours(-1), @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe");
        Assert.Equal(RefuseReason.SelfOrParent, Gate().VerifyAccount(_acc).Reason);
    }

    [Fact]
    public void Access_denied_refused()
    {
        _probe.Procs[100] = new ProcessInfo(100, null, DateTime.MinValue);
        WritePid(100, T0, Exe);
        Assert.Equal(RefuseReason.AccessDenied, Gate().VerifyAccount(_acc).Reason);
    }

    [Fact]
    public void Tree_leaves_first_and_filters_unverified_children()
    {
        _probe.Add(100, Exe, T0);
        _probe.Add(101, Exe, T0.AddSeconds(1), ppid: 100);
        _probe.Add(102, Exe, T0.AddSeconds(2), ppid: 101);                         // cháu
        _probe.Add(103, Exe, T0.AddSeconds(-30), ppid: 100);                       // tạo TRƯỚC cha: PID cha tái dùng → không thuộc cây
        _probe.Add(104, @"C:\Windows\System32\conhost.exe", T0.AddSeconds(1), ppid: 100); // ngoài engines
        _probe.Add(105, Exe, T0.AddSeconds(1), ppid: 103);                         // con của tiến trình bị loại
        var refused = new List<(int, RefuseReason)>();
        var tree = Gate().VerifiedTree(new VerifiedProcess(100, T0, Exe), refused);
        Assert.Equal(new[] { 102, 101, 100 }, tree.Select(p => p.Pid).ToArray());
        Assert.Contains((103, RefuseReason.NotInTree), refused);
        Assert.Contains((104, RefuseReason.OutsideEngines), refused);
        Assert.DoesNotContain(tree, p => p.Pid == 105);
    }

    [Fact]
    public void Recheck_detects_reuse()
    {
        _probe.Add(100, Exe, T0);
        var g = Gate();
        var vp = new VerifiedProcess(100, T0, Exe);
        Assert.True(g.Recheck(vp).Ok);
        _probe.Add(100, Exe, T0.AddMinutes(1));
        Assert.Equal(RefuseReason.IdentityMismatch, g.Recheck(vp).Reason);
        _probe.Procs.Remove(100);
        Assert.Equal(RefuseReason.NotRunning, g.Recheck(vp).Reason);
    }

    [Fact]
    public void Pid_record_roundtrip()
    {
        var f = Path.Combine(_t.Dir, "od.pid");
        new PidRecord(42, T0, Exe).WriteAtomic(f);
        var r = PidRecord.TryRead(f);
        Assert.Equal(new PidRecord(42, T0, Exe), r);
    }
}

public class GluePolicyTests
{
    [Fact]
    public void Off_detection_with_tolerance()
    {
        var t = NativeSpike.Win32.Native.RECT.FromXywh(100, 100, 800, 600);
        Assert.False(NativeSpike.Win32.GluePolicy.IsOff(NativeSpike.Win32.Native.RECT.FromXywh(101, 100, 800, 601), t));
        Assert.True(NativeSpike.Win32.GluePolicy.IsOff(NativeSpike.Win32.Native.RECT.FromXywh(103, 100, 800, 600), t));
        var d = NativeSpike.Win32.GluePolicy.Decide(NativeSpike.Win32.Native.RECT.FromXywh(0, 0, 10, 10), t, DateTime.Now, DateTime.Now, false);
        Assert.True(d.Off);
        Assert.False(d.Correct);   // throttle
    }
}
