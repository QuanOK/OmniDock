using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using WebSpike.Core;

namespace WebSpike;

/// <summary>
/// Tự kiểm thử (--selftest [--mode udf|profile]) theo S0-SPEC §5:
/// - Không mạng, LUÔN dùng gốc mới selftest-&lt;guid&gt; (dưới OMNIDOCK_SPIKE_ROOT nếu có đặt, hoặc dưới %TEMP%).
/// - 2 TK giả (test-1, test-2) mở trang cục bộ qua SetVirtualHostNameToFolderMapping (https://selftest.local).
/// - Kiểm: title count=3, NOTIFY n=1, tải 2 file vào downloads\test-1 (gồm cả report.SECRET7f3a không có đuôi thật -> ext=other),
///   cô lập localStorage giữa test-1 và test-2, và log/CSV ghi sau mốc bắt đầu KHÔNG chứa chuỗi bí mật SECRET-7f3a / 7f3a.
/// - Tự thoát sau ≤ 60 s; ghi tóm tắt (kèm đường dẫn gốc thực tế) vào &lt;gốc tạm&gt;\logs\selftest.txt; mã thoát 0 = đạt.
/// Chú ý: CHỈ luồng selftest được gọi ExecuteScriptAsync trên trang test cục bộ của chính nó.
/// </summary>
public sealed class SelftestRunner
{
    public const string SecretToken = "SECRET-7f3a";
    public const string SecretCompact = "SECRET7f3a";
    private const string VirtualHost = "selftest.local";
    private const string TestUrl = "https://selftest.local/index.html";
    private const string IsoKey = "od_selftest_iso_key";
    private const string IsoValue = "account-1-only-value";

    private readonly SpikeRoot _root;
    private readonly IsolationMode _mode;
    private readonly SafeLog _log;

    public SelftestRunner(SpikeRoot root, IsolationMode mode)
    {
        _root = root;
        _mode = mode;
        _log = new SafeLog(root);
    }

    /// <summary>Từ chối chạy nếu thư mục gốc selftest đã chứa log hoặc dữ liệu UDF/shared cũ (N7).</summary>
    public static void ValidateFreshRoot(SpikeRoot root)
    {
        if (File.Exists(root.WebLogFile)
            || File.Exists(root.WebMemCsvFile)
            || Directory.Exists(root.WebUdfRoot)
            || Directory.Exists(root.WebSharedDir))
        {
            throw new IOException("Thư mục gốc selftest không sạch (đã có log hoặc UDF cũ).");
        }
    }

