# Spec Giai đoạn 0 (spike) — hợp đồng chung cho S0-A, S0-B, S0-C

Bản 2026-11-27. Nguồn chung cho WebSpike (S0-A), NativeSpike (S0-B) và checklist test tay (S0-C).
Mục tiêu GĐ0 (xem `docs/PLAN.md`): với mỗi nền tảng × chế độ, chứng minh 2 TK chạy đồng thời và cô lập, hiển thị/gắn
trong cửa sổ chính, có tín hiệu badge, gửi/tải file đúng thư mục TK, còn đăng nhập sau khởi động lại, ghi khả năng gọi.
Spike là mã thử, không phải sản phẩm: ưu tiên đo được và an toàn, không cần đẹp.

## 1. Thư mục dữ liệu (ngoài repo)
Gốc: `%LOCALAPPDATA%\OmniDock-Spike\` (biến `OMNIDOCK_SPIKE_ROOT` ghi đè gốc, dùng cho test/selftest).
```
<root>\web\udf\<acc>\            UDF riêng mỗi TK (chế độ udf)
<root>\web\shared\               một UDF chung, mỗi TK một profile tên <acc> (chế độ profile)
<root>\downloads\<acc>\          file tải về của TK (cả Web lẫn Native nếu điều khiển được)
<root>\native\zalo\<acc>\        gốc hồ sơ giả của Zalo PC (USERPROFILE/APPDATA/LOCALAPPDATA/TEMP bên dưới)
<root>\native\telegram\<acc>\    -workdir của Telegram Desktop
<root>\engines\zalo-nocap\<ver>\ bản sao Zalo PC không có ZaloCap (chép từ thư mục cài, chỉ đọc nguồn)
<root>\engines\telegram\         Telegram Desktop portable chính thức (Orchestrator tải + kiểm chữ ký)
<root>\logs\                     web-spike.log, native-spike.log, web-mem.csv, native-mem.csv
```
Mã KHÔNG được ghi ra ngoài `<root>` (trừ thư mục build trong repo). Mọi đường dẫn tạo từ `<acc>` phải kiểm hợp lệ
(chỉ `[a-z0-9-]`, ≤ 32 ký tự) và kiểm kết quả nằm dưới `<root>` sau `Path.GetFullPath`.

## 2. Tài khoản
`<acc>` = `<nền tảng>-<n>`, n ∈ {1, 2}.
- Web: `zalo-1/2`, `messenger-1/2`, `teams-1/2`, `telegram-1/2`, `whatsapp-1/2`.
- Native: `zalopc-1/2`, `tgdesk-1/2`.

URL mặc định Web (ghi vào `<root>\web-accounts.json` lần đầu chạy, người dùng sửa được):
| Nền tảng | URL |
|---|---|
| zalo | `https://chat.zalo.me/` |
| messenger | `https://www.facebook.com/messages/` (messenger.com đã đóng 04/2026) |
| teams | `https://teams.microsoft.com/v2/` (TK cá nhân có thể chuyển sang `teams.live.com`) |
| telegram | `telegram-1`: `https://web.telegram.org/k/`; `telegram-2`: `https://web.telegram.org/a/` |
| whatsapp | `https://web.whatsapp.com/` (spike phụ) |

## 3. Log: định dạng và quy tắc làm sạch (BẮT BUỘC)
Một dòng một sự kiện, UTF-8, ghi nối:
`2026-11-27T20:00:00.000+07:00 INFO [teams-1] TITLE count=3 shape="(9) a | a" brand=Teams`
- ĐƯỢC ghi: nền tảng, `<acc>`, chế độ, số đếm, PID, tên exe, MB, host (không path/query/fragment), đuôi file + số byte,
  bool, tên loại lỗi + HRESULT, tên quyền (Notifications/Microphone...), lớp cửa sổ (class name).
- CẤM ghi: tiêu đề thô, tiêu đề/nội dung/icon/tag của thông báo, URL đầy đủ, path/query (có thể chứa id hội thoại),
  tên file tải về, cookie/token, bất kỳ chữ nào lấy từ DOM hay cửa sổ app nhắn tin.
- `count`: số chưa đọc lấy từ tiêu đề theo bảng §4; không có số → `count=null`.
- `shape`: hình dạng tiêu đề để học định dạng mà không lộ nội dung: mỗi dãy liên tiếp gồm chữ cái (mọi ngôn ngữ, kể cả
  dấu tiếng Việt) và khoảng trắng nằm giữa chữ → `a`; mỗi dãy chữ số → `9`; ký tự khác giữ nguyên; cắt 40 ký tự.
  Ví dụ `(12) Nguyễn Văn A | Messenger` → `(9) a | a`.
