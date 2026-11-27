// Nguồn: MultiDepLao src/MultiDepLao.Core/Log.cs (GPL-3.0) — định dạng chặt theo S0-SPEC §3
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WebSpike.Core;

public enum AppLogAction { Start, Exit, SelftestStart }
public enum AccountLogState { Starting, Running, Stopped, Suspended, Stopping, Failed }
public enum FaviconKind { None, Data, Http, Other }
public enum PermissionDecision { Allow, Default, Deny }
public enum DownloadFinalState { InProgress, Interrupted, Completed }
public enum NewWindowLogAction { ChildWindow, ExternalBrowser, Block, DeferredPopup, PopupTimeout, ChildNavExternal, ChildNavBlocked }
public enum SleepAction { Suspend, Resume }
public enum ErrorAction { Init, SetDefaultDl, Suspend, Resume, LowMem, Reload, OpenDlDir, OpenLogs, OpenExt, NewWin, PopupCatch, ExtProcInfo, Run }
public enum SelftestStatus { Pass, Fail }
public enum MemoryLogNote { None, Accounts, OwnPlusShared, SharedEven }

/// <summary>
/// Phạm vi dòng log (chỉ có thể là mã tài khoản hợp lệ hoặc một hằng hệ thống cố định).
/// </summary>
public readonly record struct LogScope
{
    private readonly string? _value;
    private LogScope(string value) => _value = value;

    public static LogScope App { get; } = new("app");
    public static LogScope Selftest { get; } = new("selftest");
    public static LogScope Total { get; } = new("total");
    public static LogScope SharedTotal { get; } = new("shared-total");

    public static LogScope FromAccount(AccountId accountId) => new(accountId.Value);
    public static implicit operator LogScope(AccountId accountId) => FromAccount(accountId);

    public string Value => string.IsNullOrEmpty(_value) ? "app" : _value;
    public override string ToString() => Value;
}

/// <summary>
/// Giá trị log đã được làm sạch — chỉ tạo được qua các hàm lọc tĩnh, không cho phép truyền chuỗi tự do.
/// </summary>
public readonly record struct LogValue
{
    private static readonly Regex ExternalSchemeRegex = new(
        "^[a-z][a-z0-9+.-]{0,15}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> KnownExternalSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "msteams", "ms-teams", "zalo", "tg", "whatsapp", "fb-messenger",
        "mailto", "tel", "sms", "skype", "callto", "sip", "sips",
        "zoommtg", "slack", "discord", "viber", "line",
        "ms-excel", "ms-word", "ms-powerpoint", "onenote", "webcal", "ftp", "ftps",
    };

    private static readonly HashSet<string> KnownPermissionKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "UnknownPermission", "Microphone", "Camera", "Geolocation", "Notifications",
        "OtherSensors", "ClipboardRead", "MultipleAutomaticDownloads", "FileReadWrite",
        "Autoplay", "LocalFonts", "MidiSystemExclusiveMessages", "WindowManagement",
        "ScreenWakeLock",
    };

    private static readonly HashSet<string> KnownProcessFailedKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "BrowserProcessExited", "RenderProcessExited", "RenderProcessUnresponsive",
        "FrameRenderProcessExited", "UtilityProcessExited", "SandboxHelperProcessExited",
        "GpuProcessExited", "PpapiPluginProcessExited", "PpapiBrokerProcessExited",
        "UnknownProcessExited",
    };

    private static readonly HashSet<string> KnownExceptionTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Exception", "COMException", "ExternalException", "Win32Exception",
        "InvalidOperationException", "ObjectDisposedException", "UnauthorizedAccessException",
        "IOException", "DirectoryNotFoundException", "FileNotFoundException", "PathTooLongException",
        "ArgumentException", "ArgumentNullException", "ArgumentOutOfRangeException",
        "NotSupportedException", "TimeoutException", "TaskCanceledException",
        "OperationCanceledException", "FormatException", "JsonException", "SecurityException",
        "WebView2RuntimeNotFoundException", "CoreWebView2ProcessFailedException",
    };

    private readonly string? _value;
    private LogValue(string value) => _value = value;

    public string Value => string.IsNullOrEmpty(_value) ? "other" : _value;
    public override string ToString() => Value;

    public static LogValue FromHost(string? rawUri) => new(HostOnly.Extract(rawUri));

    public static LogValue FromExtension(string? fileNameOrPath) => new(DownloadPath.SafeExtension(fileNameOrPath));

    /// <summary>
    /// Làm sạch tên scheme cho LaunchingExternalUriScheme:
    /// nếu nằm trong danh sách scheme quen thuộc hoặc khớp ^[a-z][a-z0-9+.-]{0,15}$ -> giữ tên scheme; ngược lại -> "other".
    /// Không bao giờ ghi phần URI sau dấu ':'.
    /// </summary>
    public static LogValue FromExternalScheme(string? rawUriOrScheme)
    {
        if (string.IsNullOrWhiteSpace(rawUriOrScheme)) return new("other");
        var trimmed = rawUriOrScheme.Trim();
        var colon = trimmed.IndexOf(':');
        var candidate = colon > 0 ? trimmed[..colon] : trimmed;

        if (KnownExternalSchemes.Contains(candidate))
            return new(candidate.ToLowerInvariant());

        return ExternalSchemeRegex.IsMatch(candidate) ? new(candidate) : new("other");
    }

    public static LogValue FromPermissionKind(string? rawKind) =>
        !string.IsNullOrWhiteSpace(rawKind) && KnownPermissionKinds.TryGetValue(rawKind.Trim(), out var canonical)
            ? new(canonical)
            : new("other");

    public static LogValue FromProcessFailedKind(string? rawKind) =>
        !string.IsNullOrWhiteSpace(rawKind) && KnownProcessFailedKinds.TryGetValue(rawKind.Trim(), out var canonical)
            ? new(canonical)
            : new("other");

    public static LogValue FromExceptionType(string? rawTypeName) =>
        !string.IsNullOrWhiteSpace(rawTypeName) && KnownExceptionTypes.TryGetValue(rawTypeName.Trim(), out var canonical)
            ? new(canonical)
            : new("other");

    public static LogValue FromException(Exception ex) => FromExceptionType(ex.GetType().Name);
}

