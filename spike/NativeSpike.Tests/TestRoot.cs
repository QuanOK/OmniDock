using NativeSpike.Core;

namespace NativeSpike.Tests;

/// <summary>Gốc tạm cho test (không bao giờ đụng %LOCALAPPDATA%\OmniDock-Spike thật).</summary>
public sealed class TestRoot : IDisposable
{
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "od-native-tests-" + Guid.NewGuid().ToString("N"));
    public SpikeRoot Root { get; }

    public TestRoot() { Directory.CreateDirectory(Dir); Root = new SpikeRoot(Dir); }

    public void Dispose()
    {
        try { if (Dir.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) Directory.Delete(Dir, true); } catch { }
    }
}

public sealed class FakeProbe : IProcessProbe
{
    public readonly Dictionary<int, ProcessInfo> Procs = new();
    public readonly Dictionary<int, int> Parents = new();

    public ProcessInfo? Get(int pid) => Procs.TryGetValue(pid, out var p) ? p : null;
    public IReadOnlyDictionary<int, int> ParentMap() => Parents;

    public void Add(int pid, string? exe, DateTime created, int ppid = 0)
    {
        Procs[pid] = new ProcessInfo(pid, exe, created);
        Parents[pid] = ppid;
    }
}