- `brand`: từ nhãn hiệu cố định có trong tiêu đề (Zalo, Messenger, Facebook, Teams, Telegram, WhatsApp), không phân biệt hoa thường.
- Chỉ ghi TITLE khi `count` hoặc `shape` đổi so với lần trước của TK đó.

## 4. Badge
| Nguồn | Cách lấy |
|---|---|
| Web: tiêu đề | `DocumentTitleChanged` → bộ phân tích chung: số trong ngoặc ở đầu `(N)` hoặc `[N]`, hoặc ở cuối `(N)`; `N+` → N |
| Web: favicon | `FaviconChanged` → chỉ ghi `FAVICON kind=data|http changed=1` (không ghi URL). Zalo Web: dùng logic `FaviconUnreadDetector` của MultiDepLao (favicon `data:` = có tin chưa đọc) |
| Web: thông báo | `NotificationReceived`: đặt `Handled = true`, tăng bộ đếm của TK, ghi `NOTIFY n=<tổng>`. KHÔNG đọc thuộc tính chuỗi/URI nào của `Notification` (Title, Body, Tag, IconUri, BadgeUri, ImageUri, Language...). Được gọi `ReportShown()` |
| Native: tiêu đề | Tiêu đề cửa sổ chính qua bộ làm sạch chung (Zalo PC luôn "Zalo"; Telegram có thể có số) |
| Native: nhấp nháy | `RegisterShellHookWindow` + `HSHELL_FLASH` cho HWND của TK → ghi `FLASH` (API công khai, không đọc nội dung) |
| Native Zalo: UIA | Tùy chọn: logic `UnreadBadgeProbe` của MultiDepLao (chỉ đọc hình học + Name của đúng phần tử huy hiệu) |

## 5. WebSpike (S0-A) — `spike/WebSpike/`
- WPF .NET 10 (`net10.0-windows`), NuGet `Microsoft.Web.WebView2` bản stable mới nhất (≥ 1.0.2903.40), test xUnit ở
  `spike/WebSpike.Tests/`, solution `spike/WebSpike.sln`. Lõi thuần (phân tích tiêu đề, làm sạch log, đường dẫn) tách
  khỏi WPF để test được.
- Chế độ cô lập chọn khi khởi động: `--mode udf` (mặc định) hoặc `--mode profile`. `AllowSingleSignOnUsingOSPrimaryAccount=false`.
- Giao diện: cột trái 10 TK (nền tảng, `<acc>`, trạng thái Tắt/Đang chạy/Ngủ/Lỗi, badge, MB); vùng phải hiện WebView2
  của TK đang chọn (chuyển TK không tắt TK khác, WebView ẩn vẫn chạy). Nút: Bật, Tắt, Ngủ, Thức, Bộ nhớ thấp (bật/tắt),
  Tải lại, Mở thư mục tải về; thanh trên: chế độ, Bật tất cả, Đo RAM, mở thư mục log.
- Ngủ: ẩn → `TrySuspendAsync()`; Thức: `Resume()` → hiện. Bộ nhớ thấp: `MemoryUsageTargetLevel = Low` (tùy chọn tự bật khi TK bị ẩn).
- Quyền (`PermissionRequested`): Notifications, Microphone, Camera → Allow; còn lại mặc định; ghi `PERMISSION kind=… decision=…`.
  `ScreenCaptureStarting` → cho phép, ghi `SCREENCAP`.
- Tải về: `DownloadStarting` → `ResultFilePath = <root>\downloads\<acc>\<tên đã làm sạch>` (bỏ thư mục, chặn `..`, tên trùng
  thì thêm ` (n)`); ghi `DOWNLOAD start ext=…` và `DOWNLOAD done bytes=… in_account_dir=true`. Chế độ profile: đặt cả
  `Profile.DefaultDownloadFolderPath`.
- Cửa sổ mới (`NewWindowRequested`): host đăng nhập/thuộc nền tảng (microsoft, live, office, facebook, fbcdn, zalo,
  telegram, whatsapp…) → mở cửa sổ WPF con dùng CÙNG environment/profile của TK; host khác → trình duyệt mặc định. Ghi host.
- RAM: chế độ udf: cây tiến trình từ `BrowserProcessId` (tổng private + working set, số tiến trình); chế độ profile: tổng
  tiến trình trình duyệt chung + phân bổ theo TK nếu lấy được (`GetProcessExtendedInfosAsync`). Ghi mỗi 60 s và khi bấm
  Đo RAM vào log (`MEM …`) và `web-mem.csv`.