/// <summary>
/// Ghi log theo hợp đồng S0-SPEC §3: một dòng một sự kiện, UTF-8, ghi nối.
/// Mọi phương thức public chỉ nhận AccountId/LogScope, enum, số, bool, TitleBadgeResult và LogValue đã làm sạch;
/// KHÔNG có phương thức public nào nhận chuỗi tùy ý.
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

    internal SafeLog(string logPath, string csvPath, Func<DateTimeOffset>? clock = null)
    {
        _logPath = Path.GetFullPath(logPath);
        _csvPath = Path.GetFullPath(csvPath);
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    public void LogApp(AppLogAction action, IsolationMode mode)
    {
        var act = action switch
        {
            AppLogAction.Start => "start",
            AppLogAction.Exit => "exit",
            AppLogAction.SelftestStart => "selftest_start",
            _ => "other",
        };
        Write("INFO", LogScope.App, $"APP action={act} mode={mode.ToCliName()}");
    }

    public void LogAccountState(AccountId acc, AccountLogState state, IsolationMode? mode = null)
    {
        var st = state switch
        {
            AccountLogState.Starting => "starting",
            AccountLogState.Running => "running",
            AccountLogState.Stopped => "stopped",
            AccountLogState.Suspended => "suspended",
            AccountLogState.Stopping => "stopping",
            AccountLogState.Failed => "failed",
            _ => "other",
        };
        var msg = mode.HasValue ? $"STATE state={st} detail={mode.Value.ToCliName()}" : $"STATE state={st}";
        Write("INFO", acc, msg);
    }

    public void LogTitle(AccountId acc, TitleBadgeResult badge)
    {
        ArgumentNullException.ThrowIfNull(badge);
        var countStr = badge.Count.HasValue
            ? badge.Count.Value.ToString(CultureInfo.InvariantCulture)
            : "null";
        var brandStr = string.IsNullOrEmpty(badge.Brand) ? "none" : badge.Brand;
        var safeShape = TitleBadge.IsSafeShape(badge.Shape) ? badge.Shape : TitleBadge.BuildShape(badge.Shape);
        Write("INFO", acc, $"TITLE count={countStr} shape=\"{safeShape}\" brand={brandStr}");
    }

    public void LogFavicon(AccountId acc, FaviconKind kind, bool changed, bool? zaloUnread = null, int? zaloCount = null)
    {
        var k = kind switch
        {
            FaviconKind.Data => "data",
            FaviconKind.Http => "http",
            FaviconKind.Other => "other",
            _ => "none",
        };
        var sb = new StringBuilder();
        sb.Append($"FAVICON kind={k} changed={(changed ? 1 : 0)}");
        if (zaloUnread.HasValue)
            sb.Append($" unread={(zaloUnread.Value ? "true" : "false")}");
        if (zaloCount.HasValue)
            sb.Append($" count={zaloCount.Value.ToString(CultureInfo.InvariantCulture)}");
        Write("INFO", acc, sb.ToString());
    }

    public void LogNotify(AccountId acc, int totalCount) =>
        Write("INFO", acc, $"NOTIFY n={totalCount.ToString(CultureInfo.InvariantCulture)}");

    public void LogPermission(AccountId acc, LogValue permissionKind, PermissionDecision decision, LogValue host) =>
        Write("INFO", acc, $"PERMISSION kind={permissionKind} decision={FormatDecision(decision)} host={host}");

    public void LogScreenCapture(AccountId acc, PermissionDecision decision, LogValue? host = null)
    {
        var hostPart = host.HasValue ? $" host={host.Value}" : string.Empty;
        Write("INFO", acc, $"SCREENCAP decision={FormatDecision(decision)}{hostPart}");
    }

    public void LogDownloadStart(AccountId acc, LogValue safeExt) =>
        Write("INFO", acc, $"DOWNLOAD start ext={safeExt}");

    public void LogDownloadDone(AccountId acc, long bytes, bool inAccountDir, DownloadFinalState state)
    {
        var st = state switch
        {
            DownloadFinalState.Completed => "completed",
            DownloadFinalState.Interrupted => "interrupted",
            DownloadFinalState.InProgress => "inprogress",
            _ => "other",
        };
        Write("INFO", acc,
            $"DOWNLOAD done bytes={bytes.ToString(CultureInfo.InvariantCulture)} in_account_dir={(inAccountDir ? "true" : "false")} state={st}");
    }

    public void LogNewWindow(AccountId acc, LogValue host, NewWindowLogAction action)
    {
        var act = action switch
        {
            NewWindowLogAction.ChildWindow => "childwindow",
            NewWindowLogAction.ExternalBrowser => "externalbrowser",
            NewWindowLogAction.Block => "block",
            NewWindowLogAction.DeferredPopup => "deferredpopup",
            NewWindowLogAction.PopupTimeout => "popuptimeout",
            NewWindowLogAction.ChildNavExternal => "childnav_external",
            NewWindowLogAction.ChildNavBlocked => "childnav_blocked",
            _ => "other",
        };
        Write("INFO", acc, $"NEWWIN host={host} action={act}");
    }

    public void LogExternalScheme(AccountId acc, LogValue scheme, bool blocked = true) =>
        Write("INFO", acc, $"EXTSCHEME scheme={scheme} blocked={(blocked ? "true" : "false")}");

    public void LogSleep(AccountId acc, SleepAction action, bool ok)
    {
        var act = action == SleepAction.Resume ? "resume" : "suspend";
        Write("INFO", acc, $"SLEEP action={act} ok={(ok ? "true" : "false")}");
    }

    public void LogLowMem(AccountId acc, bool enabled) =>
        Write("INFO", acc, $"LOWMEM enabled={(enabled ? "true" : "false")}");

    public void LogError(LogScope scope, ErrorAction action, LogValue exceptionType, int hresult)
    {
        var act = action switch
        {
            ErrorAction.Init => "init",
            ErrorAction.SetDefaultDl => "set_default_dl",
            ErrorAction.Suspend => "suspend",
            ErrorAction.Resume => "resume",
            ErrorAction.LowMem => "lowmem",
            ErrorAction.Reload => "reload",
            ErrorAction.OpenDlDir => "open_dl_dir",
            ErrorAction.OpenLogs => "open_logs",
            ErrorAction.OpenExt => "open_ext",
            ErrorAction.NewWin => "newwin",
            ErrorAction.PopupCatch => "popup_catch",
            ErrorAction.ExtProcInfo => "ext_proc_info",
            ErrorAction.Run => "run",
            _ => "other",
        };
        Write("WARN", scope, $"ERROR action={act} type={exceptionType} hr=0x{hresult:X8}");
    }

    public void LogProcessFailed(AccountId acc, LogValue processFailedKind) =>
        Write("WARN", acc, $"PROCFAIL kind={processFailedKind}");

    public void LogSelftest(SelftestStatus status, int exitCode)
    {
        var st = status == SelftestStatus.Pass ? "pass" : "fail";
        Write("INFO", LogScope.Selftest, $"SELFTEST status={st} detail=code_{exitCode.ToString(CultureInfo.InvariantCulture)}");
    }

    public void LogMemory(
        LogScope scope,
        IsolationMode mode,
        int processCount,
        double privateMb,
        double workingSetMb,
        MemoryLogNote note = MemoryLogNote.None,
        int? accountCount = null)
    {
        var modeStr = mode.ToCliName();
        var p = privateMb.ToString("F1", CultureInfo.InvariantCulture);
        var w = workingSetMb.ToString("F1", CultureInfo.InvariantCulture);
        var pc = processCount.ToString(CultureInfo.InvariantCulture);
        var noteStr = note switch
        {
            MemoryLogNote.Accounts => $"accounts:{(accountCount ?? 0).ToString(CultureInfo.InvariantCulture)}",
            MemoryLogNote.OwnPlusShared => "own_plus_shared",
            MemoryLogNote.SharedEven => "shared_even",
            _ => string.Empty,
        };
        var notePart = string.IsNullOrEmpty(noteStr) ? string.Empty : $" note={noteStr}";
        Write("INFO", scope, $"MEM mode={modeStr} procs={pc} priv_mb={p} ws_mb={w}{notePart}");
        WriteMemCsv(scope.Value, modeStr, pc, p, w, noteStr);
    }

    private static string FormatDecision(PermissionDecision decision) => decision switch
    {
        PermissionDecision.Allow => "allow",
        PermissionDecision.Deny => "deny",
        _ => "default",
    };

    private string FormatLine(string level, LogScope scope, string body)
    {
        var ts = _clock().ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        return $"{ts} {level} [{scope.Value}] {body}";
    }

    private void Write(string level, LogScope scope, string body)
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
        var row = $"{ts},{mode},{scope},{procs},{privMb},{wsMb},{note}";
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
}