    public async Task RunAndShutdownAsync()
    {
        var sw = Stopwatch.StartNew();
        var summary = new StringBuilder();
        summary.AppendLine($"mode={_mode.ToCliName()}");
        summary.AppendLine($"root={_root.Root}");

        // Watchdog cưỡng bức thoát trước 60 s để đảm bảo không bao giờ treo.
        using var watchdogCts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
        var hardTimer = new System.Threading.Timer(_ =>
        {
            try
            {
                WriteSummaryFile(summary, "TIMEOUT_HARD", sw.Elapsed);
            }
            catch { /* bỏ qua */ }
            Environment.Exit(2);
        }, null, TimeSpan.FromSeconds(58), Timeout.InfiniteTimeSpan);

        Window? hostWindow = null;
        WebHostManager? host = null;
        int exitCode = 1;

        try
        {
            ValidateFreshRoot(_root);

            // Ghi mốc offset trước khi ghi log lần chạy này (N7: chỉ xét log mới ghi).
            long logStartOffset = File.Exists(_root.WebLogFile) ? new FileInfo(_root.WebLogFile).Length : 0;
            long csvStartOffset = File.Exists(_root.WebMemCsvFile) ? new FileInfo(_root.WebMemCsvFile).Length : 0;

            _log.LogApp(AppLogAction.SelftestStart, _mode);

            // 1. Tạo trang HTML test cục bộ (không cần mạng).
            var siteDir = Path.Combine(_root.Root, "selftest-site");
            Directory.CreateDirectory(siteDir);
            File.WriteAllText(Path.Combine(siteDir, "index.html"), BuildTestHtml(), new UTF8Encoding(false));

            var panel = new Grid();
            hostWindow = new Window
            {
                Title = "WebSpike Selftest",
                Width = 420,
                Height = 320,
                Left = -32000,
                Top = -32000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.ToolWindow,
                Content = panel,
            };
            hostWindow.Show();

            var testAccounts = new List<WebAccountInfo>
            {
                new("test-1", "selftest", TestUrl),
                new("test-2", "selftest", TestUrl),
            };

            var navDone1 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var navDone2 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var downloadDone1 = new TaskCompletionSource<DownloadCompletedInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
            var downloadDone2 = new TaskCompletionSource<DownloadCompletedInfo>(TaskCreationOptions.RunContinuationsAsynchronously);

            host = new WebHostManager(
                _root,
                _mode,
                _log,
                panel,
                testAccounts,
                isSelftest: true,
                extraInternalDomains: new[] { VirtualHost },
                beforeNavigateHook: (session, core) =>
                {
                    core.SetVirtualHostNameToFolderMapping(
                        VirtualHost,
                        siteDir,
                        CoreWebView2HostResourceAccessKind.Allow);

                    core.NavigationCompleted += (_, navArgs) =>
                    {
                        if (session.Id == "test-1") navDone1.TrySetResult(navArgs.IsSuccess);
                        if (session.Id == "test-2") navDone2.TrySetResult(navArgs.IsSuccess);
                    };
                });

            host.DownloadCompleted += info =>
            {
                if (info.State != DownloadFinalState.Completed) return;
                if (info.AccountId == "test-1") downloadDone1.TrySetResult(info);
                if (info.AccountId == "test-2") downloadDone2.TrySetResult(info);
            };

            // 2. Khởi chạy test-1 và chờ tải trang xong.
            host.SelectAccount("test-1");
            await host.StartAsync("test-1");
            var s1 = host.GetSession("test-1")!;
            if (s1.State != AccountRunState.Running || s1.View?.CoreWebView2 == null)
                throw new InvalidOperationException($"test-1 không khởi tạo được: {s1.StateLabel}");

            var nav1Ok = await WaitWithTimeoutAsync(navDone1.Task, TimeSpan.FromSeconds(15), watchdogCts.Token);
            if (!nav1Ok) throw new InvalidOperationException("test-1 NavigationCompleted thất bại.");

            // Kích hoạt hành động trên trang cục bộ của test-1: đặt tiêu đề, localStorage, thông báo, tải blob 1 (.txt).
            var core1 = s1.View.CoreWebView2;
            await core1.ExecuteScriptAsync("window.runAccount1Actions();");

            // Chờ title count=3, notify>=1 và hoàn tất lượt tải 1.
            bool titleOk = await WaitUntilAsync(() => s1.TitleCount == 3, TimeSpan.FromSeconds(8), watchdogCts.Token);
            bool notifyOk = await WaitUntilAsync(() => s1.NotifyCount >= 1, TimeSpan.FromSeconds(10), watchdogCts.Token);
            DownloadCompletedInfo? dl1 = null;
            try
            {
                dl1 = await WaitWithTimeoutAsync(downloadDone1.Task, TimeSpan.FromSeconds(12), watchdogCts.Token);
            }
            catch (TimeoutException) { /* kiểm bên dưới */ }

            // 3. Khởi chạy test-2, kiểm tra cô lập localStorage và tải blob 2 (report.SECRET7f3a - B1).
            host.SelectAccount("test-2");
            await host.StartAsync("test-2");
            var s2 = host.GetSession("test-2")!;
            if (s2.State != AccountRunState.Running || s2.View?.CoreWebView2 == null)
                throw new InvalidOperationException($"test-2 không khởi tạo được: {s2.StateLabel}");

            var nav2Ok = await WaitWithTimeoutAsync(navDone2.Task, TimeSpan.FromSeconds(15), watchdogCts.Token);
            if (!nav2Ok) throw new InvalidOperationException("test-2 NavigationCompleted thất bại.");

            var core2 = s2.View.CoreWebView2;
            var val1Json = await core1.ExecuteScriptAsync($"window.localStorage.getItem('{IsoKey}')");
            var val2Json = await core2.ExecuteScriptAsync($"window.localStorage.getItem('{IsoKey}')");
            var val1 = DeserializeNullableString(val1Json);
            var val2 = DeserializeNullableString(val2Json);
            bool isolationOk = string.Equals(val1, IsoValue, StringComparison.Ordinal) && val2 is null;

            await core2.ExecuteScriptAsync("window.runAccount2Download();");
            DownloadCompletedInfo? dl2 = null;
            try
            {
                dl2 = await WaitWithTimeoutAsync(downloadDone2.Task, TimeSpan.FromSeconds(12), watchdogCts.Token);
            }
            catch (TimeoutException) { /* kiểm bên dưới */ }

            // 4. Đo RAM + thử Ngủ/Thức trên test-2 (kiểm tra cơ bản).
            var totalRamMb = await host.MeasureRamAsync();
            bool ramOk = totalRamMb > 0;
            bool suspendOk = await host.SuspendAsync("test-2");
            bool resumeOk = !suspendOk || host.Resume("test-2");

            // 5. Kiểm tra cả 2 tệp tải về nằm đúng downloads\test-1\ và downloads\test-2\ và tồn tại trên đĩa.
            var expectedDlDir1 = _root.DownloadDir("test-1");
            var expectedDlDir2 = _root.DownloadDir("test-2");
            bool dl1Ok = dl1 != null
                && dl1.InAccountDir
                && SpikeRoot.IsUnder(dl1.FullPath, expectedDlDir1)
                && File.Exists(dl1.FullPath)
                && new FileInfo(dl1.FullPath).Length > 0;
            bool dl2Ok = dl2 != null
                && dl2.InAccountDir
                && SpikeRoot.IsUnder(dl2.FullPath, expectedDlDir2)
                && File.Exists(dl2.FullPath)
                && new FileInfo(dl2.FullPath).Length > 0;
            bool downloadOk = dl1Ok && dl2Ok;

            // 6. Chỉ đọc phần log và CSV ghi SAU mốc bắt đầu lần chạy này (N7) và kiểm rò rỉ bí mật (B1).
            string logText = ReadTextFromOffset(_root.WebLogFile, logStartOffset);
            string csvText = ReadTextFromOffset(_root.WebMemCsvFile, csvStartOffset);
            bool noSecretLeak = !ContainsSecret(logText) && !ContainsSecret(csvText);

            bool logHasExpectedEvents = logText.Contains("TITLE count=3", StringComparison.Ordinal)
                && logText.Contains("NOTIFY n=1", StringComparison.Ordinal)
                && logText.Contains("DOWNLOAD start ext=.txt", StringComparison.Ordinal)
                && logText.Contains("DOWNLOAD start ext=other", StringComparison.Ordinal)
                && logText.Contains("DOWNLOAD done ", StringComparison.Ordinal)
                && logText.Contains("in_account_dir=true", StringComparison.Ordinal)
                && logText.Contains("MEM mode=", StringComparison.Ordinal);

            int dlCount = (dl1Ok ? 1 : 0) + (dl2Ok ? 1 : 0);
            long totalDlBytes = (dl1?.Bytes ?? 0) + (dl2?.Bytes ?? 0);
            summary.AppendLine($"check.title_count_3={(titleOk ? "PASS" : "FAIL")} (actual={s1.TitleCount?.ToString() ?? "null"})");
            summary.AppendLine($"check.notify_n_1={(notifyOk ? "PASS" : "FAIL")} (actual={s1.NotifyCount})");
            summary.AppendLine($"check.download_in_account_dir={(downloadOk ? "PASS" : "FAIL")} (count={dlCount}, bytes={totalDlBytes})");
            summary.AppendLine($"check.isolation_localstorage={(isolationOk ? "PASS" : "FAIL")} (acc1_has={(val1 != null)}, acc2_null={(val2 == null)})");
            summary.AppendLine($"check.no_secret_in_logs={(noSecretLeak ? "PASS" : "FAIL")}");
            summary.AppendLine($"check.log_events={(logHasExpectedEvents ? "PASS" : "FAIL")}");
            summary.AppendLine($"info.ram_mb={totalRamMb:F1} ram_ok={ramOk} suspend_ok={suspendOk} resume_ok={resumeOk}");

            bool allPass = titleOk && notifyOk && downloadOk && isolationOk && noSecretLeak && logHasExpectedEvents;
            exitCode = allPass ? 0 : 1;
            _log.LogSelftest(allPass ? SelftestStatus.Pass : SelftestStatus.Fail, exitCode);
            WriteSummaryFile(summary, allPass ? "PASS" : "FAIL", sw.Elapsed);
        }
        catch (Exception ex)
        {
            var safeType = LogValue.FromException(ex);
            _log.LogError(LogScope.Selftest, ErrorAction.Run, safeType, ex.HResult);
            // V5: chỉ ghi tên loại lỗi + HRESULT, không ghi ex.Message.
            summary.AppendLine($"exception={safeType.Value} hr=0x{ex.HResult:X8}");
            WriteSummaryFile(summary, "ERROR", sw.Elapsed);
            exitCode = 1;
        }
        finally
        {
            hardTimer.Dispose();
            try { host?.Dispose(); } catch { /* bỏ qua */ }
            try { hostWindow?.Close(); } catch { /* bỏ qua */ }
            Application.Current.Shutdown(exitCode);
        }
    }

