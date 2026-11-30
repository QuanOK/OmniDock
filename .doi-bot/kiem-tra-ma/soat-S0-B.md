# Báo cáo soát mã NativeSpike (S0-D, soát S0-B)

- **Ngày soát**: 2026-11-27
- **Phạm vi**: Worktree `D:\Projects\OmniDock-wt\win32-engineer` (nhánh `bot/win32-engineer`), toàn bộ mã nguồn dưới `spike/NativeSpike/`, `spike/NativeSpike.Dummy/`, `spike/NativeSpike.Tests/`, `spike/NativeSpike.sln` (chưa track).
- **Tài liệu đối chiếu**: `de-bai-goc/S0-B-native.md`, `docs/S0-SPEC.md` (§1–§4, §6, §7), `.claude/skills/an-toan-tien-trinh/SKILL.md` (§1–§6), và tham chiếu `D:\Projects\MultiDepLao\src\MultiDepLao.Core\ChildEnvironment.cs`.

---

## 1. Kết luận tổng quát

**Kết luận: ĐẠT**

- **Số lỗi theo mức**:
  - **Chặn**: `0`
  - **Nên sửa**: `8`
  - **Vặt**: `7`

Mã nguồn tuân thủ tốt các yêu cầu cốt lõi về **an toàn tiến trình**, **cô lập dữ liệu** và **không rò nội dung hội thoại vào log**:
- Mọi thao tác đóng (`WM_CLOSE` và `TerminateProcess`) đều đi qua `PidGate`; không có đường đóng theo tên tiến trình hay class cửa sổ; `TerminateVerified` mở handle rồi kiểm lại `CreatedUtc` + `ExePath` trên **cùng handle** trước khi gọi `TerminateProcess` (triệt tiêu TOCTOU).
- `TitleProbe.Read` là nơi duy nhất gọi `GetWindowTextW`, đưa tiêu đề thô thẳng qua `TitleSanitizer.Sanitize` rồi xóa bộ đệm; `native-spike.log` và `native-mem.csv` không chứa tiêu đề thô hay dữ liệu người dùng.
- `dotnet build` 0 lỗi/0 cảnh báo, `dotnet test` 80/80 xanh, `NativeSpike.exe --selftest` thoát mã `0` trên gốc tạm.

Các lỗi ở mức **nên sửa** chủ yếu liên quan đến: còn sót biến `HOMEDRIVE`/`HOMEPATH`/`HOME` trong môi trường con của Zalo, rò đăng ký `RegisterShellHookWindow` lúc thoát cửa sổ, thiếu unit test cho `ZaloInstall`/`Authenticode`/`ProcessControl`, và một số biên nhỏ về đồng bộ hóa/chế độ `--no-toolwindow`.

---

## 2. Bảng đối chiếu chi tiết các mục (a–j)

