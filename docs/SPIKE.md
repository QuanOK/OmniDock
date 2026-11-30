# SPIKE OmniDock: dữ kiện khảo sát và go/no-go theo nền tảng

## 1. Khảo sát máy (2026-11-23, chỉ đọc)
| Mục | Hiện trạng | Hệ quả |
|---|---|---|
| OS | Windows 11 Pro build 26300 (Insider), x64; 15,6 GB RAM; 8 nhân/12 luồng; màn 1920x1080 @100% | Cần thử thêm Win10 và DPI 125–150% trước phát hành |
| WebView2 Runtime | 157.0.4341.60 (HKLM); Edge 158 | Đủ mới cho NotificationReceived / ScreenCaptureStarting (kiểm lại ở spike) |
| Zalo PC | 26.11.12 (+ 2 bản cũ) ở `%LOCALAPPDATA%\Programs\Zalo\Zalo-<ver>\`; `%APPDATA%\ZaloData` tồn tại; **đang chạy** (17 tiến trình + ZaloCap) | Dữ liệu và tiến trình thật: tuyệt đối không đụng, không kill |
| Telegram Desktop | 7.4.4, cài thường ở `%APPDATA%\Telegram Desktop\Telegram.exe`, **thư mục cài trùng thư mục dữ liệu thật** (`tdata`); không có bản Store; không chạy | Không chạy exe từ thư mục cài thật (updater có thể ghi vào đó); dùng bản sao/portable riêng nếu đi Native |
| Microsoft Teams | Teams mới (MSIX) 26304.1207; **đang chạy**; không có Teams cổ điển | MSIX: khó tách thư mục dữ liệu, ưu tiên Web |
| Messenger desktop | Không cài | Chỉ còn đường Web |
| Khác | Discord có; WhatsApp, Slack không | |
| Công cụ | .NET SDK 8.0.428 + 10.0.404 (có trong PATH); git 2.55; Python 3.14; Inno Setup 6 ở `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`; winget | Đủ để build + đóng gói |
| Shell IDE | Có `ELECTRON_RUN_AS_NODE`, `VSCODE_*`, `NODE_*`, `CHROME_CRASHPAD_PIPE_NAME` | Phải gỡ khỏi môi trường con khi chạy app Electron/Chromium (bẫy MultiDepLao) |

## 2. Kế thừa từ MultiDepLao (`D:\Projects\MultiDepLao`, GPL-3.0, cùng chủ sở hữu)
- Đã chứng minh với Zalo PC: cô lập bằng USERPROFILE/APPDATA/LOCALAPPDATA/TEMP của tiến trình con
  (`Core/ChildEnvironment.cs`); gắn cửa sổ kiểu "dán" (owner + đặt vị trí, KHÔNG SetParent vì mất focus/IME):
  `Win32/GlueWindow.cs` + `App/GlueController.cs`; chốt an toàn tắt tiến trình bằng `mz.pid` + thời điểm tạo
  (`Core/InstanceIdentity.cs`).
- Giới hạn Zalo PC đã biết: ZaloCap xung đột khi ≥2 instance (dùng bản sao thiếu ZaloCap, mất nút chụp); chỉ 1 tài khoản
  giữ quyền gọi (pipe cố định, đổi mất ~9 s); tiêu đề cửa sổ luôn "Zalo" (badge phải dùng UI Automation);
  ~1,2–1,6 GB RAM/tài khoản PC, ~0,45 GB/tài khoản Web.
- Lõi tái dùng được: AtomicFile, AppConfig/ProfileStore, AppLock (PBKDF2), DataRoot (portable.txt), InstanceManager/Identity,
  MemoryGovernor, Loc/Strings, WebView2Runtime, WebAccountHost, WinRtToast (COM), TrayController, HotkeyController,
  ThemeManager, AutoStart, GracefulCloser, IdleTime, build/publish.ps1 + package.ps1 + installer.iss.
- Không mang sang: tên/logo Multi DépLào, QR ủng hộ, mọi lớp riêng Zalo PC (trừ khi provider Zalo Native dùng lại).

## 3. Tài liệu công khai theo nền tảng (2026-11-23)
Nguồn đầy đủ: `.doi-bot/nghien-cuu/nen-tang.md` (bot nghien-cuu). Ký hiệu: ✔ = Orchestrator đã đối chiếu trang gốc;
• = bot ghi có nguồn, chưa đối chiếu; ? = chưa xác minh, phải thử ở spike.

### WebView2 (chung)
- ✔ Mỗi user data folder (UDF) = một phiên/tiến trình trình duyệt riêng; MS khuyên tránh quá nhiều UDF cùng lúc vì RAM/đĩa,
  thay bằng nhiều profile trong một UDF ([user-data-folder](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/user-data-folder)).
  → Spike phải đo cả hai: UDF/tài khoản (cô lập tiến trình, lỗi một TK không kéo TK khác) và profile/tài khoản (ít RAM).
- ✔ `NotificationReceived` stable từ SDK 1.0.2739.15 / runtime 128 ([notes](https://learn.microsoft.com/en-us/microsoft-edge/webview2/release-notes/sdk/1-0-2739-15));
  ✔ `ScreenCaptureStarting` stable từ SDK 1.0.2903.40 / runtime 131 ([notes](https://learn.microsoft.com/en-us/microsoft-edge/webview2/release-notes/sdk/1-0-2903-40)).
  • `FaviconChanged` từ 1.0.1293.44; `DownloadStarting.ResultFilePath`, `PermissionRequested`, `TrySuspendAsync`, `MemoryUsageTargetLevel`.
- • `TrySuspendAsync` dừng JS → không dùng cho TK cần nhận cuộc gọi/thông báo; dùng `MemoryUsageTargetLevel=Low` khi chạy nền.

### Zalo
- • Zalo Web `chat.zalo.me`: đăng nhập QR/mật khẩu; ? một TK chỉ giữ 1 phiên máy tính (web hoặc PC), đăng nhập web mới đá phiên cũ
  (nguồn thứ cấp); ? gọi thoại/video trên web trong WebView2; ? tiêu đề tab có số chưa đọc (MultiDepLao đọc từ favicon).
- • Điều khoản Zalo cấm công cụ bên thứ ba/bot/giả lập ([dieukhoan](https://zalo.vn/dieukhoan)): rủi ro chung cho mọi app đa tài khoản.
- Native Zalo PC: đã chứng minh ở MultiDepLao (xem mục 2), chi phí cao (~1,2–1,6 GB/TK, 1 TK gọi).

### Facebook Messenger
- ✔ App desktop Windows ngừng 15/12/2025 ([TechCrunch](https://techcrunch.com/2025/12/15/facebook-messengers-desktop-app-is-no-more/)).
- ✔ messenger.com ngừng từ 04/2026, chuyển về `facebook.com/messages`; người không có TK Facebook chỉ còn app di động
  ([TechCrunch](https://techcrunch.com/2026/02/19/meta-is-shutting-down-messengers-standalone-website/)). → **Chỉ còn Web.**
- • E2EE: phiên mới phải nhập PIN Secure Storage để xem lịch sử → UDF phải bền, không xóa khi ngủ/tắt.
- ? Meta có chặn/checkpoint khi đăng nhập trong WebView2 (chỉ có tuyên bố chặn Android WebView, 2021). Tiêu đề tab khi có tin mới.

### Microsoft Teams
- • Teams 2.x: WebView2 + MSIX, dữ liệu ở `%LOCALAPPDATA%\Packages\MSTeams_8wekyb3d8bbwe`, không có tham số tách thư mục dữ liệu,
  đa tài khoản sẵn có nhưng trong một cửa sổ. → **Web.**
- ✔ Teams web hỗ trợ Edge/Chrome/Firefox (3 bản mới nhất); cần cho phép cookie bên thứ ba; không hỗ trợ VDI; trang không nhắc WebView2
  ([teams-client-web](https://learn.microsoft.com/en-us/microsoftteams/teams-client-web)).
- • Web thiếu: pop-out, gallery tối đa 9 ô. • Tenant có Conditional Access có thể chặn thiết bị không quản lý.
- ? Phải tắt SSO theo tài khoản Windows (`AllowSingleSignOnUsingOSPrimaryAccount=false`) để các TK không dính phiên Windows.

### Telegram
- ✔ tdesktop: `-workdir` có trong parser (`core/launcher.cpp`); tên single-instance băm MD5 từ workdir (`core/sandbox.cpp`)
  → nhiều instance song song được; khóa QLockFile theo đường dẫn exe nhưng instance có workdir riêng vẫn chạy (gManyInstance).
  Không có cờ `-many`. Có `-noupdate`, `-startintray`.
- ✔ Updater dàn tệp ở `<workdir>/tupdates` nhưng thay exe trong thư mục exe → **không chạy exe của bản cài thật**
  (`%APPDATA%\Telegram Desktop`, trùng thư mục dữ liệu thật); Native phải dùng bản sao exe riêng.
- • Web K (`/k`) và Web A (`/a`) đều là client chính thức mã nguồn mở; ? gọi thoại/video trên web; ? định dạng tiêu đề.
- • Đa tài khoản sẵn có: 3 (tối đa 6 với Premium) trong một instance.

## 4. Go/no-go theo nền tảng (Giai đoạn 0)
Nguồn: test tay của người dùng 2026-11-30 (WebSpike udf) + `web-spike.log` đã làm sạch. Giới hạn: Messenger, Teams,
Telegram, WhatsApp chỉ có 1 TK test → "2 TK đồng thời" kiểm bằng slot 2 mở ra trang đăng nhập trống (cô lập cookie OK),
2 TK khác nhau chỉ thử thật với Zalo. Native (Zalo PC, Telegram Desktop): chờ test tay phần C.

| Nền tảng | Chế độ | Cô lập | Badge (nguồn) | NOTIFY | Tải file đúng thư mục TK | Gọi/ghi âm | Còn đăng nhập sau mở lại | RAM private/TK | Kết luận |
|---|---|---|---|---|---|---|---|---|---|
| Zalo | Web udf | OK (2 TK khác nhau) | favicon `data:` có số; tiêu đề không có số | 0 | OK | chưa thử | OK | 560–900 MB | **GO** (badge qua favicon) |
| Messenger | Web udf | OK | tiêu đề `(N) Messenger \| Facebook` | 0 | chưa thử | chưa thử | OK | 385–900 MB | **GO** |
| Teams | Web udf | OK; không dính SSO Windows | tiêu đề `(N) … \| Teams` | 0 | OK | OK (hỏi quyền: host `teams.cloud.microsoft` chưa trong danh sách) | OK | 830–1215 MB | **GO**, thêm `cloud.microsoft` |
| Telegram | Web K / A udf | OK | tiêu đề `N Telegram` / `N,NNN Telegram` (parser spike chưa đọc), favicon `data:` | 0 | OK | ghi âm OK | OK | 650–920 MB | **GO**, sửa parser |
| WhatsApp | Web udf | OK | tiêu đề `(N) WhatsApp` | 0 | chưa thử | ghi âm OK | OK | 570–970 MB | **GO** (spike phụ) |
| Zalo | PC native (nocap) | OK (2 TK khác nhau) | tiêu đề nhấp nháy `a - a` khi có tin, không số; FLASH chỉ lúc khởi động | – | **Lỗi: hộp Save As mở Downloads thật** | gọi OK (`zalopc-1`) | chưa thử | 880–1025 MB | **GO có điều kiện**: gõ tiếng Việt + thư mục tải về |
| Telegram | Desktop native (portable) | OK (slot 2 trang đăng nhập trống) | tiêu đề `Telegram (N)` có số | – | chưa thử | ghi âm OK | chưa thử | 440–490 MB | **GO có điều kiện**: gõ tiếng Việt |

Phát hiện chung (Web):
- `NotificationReceived` = 0 trên mọi trang thật dù đã cho phép Notifications (selftest với `new Notification` thì đạt).
  Suy đoán: trang dùng thông báo qua service worker, WebView2 không chuyển qua sự kiện này. → "Có tin mới" phải suy từ badge tăng.
- RAM chế độ udf: 10 TK ≈ 9,1 GB tổng (WebSpike hiển thị). Cần đo chế độ profile trước khi chốt mặc định.
- Chưa kiểm: Thức sau Ngủ trên trang thật, chia sẻ màn hình, Bộ nhớ thấp.

Phát hiện chung (Native, test tay 2026-11-30 + smoke):
- **Gõ tiếng Việt (Unikey) không ra dấu ở cả Zalo PC và Telegram khi dán.** Focus đúng (log `FOCUS fg=account main=true`).
  Giả thuyết chưa kiểm: Unikey nhớ chế độ V/E theo từng exe, hai exe mới (bản sao nocap, portable) mặc định E; hoặc cách
  dán (owner + WS_EX_TOOLWINDOW). Kiểm ở đầu GĐ3: thử Ctrl+Shift trong cửa sổ, thử khi Tháo, thử `--no-toolwindow`,
  thử bộ gõ Windows. MultiDepLao chọn cách dán owner (không SetParent) chính vì giữ được focus/IME với Zalo PC → nghiêng về giả thuyết 1 (chưa kiểm).
- Tải file Zalo PC: Windows lấy thư mục Downloads theo Known Folder (registry), không theo biến môi trường của spike →
  file có thể rơi vào Downloads thật. Không ép được mà không can thiệp Zalo → hướng dẫn đặt thư mục lưu trong cài đặt Zalo từng TK.
- Zalo nocap + Telegram portable ghi đè protocol HKCU (`zalo`, `tg`, `tonsite`) mỗi lần khởi động; MultiDepLao cũng vậy.
- Đóng cửa sổ host không đóng app native: TK chạy ngầm, tách khỏi host → bản thật phải đóng êm/hỏi khi thoát và gắn lại theo od.pid khi mở.
- Zalo Đóng êm (WM_CLOSE) chỉ thu xuống khay → cần Ép tắt có chốt PID.
- Zalo tự đổi window style sau khi dán; spike phát hiện và dán lại được.