    private static bool ContainsSecret(string text) =>
        text.Contains(SecretToken, StringComparison.OrdinalIgnoreCase)
        || text.Contains(SecretCompact, StringComparison.OrdinalIgnoreCase)
        || text.Contains("7f3a", StringComparison.OrdinalIgnoreCase)
        || text.Contains("report-", StringComparison.OrdinalIgnoreCase)
        || text.Contains("report.", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Body ", StringComparison.OrdinalIgnoreCase);

    private static string ReadTextFromOffset(string path, long offset)
    {
        if (!File.Exists(path)) return string.Empty;
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (offset > 0 && offset <= fs.Length)
            fs.Seek(offset, SeekOrigin.Begin);
        using var sr = new StreamReader(fs, Encoding.UTF8);
        return sr.ReadToEnd();
    }

    private void WriteSummaryFile(StringBuilder sb, string result, TimeSpan elapsed)
    {
        sb.AppendLine($"elapsed_ms={(int)elapsed.TotalMilliseconds}");
        sb.AppendLine($"result={result}");
        sb.AppendLine($"log_file={_root.WebLogFile}");
        Directory.CreateDirectory(_root.LogsDir);
        AtomicFile.WriteAllText(_root.SelftestSummaryFile, sb.ToString());
    }

    private static string BuildTestHtml() => $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>Init</title>
        </head>
        <body>
          <h1>WebSpike Local Selftest</h1>
          <script>
            function triggerBlobDownload(content, mime, filename) {
              const blob = new Blob([content], { type: mime });
              const url = URL.createObjectURL(blob);
              const a = document.createElement("a");
              a.href = url;
              a.download = filename;
              document.body.appendChild(a);
              a.click();
              setTimeout(() => URL.revokeObjectURL(url), 5000);
            }

            window.runAccount1Actions = async function () {
              document.title = "(3) Test {{SecretToken}} | Messenger";
              window.localStorage.setItem("{{IsoKey}}", "{{IsoValue}}");

              try {
                if (typeof Notification !== "undefined") {
                  let perm = Notification.permission;
                  if (perm !== "granted") {
                    perm = await Notification.requestPermission();
                  }
                  if (perm === "granted") {
                    new Notification("Title {{SecretToken}}", {
                      body: "Body {{SecretToken}}",
                      tag: "tag-{{SecretToken}}"
                    });
                  }
                }
              } catch (e) {
                console.error(e);
              }

              try {
                // Lượt tải 1 trên test-1: có đuôi trắng hợp lệ (.txt)
                triggerBlobDownload("selftest payload 1", "text/plain", "report-{{SecretToken}}.txt");
              } catch (e) {
                console.error(e);
              }
            };

            window.runAccount2Download = function () {
              try {
                // Lượt tải 2 trên test-2 (B1): không có đuôi thật, phần sau dấu chấm chứa bí mật -> phải ghi ext=other, KHÔNG lộ SECRET7f3a
                triggerBlobDownload("selftest payload 2", "application/octet-stream", "report.{{SecretCompact}}");
              } catch (e) {
                console.error(e);
              }
            };
          </script>
        </body>
        </html>
        """;

    private static string? DeserializeNullableString(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.String ? doc.RootElement.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<T> WaitWithTimeoutAsync<T>(Task<T> task, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var delay = Task.Delay(Timeout.Infinite, cts.Token);
        var done = await Task.WhenAny(task, delay);
        if (done != task) throw new TimeoutException("Hết thời gian chờ tác vụ selftest.");
        return await task;
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> predicate, TimeSpan timeout, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout && !ct.IsCancellationRequested)
        {
            if (predicate()) return true;
            await Task.Delay(100, ct);
        }
        return predicate();
    }
}