- KHÔNG: chạy script trong trang, đọc DOM/cookie, sửa request, đổi UserAgent, ghi dữ liệu trang ra ngoài UDF.
- `--selftest [--mode udf|profile]`: không mạng; gốc tạm (`OMNIDOCK_SPIKE_ROOT` = thư mục tạm); 2 TK giả mở trang test
  cục bộ qua `SetVirtualHostNameToFolderMapping` (https, secure context). Trang test đặt `document.title = "(3) Test"`, gọi
  `new Notification(...)`, tải một blob nhỏ, ghi `localStorage`. Kiểm: count=3, NOTIFY n=1, file nằm trong
  `downloads\<acc>`, TK 2 không thấy `localStorage` của TK 1, log không chứa chuỗi bí mật mà trang test đặt trong
  tiêu đề/thông báo/tên file. Thoát mã 0 nếu đạt, in tóm tắt; tự thoát sau ≤ 60 s.

## 6. NativeSpike (S0-B) — `spike/NativeSpike/`
- WPF .NET 10 + Win32 interop, test xUnit `spike/NativeSpike.Tests/`, solution `spike/NativeSpike.sln`.
- Zalo PC: tìm bản cài mới nhất ở `%LOCALAPPDATA%\Programs\Zalo\Zalo-<ver>\` (chỉ đọc), kiểm chữ ký, chép sang
  `engines\zalo-nocap\<ver>\` bỏ ZaloCap; chạy với môi trường con cô lập (`ChildEnvironment` của MultiDepLao).
- Telegram: `engines\telegram\Telegram.exe` (kiểm Authenticode, người ký Telegram FZ-LLC, trước MỖI lần chạy);
  LUÔN truyền `-workdir <root>\native\telegram\<acc>` (thiếu `-workdir` Telegram có thể dùng `%APPDATA%\Telegram Desktop`
  = dữ liệu thật → cấm tuyệt đối), thêm `-noupdate`.
- Gắn cửa sổ kiểu "dán" (owner + SetWindowPos theo vùng chủ, KHÔNG SetParent): chép `GlueWindow`/`GlueController`.
- Chốt PID: tệp `<thư mục TK>\od.pid` (PID + thời điểm tạo + đường dẫn exe). Trước mọi thao tác đóng: còn sống, exe nằm
  dưới `<root>\engines\`, thời điểm tạo khớp, thuộc cây do spike khởi chạy. Đóng êm (WM_CLOSE) trước, ép chỉ khi
  người dùng bấm "Ép tắt" và chốt PID qua.
- Giao diện: cột trái 4 TK (`zalopc-1/2`, `tgdesk-1/2`), vùng phải là chỗ dán cửa sổ native; nút Bật, Đóng êm, Ép tắt,
  Gắn/Tháo, Mở thư mục TK, Đo RAM. Log TITLE/FLASH/MEM/GLUE/FOCUS theo §3.
- Ghi nhận cho checklist: focus và gõ tiếng Việt (Unikey/IME) vào cửa sổ Qt của Telegram và cửa sổ Electron của Zalo
  khi đã dán; di chuyển/thu nhỏ/đổi kích thước cửa sổ chính; Zalo PC: chỉ 1 TK giữ quyền gọi, Zalo thật đang chạy có thể đang giữ.
- `--selftest`: dùng một app giả nhỏ trong solution (`spike/NativeSpike.Dummy/`, cửa sổ có tiêu đề `(2) Dummy`) để thử
  khởi chạy với môi trường cô lập, tìm cửa sổ, dán, làm sạch tiêu đề, chốt PID, đóng êm, và TỪ CHỐI đóng một PID không do
  spike khởi chạy (chỉ kiểm logic, không đóng thật). Thoát mã 0 nếu đạt.

## 7. An toàn chung (chép vào mọi đề bài)
Máy đang chạy Zalo thật (~17 tiến trình) và Teams thật. Không kill/đóng tiến trình nào không do spike khởi chạy (không
`taskkill /IM`, không `Stop-Process -Name`, không đóng theo tên). Không đọc/ghi `%APPDATA%\ZaloData`,
`%APPDATA%\Telegram Desktop` (cả exe), `%LOCALAPPDATA%\Packages\MSTeams_*`. Khi khởi chạy app Electron/Chromium/Qt
từ spike: gỡ `ELECTRON*`, `VSCODE*`, `NODE_*`, `CHROME*` khỏi môi trường con.
