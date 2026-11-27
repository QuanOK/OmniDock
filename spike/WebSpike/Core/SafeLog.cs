// Nguồn: MultiDepLao src/MultiDepLao.Core/Log.cs (GPL-3.0) — định dạng chặt theo S0-SPEC §3
using System.Globalization;
using System.IO;
using System.Text;

namespace WebSpike.Core;

/// <summary>
/// Ghi log theo hợp đồng S0-SPEC §3: một dòng một sự kiện, UTF-8, ghi nối.
/// Chỉ cung cấp các phương thức có kiểu đầu vào đã làm sạch để ngăn tuyệt đối rò rỉ nội dung nhạy cảm.
/// </summary>
public sealed class SafeLog
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly string _logPath;
    private readonly string _csvPath;
    private readonly object _lock = new();
    private readonly Func<DateTimeOffset> _clock;

    public SafeLog(SpikeRoot root, Func<DateTimeOffset>? clock = null)
        : this(root.WebLogFile, root.WebMemCsvFile, clock) { }

    public SafeLog(string logPath, string csvPath, Func<DateTimeOffset>? clock = null)
    {
        _logPath = Path.GetFullPath(logPath);
        _csvPath = Path.GetFullPath(csvPath);
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    public string FormatLine(string level, string scope, string body)
    {
        var ts = _clock().ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        return $"{ts} {level} [{SanitizeToken(scope)}] {body}";
    }

    public void LogApp(string action, string mode) =>
        Write("INFO", "app", $"APP action={SanitizeToken(action)} mode={SanitizeToken(mode)}");

    public void LogAccountState(string acc, string state, string? detail = null)
    {
        var msg = detail == null
            ? $"STATE state={SanitizeToken(state)}"
            : $"STATE state={SanitizeToken(state)} detail={SanitizeToken(detail)}";
        Write("INFO", acc, msg);
    }

    public void LogTitle(string acc, TitleBadgeResult badge)
    {
        var countStr = badge.Count.HasValue
            ? badge.Count.Value.ToString(CultureInfo.InvariantCulture)
            : "null";
        var brandStr = string.IsNullOrEmpty(badge.Brand) ? "none" : SanitizeToken(badge.Brand);
        // badge.Shape đã qua TitleBadge.BuildShape (không có chữ cái ngoài 'a', không có ngoặc kép/xuống dòng).
        Write("INFO", acc, $"TITLE count={countStr} shape=\"{badge.Shape}\" brand={brandStr}");
    }

    public void LogFavicon(string acc, string kind, bool changed, bool? zaloUnread = null, int? zaloCount = null)
    {
        var sb = new StringBuilder();
        sb.Append($"FAVICON kind={SanitizeToken(kind)} changed={(changed ? 1 : 0)}");
        if (zaloUnread.HasValue)
            sb.Append($" unread={(zaloUnread.Value ? "true" : "false")}");
        if (zaloCount.HasValue)
            sb.Append($" count={zaloCount.Value.ToString(CultureInfo.InvariantCulture)}");
        Write("INFO", acc, sb.ToString());
    }

    public void LogNotify(string acc, int totalCount) =>
        Write("INFO", acc, $"NOTIFY n={totalCount.ToString(CultureInfo.InvariantCulture)}");

    public void LogPermission(string acc, string kind, string decision, string hostOnly) =>
        Write("INFO", acc, $"PERMISSION kind={SanitizeToken(kind)} decision={SanitizeToken(decision)} host={SanitizeToken(hostOnly)}");

    public void LogScreenCapture(string acc, string decision) =>
        Write("INFO", acc, $"SCREENCAP decision={SanitizeToken(decision)}");

    public void LogDownloadStart(string acc, string safeExt) =>
        Write("INFO", acc, $"DOWNLOAD start ext={SanitizeToken(safeExt)}");

    public void LogDownloadDone(string acc, long bytes, bool inAccountDir, string state) =>
        Write("INFO", acc,
            $"DOWNLOAD done bytes={bytes.ToString(CultureInfo.InvariantCulture)} in_account_dir={(inAccountDir ? "true" : "false")} state={SanitizeToken(state)}");

    public void LogNewWindow(string acc, string hostOnly, string action) =>
        Write("INFO", acc, $"NEWWIN host={SanitizeToken(hostOnly)} action={SanitizeToken(action)}");

    public void LogSleep(string acc, string action, bool ok) =>
        Write("INFO", acc, $"SLEEP action={SanitizeToken(action)} ok={(ok ? "true" : "false")}");

    public void LogLowMem(string acc, bool enabled) =>
        Write("INFO", acc, $"LOWMEM enabled={(enabled ? "true" : "false")}");

    public void LogError(string acc, string action, string exceptionType, int hresult) =>
        Write("WARN", acc, $"ERROR action={SanitizeToken(action)} type={SanitizeToken(exceptionType)} hr=0x{hresult:X8}");

    public void LogProcessFailed(string acc, string kind) =>
        Write("WARN", acc, $"PROCFAIL kind={SanitizeToken(kind)}");

    public void LogSelftest(string status, string detailToken) =>
        Write("INFO", "selftest", $"SELFTEST status={SanitizeToken(status)} detail={SanitizeToken(detailToken)}");

    public void LogMemory(string scope, string mode, int processCount, double privateMb, double workingSetMb, string? note = null)
    {
        var p = privateMb.ToString("F1", CultureInfo.InvariantCulture);
        var w = workingSetMb.ToString("F1", CultureInfo.InvariantCulture);
        var pc = processCount.ToString(CultureInfo.InvariantCulture);
        var notePart = string.IsNullOrEmpty(note) ? string.Empty : $" note={SanitizeToken(note)}";
        Write("INFO", scope, $"MEM mode={SanitizeToken(mode)} procs={pc} priv_mb={p} ws_mb={w}{notePart}");
        WriteMemCsv(scope, mode, pc, p, w, note ?? string.Empty);
    }

    private void Write(string level, string scope, string body)
    {
        var line = FormatLine(level, scope, body);
        try
        {
            lock (_lock)
            {
                var dir = Path.GetDirectoryName(_logPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(_logPath, line + Environment.NewLine, Utf8NoBom);
            }
        }
        catch { /* log không được làm sập app */ }
    }

    private void WriteMemCsv(string scope, string mode, string procs, string privMb, string wsMb, string note)
    {
        var ts = _clock().ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        var row = $"{ts},{SanitizeToken(mode)},{SanitizeToken(scope)},{procs},{privMb},{wsMb},{SanitizeToken(note)}";
        try
        {
            lock (_lock)
            {
                var dir = Path.GetDirectoryName(_csvPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                bool needHeader = !File.Exists(_csvPath) || new FileInfo(_csvPath).Length == 0;
                if (needHeader)
                    File.AppendAllText(_csvPath, "timestamp,mode,scope,procs,private_mb,working_set_mb,note" + Environment.NewLine, Utf8NoBom);
                File.AppendAllText(_csvPath, row + Environment.NewLine, Utf8NoBom);
            }
        }
        catch { /* bỏ qua */ }
    }

    /// <summary>Chỉ cho phép token ngắn an toàn (ASCII chữ/số/._-:) để tránh chèn dòng mới hoặc dữ liệu tự do.</summary>
    public static string SanitizeToken(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "none";
        var sb = new StringBuilder(Math.Min(raw.Length, 64));
        foreach (var ch in raw)
        {
            if (sb.Length >= 64) break;
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')
                || ch is '-' or '_' or '.' or ':')
                sb.Append(ch);
            else
                sb.Append('_');
        }
        return sb.Length > 0 ? sb.ToString() : "none";
    }
}