| Mục | Nội dung kiểm tra | Kết luận | Tham chiếu tệp:dòng |
|---|---|---|---|
| **a** | **Đóng tiến trình & chốt PID**: Mọi đường đóng (`WM_CLOSE`, `TerminateProcess`) đi qua `PidGate` (`od.pid` + `CreatedUtc` + exe dưới `<root>\engines\`); không đóng theo tên/class; cây con chốt theo PPID + thời điểm tạo sau cha + exe dưới `engines\`; `TerminateVerified` kiểm lại trên cùng handle chống TOCTOU. | **Đạt** (có lỗi nên sửa/vặt) | `ProcessControl.cs:46-108`, `InstanceIdentity.cs:55-153`, `ProcessProbe.cs:43-79`, `Launcher.cs:89-93` |
| **b** | **Môi trường con**: Gỡ đủ 4 tiền tố `ELECTRON`, `VSCODE`, `NODE_`, `CHROME` không phân biệt hoa thường (ở cả `Program.cs` và `ChildEnvironment.cs`); 5 biến `USERPROFILE`/`APPDATA`/`LOCALAPPDATA`/`TEMP`/`TMP` trỏ dưới `<root>\native\zalo\<acc>\`. **Còn sót** `HOMEDRIVE`, `HOMEPATH`, `HOME`, `OneDrive*` trỏ về hồ sơ thật (giống nguyên mẫu MultiDepLao). | **Đạt có lưu ý** (lỗi #1 nên sửa) | `ChildEnvironment.cs:10-54`, `Program.cs:12-13`, `Launcher.cs:38, 47, 54, 66-74` |
| **c** | **Telegram**: Mọi đường khởi chạy dùng `<root>\engines\telegram\Telegram.exe`, kiểm Authenticode (`Telegram FZ-LLC`) trước mỗi lần chạy, luôn truyền `-workdir <root>\native\telegram\<acc>` + `-noupdate` với kiểm tra kép (`Build` + `IsSafe`). Không có đường chạy exe ngoài `engines\`. | **Đạt** (lỗi vặt #10) | `Launcher.cs:41-49, 65-69`, `TelegramArgs.cs:9-26`, `Authenticode.cs:33-38, 41-82` |
| **d** | **Chép Zalo nocap**: Chỉ đọc thư mục cài; ghi trong `<root>\engines\zalo-nocap\<ver>\`; bỏ `ZaloCap.exe`; kiểm chữ ký VNG cả nguồn lẫn bản sao. Chưa có cơ chế retry/kiểm toàn vẹn rõ ràng khi bản cài gốc đang tự cập nhật. | **Đạt có lưu ý** (lỗi vặt #9) | `ZaloInstall.cs:39-101` |
| **e** | **Đường dẫn**: `AccountId` chỉ nhận `^(zalopc\|tgdesk\|dummy)-[0-9]{1,2}$` và `[a-z0-9-]{1,32}`. `SpikeRoot.Under` và `IsUnder` dùng `Path.IsPathFullyQualified` + `Path.GetFullPath` + kiểm nghiêm ngặt có dấu phân tách cuối (chặn `..`, đường dẫn tuyệt đối, prefix trick). | **Đạt** | `AccountId.cs:13-37`, `SpikeRoot.cs:30-51`, `NativeSpike.Dummy/Program.cs:65-69` |
| **f** | **Log / CSV & rò nội dung**: `TitleProbe.Read` là nơi duy nhất gọi `GetWindowTextW`; `native-spike.log` và `native-mem.csv` không ghi tiêu đề thô, tên file hay đường dẫn chứa username. Chỉ có `Smoke.cs:111` (và `SelfTest.cs:224, 251`) ghi `ex.Message`/`tmpRoot` vào `smoke.txt`/`selftest.txt`. | **Đạt có lưu ý** (lỗi #7 nên sửa) | `TitleProbe.cs:10-20`, `Native.cs:88`, `TitleSanitizer.cs:20-126`, `SafeLog.cs:28-72`, `SpikeController.cs:185, 351-362`, `Smoke.cs:111` |
| **g** | **Dán cửa sổ**: Không dùng `SetParent`; dùng `GWLP_HWNDPARENT` (owner) + `SetWindowPos`; có `Guard` kiểm `IsWindow` + `PidOf == Pid`; `EnsureWindow` xử lý cửa sổ chết/đổi cửa sổ chính. Có lỗi với cờ `--no-toolwindow` khi tìm lại/phục hồi cửa sổ và khóa đồng bộ trong `Enforce`. | **Đạt có lưu ý** (lỗi #6 nên sửa, #12 vặt) | `GlueWindow.cs:40-52, 85-103, 131-156, 175-195, 294-318`, `WindowFinder.cs:28-71`, `SpikeController.cs:220-347` |
| **h** | **Shell hook FLASH & WinEvent**: `SetWinEventHook` dùng `WINEVENT_OUTOFCONTEXT` (`hmod = IntPtr.Zero`), không inject; lọc theo PID/HWND của TK; `ForegroundWatcher` không đọc thông tin tiến trình lạ. **Lỗi**: `DeregisterShellHookWindow` gọi trong `Closed` khi HWND đã bằng `0`. | **Đạt có lưu ý** (lỗi #2 nên sửa) | `WinEventWatcher.cs:24-81`, `MainWindow.xaml.cs:35-59`, `SpikeController.cs:364-398` |
| **i** | **Selftest & unit test**: Dùng gốc tạm (`Path.GetTempPath()`), không chạm `%LOCALAPPDATA%\OmniDock-Spike` thật. 80 unit test kiểm thực chất các biên lõi. Thiếu unit test cho `ZaloInstall`, `Authenticode`, `AtomicFile`, `ProcessControl`; `SelfTest` chưa gọi thử `CloseGracefulAsync`/`ForceKillAsync` lên PID lạ và 3 kiểm tra FLASH đều đặt `required: false` (thực tế = 0). | **Đạt có lưu ý** (lỗi #8 nên sửa) | `TestRoot.cs:6-17`, `CoreTests.cs:1-313`, `PidGateTests.cs:1-166`, `SelfTest.cs:58, 134-163, 172-219` |
| **j** | **Lỗi logic khác, tài nguyên, ngoại lệ**: Race condition khi bấm Bật/Đóng êm/Ép tắt chồng chéo; `ForceKillAsync` gọi `Restore` trước khi `PidGate` duyệt; timer 500ms trong `TryAttach` không hủy khi `Dispose`; `AppendMemCsv` thiếu lock; `ZaloInstall._copyLock` không dispose. | **Có lỗi cần lưu ý** (lỗi #5 nên sửa, #13–#15 vặt) | `SpikeController.cs:152-155, 302-304, 425-455`, `SafeLog.cs:60-72`, `ZaloInstall.cs:21` |

---

## 3. Danh sách lỗi chi tiết

### Mức: Chặn
*(Không phát hiện lỗi mức chặn.)*

---

### Mức: Nên sửa

#### #1 — Sót biến môi trường trỏ về hồ sơ thật (`HOMEDRIVE`, `HOMEPATH`, `HOME`, `OneDrive*`)
- **Vị trí**: `spike/NativeSpike/Core/ChildEnvironment.cs:41-54`
- **Mô tả**: `BuildIsolated` sao chép toàn bộ môi trường cha (trừ 4 tiền tố) rồi chỉ ghi đè 5 biến `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP`, `TMP`. Các biến `HOMEDRIVE`, `HOMEPATH`, `HOME` (nếu chạy từ Git Bash/terminal có đặt `HOME`) và `OneDrive*` vẫn trỏ về hồ sơ thật của người dùng.
- **Lập luận / Tái hiện**: Khi kiểm tra `dummy-env.txt` hoặc chạy tiến trình Electron/Node/tiện ích con đọc `HOME` hoặc `HOMEDRIVE + HOMEPATH` (vd `os.homedir()` fallback trong Node/thư viện phụ trợ), tiến trình con có thể đọc/ghi vào `C:\Users\<user>\` thật. (Ghi chú: mã đang chép nguyên mẫu từ `MultiDepLao`, nhưng `an-toan-tien-trinh/SKILL.md` §2 yêu cầu "Không có biến nào trỏ về hồ sơ thật".)
- **Đề xuất sửa**: Trong `BuildIsolated`, đặt `HOMEDRIVE = Path.GetPathRoot(profileDir)!.TrimEnd('\\')`, `HOMEPATH = profileDir[2..]` (với đường dẫn ổ đĩa chuẩn), đặt `HOME = profileDir` (hoặc gỡ `HOME` nếu không cần), và gỡ `OneDrive`, `OneDriveConsumer`, `OneDriveCommercial`. Bổ sung unit test xác nhận không có biến nào trong nhóm này trỏ ra ngoài `spikeRoot`.

#### #2 — `DeregisterShellHookWindow` gọi sai vòng đời (khi HWND đã thành `0`)
- **Vị trí**: `spike/NativeSpike/App/MainWindow.xaml.cs:35-39`, `42-48`
- **Mô tả**: Trong WPF, sự kiện `Closed` kích hoạt **sau khi** cửa sổ Win32 đã bị hủy (`WM_NCDESTROY`). Lúc đó `new WindowInteropHelper(this).Handle` trả về `IntPtr.Zero`, khiến `DeregisterShellHookWindow(IntPtr.Zero)` luôn thất bại; `HwndSource.RemoveHook(WndProc)` cũng chưa được gọi.
- **Lập luận**: `OnSourceInitialized` đăng ký shell hook lên handle `h`, nhưng `Closed` hủy đăng ký bằng handle `0`.
- **Đề xuất sửa**: Lưu `_hwnd` và `_hwndSource` trong `OnSourceInitialized`; gọi `DeregisterShellHookWindow(_hwnd)` và `_hwndSource.RemoveHook(WndProc)` trong `Closing` (hoặc `HwndSource.Disposed`).

#### #3 — `PidGate.Check` có thể ném ngoại lệ chưa bắt nếu `od.pid` chứa đường dẫn `exe` không hợp lệ
- **Vị trí**: `spike/NativeSpike/Core/InstanceIdentity.cs:101`
- **Mô tả**: Dòng 101 gọi `Path.GetFullPath(expectExe)` không nằm trong khối `try/catch`. `PidRecord.TryRead` chỉ kiểm `!string.IsNullOrWhiteSpace(dto.Exe)` chứ không kiểm tính hợp lệ của đường dẫn.
- **Tái hiện**: Ghi `od.pid` hợp lệ về JSON nhưng `"exe": "C:\\bad|path\0"` hoặc chuỗi quá dài; gọi `Gate.VerifyAccount(acc)` sẽ ném `ArgumentException`/`PathTooLongException` thay vì trả về `GateResult.Fail(RefuseReason.BadPidFile, ...)`.
- **Đề xuất sửa**: Kiểm `SpikeRoot.IsUnder(expectExe, _root.EnginesDir)` trước hoặc bọc `Path.GetFullPath(expectExe)` trong `try/catch` trả về `GateResult.Fail(RefuseReason.BadPidFile, ...)`.

#### #4 — Đóng handle tiến trình ngay sau `Process.Start` trước khi đọc `CreatedUtc` và `ExePath`
- **Vị trí**: `spike/NativeSpike/App/Launcher.cs:89-93`
- **Mô tả**: `using (var p = Process.Start(psi)) pid = p.Id;` đóng handle của tiến trình vừa tạo, rồi dòng 91 mới mở lại bằng `_probe.Get(pid)`.
- **Lập luận**: Tạo một khe hở TOCTOU nhỏ giữa lúc tạo và lúc ghi `od.pid`; nếu tiến trình thoát nhanh ngay sau `Start`, handle đã đóng nên không đọc được thông tin tạo ban đầu.
- **Đề xuất sửa**: Khi dùng `WinProcessProbe`, đọc trực tiếp `WinProcessProbe.Read(p.Handle, p.Id)` trong phạm vi `using (var p = ...)` trước khi đóng handle (hoặc giữ `p` mở tới khi đọc xong).

#### #5 — Race condition khi bấm `StartAsync`, `CloseGracefulAsync`, `ForceKillAsync` chồng chéo
- **Vị trí**: `spike/NativeSpike/App/SpikeController.cs:152-155`, `425-455`
- **Mô tả**: `StartAsync` kiểm `if (s.Busy) return false;`, nhưng `CloseGracefulAsync` và `ForceKillAsync` không kiểm `s.Busy` hay `s.Closing`, cũng không đặt `s.Busy`.
- **Tái hiện**: Người dùng bấm "Đóng êm" (chờ tối đa 10 giây) rồi bấm "Bật" hoặc bấm "Đóng êm" thêm lần nữa. Lệnh thứ nhất kết thúc và đặt `s.Closing = false` trong `finally` khi lệnh thứ hai vẫn đang chạy, làm `Tick()` can thiệp giữa chừng.
- **Đề xuất sửa**: Dùng chung một cờ trạng thái (hoặc `SemaphoreSlim(1, 1)` trên `AccountSlot`) để tuần tự hóa `StartAsync`, `CloseGracefulAsync`, `ForceKillAsync` của cùng một TK.

#### #6 — Cờ `--no-toolwindow` làm hỏng nhận diện cửa sổ đã dán trong `WindowFinder` và `SanitizeOriginal`
- **Vị trí**: `spike/NativeSpike/Win32/WindowFinder.cs:36, 60`; `spike/NativeSpike/Win32/GlueWindow.cs:87`
- **Mô tả**: Cả `strippedByUs` (`WindowFinder`) lẫn `stuck` (`GlueWindow.SanitizeOriginal`) đều kiểm tra `(ex & WS_EX_TOOLWINDOW) != 0`. Khi chạy với `--no-toolwindow`, `GlueWindow.Attach` gỡ `WS_CAPTION` và đặt `GWLP_HWNDPARENT` nhưng **không** đặt `WS_EX_TOOLWINDOW`.
- **Tái hiện**: Chạy `--no-toolwindow` với Dummy (hoặc app `requireFrame: true`), hoặc host crash khi đang dán; lần tìm lại cửa sổ sau đó `FindLargest` sẽ bỏ qua cửa sổ đã gỡ khung vì `strippedByUs == false`, và `SanitizeOriginal` không phục hồi lại khung gốc.
- **Đề xuất sửa**: Nhận diện `strippedByUs` dựa trên `owned && (st & WS_CAPTION) != WS_CAPTION` (không bắt buộc `WS_EX_TOOLWINDOW`).

#### #7 — `Smoke.cs` ghi `ex.Message` vào `smoke.txt` khi có ngoại lệ
- **Vị trí**: `spike/NativeSpike/App/Smoke.cs:111` (tương tự ở `spike/NativeSpike/App/SelfTest.cs:224, 251`)
- **Mô tả**: Khi `Smoke.RunAsync` bắt được ngoại lệ, dòng 111 ghi thẳng `ex.Message` vào `<root>\logs\smoke.txt`. Trong .NET, `ex.Message` của `IOException`/`FileNotFoundException`/`UnauthorizedAccessException` thường chứa đường dẫn tuyệt đối có tên người dùng Windows (vd `C:\Users\<user>\...`).
- **Đề xuất sửa**: Chỉ ghi `ex.GetType().Name` và `0x{ex.HResult:X8}` (giống cách `SpikeController.cs:185` đã làm rất tốt).

#### #8 — Thiếu unit test cho `ZaloInstall`, `Authenticode`, `AtomicFile`, `ProcessControl` và thiếu kiểm chứng đóng bị từ chối trong `SelfTest`
- **Vị trí**: `spike/NativeSpike.Tests/NativeSpike.Tests.csproj:23-27`, `spike/NativeSpike/App/SelfTest.cs:134-163, 172-211`
- **Mô tả**:
  - `ZaloInstall` (phân tích phiên bản, tìm bản mới nhất, chép nocap bỏ `ZaloCap.exe`, `.od-copying`/`.od-complete`), `Authenticode` (trích xuất `O=`/`CN=`, `IsTelegramSubject`), `AtomicFile` và `ProcessControl` chưa có bất kỳ unit test nào.
  - `SelfTest.cs` mục 13 chỉ gọi `c.Ctl.Verify(foreign)` mà chưa gọi thử `c.Ctl.CloseGracefulAsync(foreign, ...)` / `c.Ctl.ForceKillAsync(foreign)` để chứng minh đường đóng thực sự trả `CloseOutcome.Refused`; đồng thời chưa kiểm `ForceKillAsync` trên một tiến trình Dummy không phản hồi `WM_CLOSE`.
  - 3 bước kiểm tra `FLASH` (`SelfTest.cs:134-163`) đều đặt `required: false` và trong lần chạy kiểm chứng thực tế cả 3 đều có `flashes=0` (kể cả khi detached và khi `--no-toolwindow`).
- **Đề xuất sửa**: Thêm unit test cho `ZaloInstall` (dùng thư mục giả + delegate `_verifyExe` giả), `Authenticode` (các chuỗi subject), `AtomicFile`; trong `SelfTest`, gọi `CloseGracefulAsync(foreign)` và `ForceKillAsync(foreign)` xác nhận trả về `CloseOutcome.Refused`.

---

### Mức: Vặt

#### #9 — `ZaloInstall.EnsureCore` chưa xử lý bản cài gốc đang tự cập nhật và tệp `ZaloCap.exe` cũ tồn dư
- **Vị trí**: `spike/NativeSpike/Core/ZaloInstall.cs:79-98`
- **Mô tả**: Nếu Zalo gốc đang cập nhật (tệp bị khóa `IOException`, hoặc thư mục `Zalo-<ver>` mới chỉ giải nén tới `Zalo.exe` chưa đủ DLL/resources), `EnsureCore` không retry hoặc có thể chép bản thiếu tệp rồi đánh dấu `.od-complete`. Dòng 84 không kiểm `SpikeRoot.IsUnder` trước `Directory.CreateDirectory`. Ngoài ra, nếu trong `dst` đã lỡ tồn tại `ZaloCap.exe` từ trước, chép đè không xóa nó khiến dòng 98 luôn báo lỗi vĩnh viễn.
- **Đề xuất sửa**: Retry ngắn khi `File.Copy` gặp `IOException` hoặc báo lỗi rõ ràng "bản cài đang cập nhật"; kiểm `IsUnder` ở dòng 84; nếu `ZaloCap.exe` tồn tại trong `dst` (đã kiểm `IsUnder(dst, ZaloNoCapRoot)`) thì xóa trước khi đánh dấu `.od-complete`.

#### #10 — `TelegramArgs.IsSafe` không kiểm `-workdir` nằm trong `engines\` và so khớp phân biệt hoa thường
- **Vị trí**: `spike/NativeSpike/Core/TelegramArgs.cs:21-26`
- **Mô tả**: `TelegramArgs.Build` chặn `-workdir` nằm trong `engines\`, nhưng `IsSafe` không kiểm điều kiện này và chỉ so sánh `args[k] == "-workdir"` phân biệt hoa thường.
- **Đề xuất sửa**: Bổ sung `!SpikeRoot.IsUnder(args[i + 1], Path.Combine(spikeRoot, "engines"))` và so sánh `StringComparison.OrdinalIgnoreCase`.

#### #11 — `PidGate.VerifiedTree` dung sai thời gian ngược `+500ms` và kiểm `ParentOfSelf()` chưa đồng nhất
- **Vị trí**: `spike/NativeSpike/Core/InstanceIdentity.cs:141, 145`; `spike/NativeSpike/Win32/ProcessControl.cs:91`
- **Mô tả**: `info.CreatedUtc + CreatedTolerance < parent.CreatedUtc` cho phép tiến trình tạo **trước** cha tới 500 ms vẫn qua chốt cây con (trên Windows con luôn tạo `>=` cha). Ngoài ra `VerifiedTree` (L141) và `TerminateVerified` (L91) chỉ chặn `_selfPid`, không chặn `ParentOfSelf()` (dù xác suất cha nằm dưới `engines\` gần như bằng 0).
- **Đề xuất sửa**: So sánh `info.CreatedUtc < parent.CreatedUtc` (hoặc dung sai ≤ 10 ms) và kiểm đồng nhất `ParentOfSelf()`.

#### #12 — `GlueWindow.Enforce` thiếu `lock (_lock)` và `Guard`
- **Vị trí**: `spike/NativeSpike/Win32/GlueWindow.cs:175-195`
- **Mô tả**: `Enforce` đọc/ghi `_lastCorrection`, `Corrections`, `_lastCorrectionLog` ngoài `_lock` và chỉ kiểm `IsWindow(Hwnd)` mà không kiểm `PidOf(Hwnd) == Pid` trước khi đọc `Rect(Hwnd)`.
- **Đề xuất sửa**: Bọc thân `Enforce` trong `lock (_lock)` và dùng `Guard("Enforce")`.

#### #13 — `TitleSanitizer.Shape` không gom chữ số ngoài BMP (surrogate pair)
- **Vị trí**: `spike/NativeSpike/Core/TitleSanitizer.cs:90-94`
- **Mô tả**: Dùng `char.IsDigit(c)` thay vì `char.IsDigit(title, i)`, nên chữ số Unicode dạng surrogate pair (vd `𝟏𝟐𝟑`, `U+1D7CF`) không đổi thành `9` mà bị giữ nguyên ở nhánh `else`.
- **Đề xuất sửa**: Dùng `char.IsDigit(title, i)` và tăng `i += Len(title, i)`.

#### #14 — `SafeLog.AppendMemCsv` thiếu `lock` khi ghi nối
- **Vị trí**: `spike/NativeSpike/Core/SafeLog.cs:60-72`
- **Mô tả**: Phương thức `static` không có khóa đồng bộ; nếu sau này gọi từ nhiều luồng có thể ghi trùng dòng header hoặc bị nuốt `IOException`.
- **Đề xuất sửa**: Dùng khóa theo đường dẫn tệp (hoặc chuyển thành phương thức trên instance `SafeLog`).

#### #15 — Timer 500ms trong `TryAttach` không dừng khi `Dispose()`, `TargetDestroyed` chưa được đăng ký, `ZaloInstall._copyLock` chưa `Dispose`
- **Vị trí**: `spike/NativeSpike/App/SpikeController.cs:263-290, 302-304`; `spike/NativeSpike/Core/ZaloInstall.cs:21`; `spike/NativeSpike/App/SpikeController.cs:448`
- **Mô tả**:
  - Timer 500ms tạo trong `TryAttach` vẫn có thể chạy sau `SpikeController.Dispose()`.
  - `WinEventWatcher.TargetDestroyed` đã tạo hook nhưng chưa được `SpikeController.NewGlue` lắng nghe (cửa sổ chết phải đợi tối đa 1 giây đến `Tick()`).
  - `SpikeController.ForceKillAsync` gọi `s.Glue?.Restore("force")` trước khi `Ctl.ForceKillAsync` kiểm `PidGate`.
  - `ZaloInstall._copyLock` (`SemaphoreSlim`) không được giải phóng (nhưng tồn tại suốt vòng đời app).
- **Đề xuất sửa**: Kiểm `if (!_disposed)` trong callback timer; đăng ký `TargetDestroyed`; chỉ `Restore` sau khi `PidGate` xác nhận hoặc giữ nguyên `Guard`.

---

## 4. Kết quả kiểm chứng tự chạy

Thực hiện ngày 2026-11-27 trên `D:\Projects\OmniDock-wt\win32-engineer\spike\NativeSpike.sln` (không chạy `--smoke`, không chạy chế độ thường, không khởi chạy Zalo/Telegram; đã gỡ `ELECTRON*`, `VSCODE*`, `NODE_*`, `CHROME*` khỏi môi trường trước khi chạy `--selftest`):

1. **Build**:
   - Lệnh: `& "C:\Program Files\dotnet\dotnet.exe" build D:\Projects\OmniDock-wt\win32-engineer\spike\NativeSpike.sln --nologo`
   - Kết quả: **Thành công**, `0 Warning(s)`, `0 Error(s)`, mã thoát `0`.
2. **Unit test (xUnit)**:
   - Lệnh: `& "C:\Program Files\dotnet\dotnet.exe" test D:\Projects\OmniDock-wt\win32-engineer\spike\NativeSpike.sln --no-build --nologo`
   - Kết quả: **80/80 đạt** (`Failed: 0, Passed: 80, Skipped: 0`, 696 ms), mã thoát `0`.
3. **Selftest (chỉ chạy app giả `NativeSpike.Dummy`)**:
   - Lệnh: `NativeSpike.exe --selftest` (sau khi gỡ 4 tiền tố biến môi trường).
   - Kết quả: **Đạt**, mã thoát `0`, `pass=38 fail=0 elapsed_s=12.0` trên gốc tạm `%TEMP%\omnidock-native-selftest-20261127-214510-33868`.
   - Ghi nhận: 3 mục thông tin (`required: false`) liên quan `HSHELL_FLASH` (`flash_while_glued`, `flash_while_detached`, `flash_glued_owner_only_no_toolwindow`) đều báo `flashes=0` (dù `shell_hook=True`), khác với nhận xét ở `SpikeController.cs:69` (chưa chắc do trạng thái foreground/desktop session lúc chạy hay do cơ chế `FlashWindowEx` với cửa sổ WPF).
