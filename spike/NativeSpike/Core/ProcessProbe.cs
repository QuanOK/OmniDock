// Nguồn: MultiDepLao src/MultiDepLao.Core/ProcessProbe.cs (GPL-3.0) — bỏ KillTree (đóng chỉ qua PidGate), thêm snapshot PPID.
using System.Runtime.InteropServices;

namespace NativeSpike.Core;

/// <summary>Thông tin một tiến trình (không tiêu đề, không dòng lệnh). ExePath null = không đọc được.</summary>
public sealed record ProcessInfo(int Pid, string? ExePath, DateTime CreatedUtc);

public interface IProcessProbe
{
    /// <summary>null nếu không tồn tại / đã thoát. Tồn tại nhưng không đọc được: ExePath null, CreatedUtc MinValue.</summary>
    ProcessInfo? Get(int pid);
    /// <summary>pid → ppid của mọi tiến trình (Toolhelp32).</summary>
    IReadOnlyDictionary<int, int> ParentMap();
}

public sealed class WinProcessProbe : IProcessProbe
{
    public static readonly WinProcessProbe Instance = new();

    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, char[] buf, ref int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr h, out long creation, out long exit, out long kernel, out long user);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32 e);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32
    {
        public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID;
        public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }

    internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint STILL_ACTIVE = 259;

    public ProcessInfo? Get(int pid)
    {
        if (pid <= 0) return null;
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            return err == 5 ? new ProcessInfo(pid, null, DateTime.MinValue) : null;   // 5: tồn tại nhưng bị từ chối
        }
        try { return Read(h, pid); }
        finally { CloseHandle(h); }
    }

    /// <summary>Đọc thông tin từ handle đã mở (dùng chung với ProcessKiller để kiểm và tắt trên CÙNG handle).</summary>
    internal static ProcessInfo? Read(IntPtr h, int pid)
    {
        if (!GetExitCodeProcess(h, out var code) || code != STILL_ACTIVE) return null;
        if (!GetProcessTimes(h, out var creation, out _, out _, out _)) return null;
        var buf = new char[1024]; int size = buf.Length;
        string? path = QueryFullProcessImageNameW(h, 0, buf, ref size) ? new string(buf, 0, size) : null;
        return new ProcessInfo(pid, path, DateTime.FromFileTimeUtc(creation));
    }

    public IReadOnlyDictionary<int, int> ParentMap()
    {
        var map = new Dictionary<int, int>();
        var snap = CreateToolhelp32Snapshot(0x2 /*TH32CS_SNAPPROCESS*/, 0);
        if (snap == IntPtr.Zero || snap == (IntPtr)(-1)) return map;
        try
        {
            var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32FirstW(snap, ref e))
                do { map[(int)e.th32ProcessID] = (int)e.th32ParentProcessID; } while (Process32NextW(snap, ref e));
        }
        finally { CloseHandle(snap); }
        return map;
    }
}
