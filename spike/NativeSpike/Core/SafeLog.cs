// Ý tưởng từ MultiDepLao src/MultiDepLao.Core/Log.cs (GPL-3.0); định dạng dòng theo S0-SPEC §3.
using System.Globalization;
using System.Text;

namespace NativeSpike.Core;

/// <summary>
/// Log một dòng một sự kiện, UTF-8, ghi nối:
/// <c>2026-11-27T20:00:00.000+07:00 INFO [zalopc-1] TITLE count=null shape="a" brand=Zalo</c>.
/// Chỉ nhận trường đã làm sạch (count/shape/brand, PID, tên exe, MB, class...). KHÔNG đưa tiêu đề thô vào đây.
/// </summary>
public sealed class SafeLog
{
    private readonly string _file;
    private readonly Func<DateTimeOffset> _now;
    private readonly object _lock = new();

    public event Action<string>? LineWritten;

    public string FilePath => _file;

    public SafeLog(string file, Func<DateTimeOffset>? now = null)
    {
        _file = file;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    public static string FormatLine(DateTimeOffset t, string level, string? acc, string evt, string? fields)
    {
        var sb = new StringBuilder();
        sb.Append(t.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture)).Append(' ').Append(level);
        if (!string.IsNullOrEmpty(acc)) sb.Append(" [").Append(acc).Append(']');
        sb.Append(' ').Append(evt);
        if (!string.IsNullOrEmpty(fields)) sb.Append(' ').Append(OneLine(fields));
        return sb.ToString();
    }

    private static string OneLine(string s) => s.Replace('\r', ' ').Replace('\n', ' ');

    public void Info(string? acc, string evt, string? fields = null) => Write("INFO", acc, evt, fields);
    public void Warn(string? acc, string evt, string? fields = null) => Write("WARN", acc, evt, fields);
    public void Error(string? acc, string evt, string? fields = null) => Write("ERROR", acc, evt, fields);

    public void Write(string level, string? acc, string evt, string? fields)
    {
        var line = FormatLine(_now(), level, acc, evt, fields);
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                File.AppendAllText(_file, line + Environment.NewLine, new UTF8Encoding(false));
            }
        }
        catch { /* log không được làm hỏng app */ }
        try { LineWritten?.Invoke(line); } catch { /* bỏ qua */ }
    }

    /// <summary>native-mem.csv: time,acc,procs,private_mb,ws_mb</summary>
    private static readonly object CsvLock = new();

    public static void AppendMemCsv(string csv, DateTimeOffset t, string acc, int procs, double privateMb, double wsMb)
    {
        try
        {
            lock (CsvLock) AppendMemCsvLocked(csv, t, acc, procs, privateMb, wsMb);
        }
        catch { /* bỏ qua */ }
    }

    private static void AppendMemCsvLocked(string csv, DateTimeOffset t, string acc, int procs, double privateMb, double wsMb)
    {
        {
            Directory.CreateDirectory(Path.GetDirectoryName(csv)!);
            bool header = !File.Exists(csv);
            var line = string.Create(CultureInfo.InvariantCulture,
                $"{t:yyyy-MM-dd'T'HH:mm:ss.fffzzz},{acc},{procs},{privateMb:F1},{wsMb:F1}");
            File.AppendAllText(csv, (header ? "time,acc,procs,private_mb,ws_mb" + Environment.NewLine : "") + line + Environment.NewLine,
                new UTF8Encoding(false));
        }
    }
}
