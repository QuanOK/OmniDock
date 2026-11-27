// Nguồn: MultiDepLao src/MultiDepLao.Win32/ProcessTree.cs (GPL-3.0) — mở rộng lấy cả PrivateUsage, WorkingSetSize và kiểm thời điểm tạo (chống PID tái dùng)
using System.Runtime.InteropServices;

namespace WebSpike.Core;

/// <summary>Đo RAM cây tiến trình qua Win32 Toolhelp32 + GetProcessMemoryInfo + GetProcessTimes (không WMI).</summary>
public static class ProcessMemory
{
    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public UIntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_MEMORY_COUNTERS_EX
    {
        public uint cb;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize;
        public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage;
        public UIntPtr QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage;
        public UIntPtr PeakPagefileUsage;
        public UIntPtr PrivateUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public long ToInt64() => ((long)dwHighDateTime << 32) | dwLowDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(
        IntPtr hProcess,
        out FILETIME lpCreationTime,
        out FILETIME lpExitTime,
        out FILETIME lpKernelTime,
        out FILETIME lpUserTime);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS_EX ppsmemCounters, uint cb);

    /// <summary>Lấy thời điểm tạo tiến trình (FILETIME ticks) để loại tiến trình con mồ côi do PID tái dùng; null nếu không mở được.</summary>
    public static long? GetCreationTimeTicks(uint pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            return GetProcessTimes(h, out var created, out _, out _, out _) ? created.ToInt64() : null;
        }
        finally { CloseHandle(h); }
    }

    /// <summary>Tập PID gốc cùng mọi hậu duệ theo snapshot Toolhelp32, lọc theo thời điểm tạo (con không thể cũ hơn cha).</summary>
    public static HashSet<uint> Descendants(uint rootPid)
    {
        var parentOf = new Dictionary<uint, uint>();
        var snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap != IntPtr.Zero && snap != (IntPtr)(-1))
        {
            try
            {
                var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
                if (Process32FirstW(snap, ref entry))
                {
                    do { parentOf[entry.th32ProcessID] = entry.th32ParentProcessID; }
                    while (Process32NextW(snap, ref entry));
                }
            }
            finally { CloseHandle(snap); }
        }

        var creationCache = new Dictionary<uint, long?> { [rootPid] = GetCreationTimeTicks(rootPid) };
        long? CreatedOf(uint pid)
        {
            if (!creationCache.TryGetValue(pid, out var t))
            {
                t = GetCreationTimeTicks(pid);
                creationCache[pid] = t;
            }
            return t;
        }

        var set = new HashSet<uint> { rootPid };
        bool added = true;
        while (added)
        {
            added = false;
            foreach (var kv in parentOf)
            {
                if (kv.Key != kv.Value && !set.Contains(kv.Key) && set.Contains(kv.Value))
                {
                    var parentTime = CreatedOf(kv.Value);
                    var childTime = CreatedOf(kv.Key);
                    // Nếu đọc được cả 2 mốc và tiến trình "con" tạo TRƯỚC tiến trình "cha" -> PID cha đã bị tái dùng, bỏ qua.
                    if (parentTime.HasValue && childTime.HasValue && childTime.Value < parentTime.Value)
                        continue;

                    set.Add(kv.Key);
                    added = true;
                }
            }
        }
        return set;
    }

    /// <summary>(PrivateBytes, WorkingSetBytes) của một PID; (0, 0) nếu không mở được.</summary>
    public static (long PrivateBytes, long WorkingSetBytes) MeasureProcess(uint pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return (0, 0);
        try
        {
            var cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>();
            if (GetProcessMemoryInfo(h, out var counters, cb))
                return ((long)counters.PrivateUsage, (long)counters.WorkingSetSize);
            return (0, 0);
        }
        finally { CloseHandle(h); }
    }

    /// <summary>Đo tổng số tiến trình, Private Bytes và Working Set của cả cây bắt đầu từ rootPid.</summary>
    public static MemorySample MeasureTree(uint rootPid)
    {
        if (rootPid == 0) return default;
        var pids = Descendants(rootPid);
        long priv = 0, ws = 0;
        int alive = 0;
        foreach (var pid in pids)
        {
            var (p, w) = MeasureProcess(pid);
            if (p > 0 || w > 0)
            {
                alive++;
                priv += p;
                ws += w;
            }
        }
        return new MemorySample(alive, priv, ws);
    }
}
