# Soát chéo S0-A — WebSpike (Gemini viết) — người soát: kiem-tra-claude

- Ngày: 2026-11-27. Mã soát: `D:\Projects\OmniDock-wt\lap-trinh\spike\WebSpike\`, `spike\WebSpike.Tests\` (nhánh `bot/lap-trinh`, toàn bộ chưa track).
- Đối chiếu: `docs/S0-SPEC.md` §1–§5, §7; đề bài `_chung/nhiem-vu/lap-trinh.md`; báo cáo `_chung/ket-qua/lap-trinh.md`; tham chiếu `MultiDepLao/src/MultiDepLao.App/WebAccountHost.cs`.
- Không sửa mã. Không chạy chế độ thường. Không kill tiến trình nào.

## Kết luận: **CHƯA ĐẠT**

| Mức | Số lỗi |
|---|---|
| Chặn | **1** (rò một phần tên file tải về vào log qua `ext=`) |
| Nên sửa | 9 |
| Vặt | 12 |

Nhìn chung mã khá tốt: không đọc thuộc tính chuỗi/URI nào của `Notification`, không ghi `DocumentTitle`, `Source`, `FaviconUri` hay URL thô,
cô lập udf/profile đúng, không kill theo tên, build/test/selftest đều qua. Chỉ có **một** lỗi chặn và sửa được bằng vài dòng
(thu hẹp `SafeExtension`). Sửa xong lỗi đó (cộng thêm test) thì có thể chấm lại là ĐẠT. Nên sửa luôn N1–N4 trong cùng lượt.

## Kết quả tự chạy

| Lệnh | Kết quả |
|---|---|
| `dotnet build spike\WebSpike.sln -c Debug` | Build succeeded, **0 cảnh báo, 0 lỗi** |
| `dotnet test spike\WebSpike.sln --no-build` | **83/83 xanh**, 0 skip |
| `WebSpike.exe --selftest --mode udf` (Start-Process, `OMNIDOCK_SPIKE_ROOT` để trống) | **exit 0**, 7,1 s; 6/6 check PASS; RAM 631,7 MB WS / 12 tiến trình; suspend/resume ok |
| `WebSpike.exe --selftest --mode profile` | **exit 0**, 7,8 s; 6/6 check PASS; RAM 393,0 MB WS / 7 tiến trình (`own_plus_shared`) |
| Grep phân biệt hoa thường `SECRET|7f3a|report` trong `web-spike.log` + `web-mem.csv` của 2 lần chạy | 0 kết quả |
| Tiến trình còn sót sau selftest (`msedgewebview2` có dòng lệnh chứa thư mục selftest, `WebSpike.exe`) | 0 |
| Grep `Kill|GetProcessesByName|taskkill|Stop-Process` | 0 kết quả |
| Grep `ExecuteScriptAsync` | chỉ có trong `SelftestRunner.cs:137,160,161` |
| Grep `Notification.` trong mã C# | chỉ có `e.Notification.ReportShown()` (`WebHostManager.cs:540`) |

Gốc tạm của 2 lần chạy: `%TEMP%\OmniDock-WebSpike-Selftest-udf-bc7f4f85…` và `…-profile-2d03a9ce…`. Do selftest tự tạo, mình không xóa.
Ghi chú: trong `selftest.txt` có xuất hiện chữ `secret` nhưng đó là tên check `no_secret_in_logs`, không phải chuỗi bí mật.

## Bảng kiểm mục a–j

| Mục | Kết luận | Tệp:dòng |
|---|---|---|
| a. Log/CSV rò nội dung | **CÓ RÒ (chặn B1)**: `ext=` có thể chứa một đoạn tên file. Còn lại không rò: không ghi `DocumentTitle`/`Source`/`FaviconUri`/URI thô; lỗi chỉ ghi tên kiểu + HRESULT, không ghi `ex.Message`; quyền và cửa sổ mới chỉ ghi host. Riêng `SafeLog` vẫn nhận **chuỗi tùy ý** (N1) | B1: `DownloadPath.cs:105-135`, `WebHostManager.cs:581-582`. Không rò: `WebHostManager.cs:500,513-529,535-542,561,606-607`, `SafeLog.cs:93-94`. N1: `SafeLog.cs:36-110,147-161` |
| b. `TitleBadge` | Đúng count/shape/brand theo spec và đúng ví dụ tiếng Việt (NFC lẫn NFD). Shape không bao giờ chứa chữ cái ngoài `a` (chữ không Latin và dấu Mn/Mc/Me đều thành `a`; chữ số Unicode thuộc nhóm Nd thành `9`). Còn để lọt nguyên dạng: số dạng No/Nl (`²`, `①`, `Ⅻ`), emoji, ký tự định dạng Cf (RLO U+202E), C1 (U+0085), U+2028 khi không nằm giữa chữ (V2). Cắt 40 tính theo đơn vị UTF-16 nên có thể cắt đôi cặp surrogate (V3). Nhận cả `[N]` ở cuối và ngoặc lệch `(3]` (V4) | `TitleBadge.cs:22-28,88,126-137,140-147` |
| c. Cô lập | **ĐẠT.** Chế độ udf: mỗi TK một environment tại `web\udf\<acc>`. Chế độ profile: một environment chung tại `web\shared` và `ProfileName=<acc>`. `AllowSingleSignOnUsingOSPrimaryAccount=false` nằm trong hàm tạo environment dùng chung cho cả 2 chế độ. Cửa sổ con dùng đúng `env` của TK mở nó, và ở chế độ profile còn đặt `ProfileName=id`. Selftest chế độ profile xác nhận `localStorage` cô lập | `WebHostManager.cs:261-273,331-351,603-640` |
| d. Tải về | Mọi lượt tải (kể cả từ cửa sổ con) đều bị ép vào `downloads\<acc>\`. Đã chặn `..`, đường dẫn tuyệt đối, ADS (`:` thành `_`), `CON`/`NUL`/`CON.txt`, tên dài (thân tên ≤ 80, đuôi ≤ 16). Thiếu: tên thiết bị có nhiều chấm `nul.tar.gz`, `COM¹`, `CONIN$` (N6). File có sẵn không bị ghi đè, **nhưng** 2 lượt tải trùng tên chạy đồng thời có thể nhận cùng đường dẫn (N4). `in_account_dir` tính theo đường dẫn dự định, không theo đường dẫn thực tế (N5) | `DownloadPath.cs:15-20,28-100`, `WebHostManager.cs:573-600` |
| e. Quyền, NewWindowPolicy, trình duyệt ngoài | Quyền đúng spec: Notifications/Mic/Camera → Allow, còn lại Default, ScreenCapture → cho phép (nhưng cấp cho mọi origin, V1). Mở trình duyệt ngoài chỉ nhận http/https, kiểm 2 lớp nên `file:`, `javascript:`, `ms-*:` bị chặn ở NewWindow. **Nhưng** chưa xử lý `LaunchingExternalUriScheme`: custom protocol (`msteams:`, `zalo:`, `tg:`…) vẫn đi theo hộp thoại mặc định của WebView2 (N2). Popup `about:blank` hoặc URI rỗng được mở thành cửa sổ con, rồi điều hướng được tới host bất kỳ (N3) | `WebHostManager.cs:546-570,603-615,675-682`, `NewWindowPolicy.cs:56-73` |
| f. Selftest | Gốc tạm mới mỗi lần **chỉ khi `OMNIDOCK_SPIKE_ROOT` chưa đặt** (tên có GUID). Nếu biến đã đặt thì dùng lại nguyên thư mục, log cũ bị nối vào và check có thể đạt nhờ dữ liệu cũ (N7). Kiểm đúng các mục spec yêu cầu: count=3, NOTIFY, file trong `downloads\test-1`, cô lập, bí mật, sự kiện log. Trang test chạy cục bộ qua `SetVirtualHostNameToFolderMapping`. Chưa chắc dịch vụ nền của WebView2 (SmartScreen kiểm tải về) có gọi mạng không (V11). Không dọn thư mục tạm (V10) | `App.xaml.cs:39-50`, `SelftestRunner.cs:68-70,105-117,160-192` |
| g. Tiến trình | **ĐẠT.** Không đóng/kill tiến trình nào (grep 0). Đo RAM theo cây từ `BrowserProcessId`, nhưng không kiểm thời điểm tạo, nên PID tái dùng có thể làm cộng nhầm một tiến trình mồ côi ngoài cây (chỉ sai số đo, V6) | `ProcessMemory.cs:67-135`, `WebHostManager.cs:695-805` |
| h. Ngủ/thức, bộ nhớ thấp, tắt TK | Ẩn rồi mới `TrySuspendAsync`, `Resume` rồi mới hiện: đúng. `MemoryUsageTargetLevel` áp riêng từng view. Ở chế độ profile, Tắt TK chỉ dispose controller của TK đó, browser chung vẫn chạy, không ảnh hưởng TK khác. Có race Tắt→Bật khi đang khởi động (N8). Bỏ tick "Tự giảm RAM" không trả các view về Normal (V9). Chưa chắc: ở chế độ profile, tắt TK cuối cùng (browser thoát) rồi bật lại trên cùng environment cũ có lỗi không, cần test tay | `WebHostManager.cs:281-297,299-474,808-822` |
| i. Test xUnit | 83 test (gồm InlineData) phủ đủ các mục đề bài yêu cầu tối thiểu, có kiểm giá trị cụ thể chứ không chỉ chạy qua. **Thiếu** các test bắt được B1 và N6, cùng các test biên quan trọng (N9) | `WebSpike.Tests/*.cs` |
| j. Logic khác, luồng UI, tài nguyên | Mọi lời gọi WebView2 đều trên UI thread; chỉ phần đo Win32 chạy trong `Task.Run`: đúng. `ShutdownMode=OnExplicitShutdown` nên mã thoát selftest không bị ghi đè thành 0. Lỗi vặt: thông báo từ cửa sổ con không được đếm và đi qua toast mặc định (V7); cửa sổ con khởi tạo lỗi bị bỏ trống (V8) | `App.xaml:4`, `WebHostManager.cs:495-543,617-648,708-783` |

## Danh sách lỗi

### Chặn

**B1. `ext=` trong log làm lộ một phần tên file tải về.** `DownloadPath.cs:122-135` (`SplitName`), `:96-97`, `:105-119` (`SafeExtension`); nơi ghi log: `WebHostManager.cs:581-582`.
- Mô tả: "đuôi" được hiểu là **mọi thứ sau dấu chấm cuối cùng**, tối đa 16 ký tự kể cả khoảng trắng. Sau đó `SafeExtension` giữ lại các ký tự `[a-z0-9]` và ghi `DOWNLOAD start ext=…`. Tên file có dấu chấm ở giữa mà không có đuôi thật sẽ bị lộ phần sau dấu chấm.
- Tái hiện (lần theo mã từng bước): tên gợi ý `Bien ban hop Mr. Nguyen Van A` → `SanitizeFileName` giữ nguyên → `SplitName` cho `ext=". Nguyen Van A"` (14 ký tự, dưới ngưỡng 16) → `SafeExtension` cho `.nguyenvana` → log ghi `DOWNLOAD start ext=.nguyenvana`. Tương tự: `Hop dong v1.final ky` cho `.finalky`, `scan.SECRET7f3a` cho `.secret7f3a`. Selftest không bắt được vì tên test là `report-SECRET-7f3a.txt` (đuôi thật `.txt`).
- Chưa chắc: với một số kiểu MIME, Chromium có thể tự nối thêm đuôi chuẩn (ví dụ `.pdf`) vào tên gợi ý, khi đó lỗi không xảy ra. Với `application/octet-stream` hoặc file không có đuôi thì rò.
- Đề xuất: chỉ coi là đuôi khi phần sau dấu chấm khớp `^[A-Za-z0-9]{1,8}$` (không khoảng trắng, không ký tự khác). Nếu không khớp thì log `ext=none` hoặc `ext=other`. Tốt hơn nữa là dùng danh sách trắng đuôi phổ biến, ngoài danh sách thì ghi `ext=other`. Thêm test `SafeExtension("a b.Nguyen Van A") == "none"` và một ca selftest với tên `report.SECRET7f3a`.

### Nên sửa

**N1. `SafeLog` nhận chuỗi tùy ý, `SanitizeToken` chỉ lọc ký tự chứ không chặn nội dung.** `SafeLog.cs:36-110,147-161`; `SafeLog.cs:54` ghi `badge.Shape` thô; `TitleBadge.cs:7` (`TitleBadgeResult` là record public, ai cũng tạo được với Shape bất kỳ).
- Lập luận: chuỗi ASCII như `SECRET-7f3a` đi qua `SanitizeToken` vẫn nguyên vẹn. Chỉ cần một lời gọi sai trong tương lai (ví dụ `LogAccountState(id, "x", core.DocumentTitle)`) là rò. Hiện **chưa có** lời gọi nào rò (trừ B1).
- Đề xuất: tham số chỉ nhận kiểu đã làm sạch (enum cho action/decision/state; kiểu `SafeHost` và `SafeExt` chỉ tạo được qua `HostOnly`/`DownloadPath`). `LogTitle` nên kiểm lại shape (chỉ cho phép `a`, `9` và ký tự không phải chữ/số) hoặc tự gọi `TitleBadge`.

**N2. Chưa xử lý `LaunchingExternalUriScheme`.** Sự kiện này vắng mặt trong `HookCoreEvents` (`WebHostManager.cs:491-673`, grep 0 kết quả).
- Lập luận: Teams Web hay đẩy link `msteams:` ("Mở bằng ứng dụng"); Zalo/Telegram có `zalo:`, `tg:`. WebView2 mặc định hiện hộp thoại hỏi; người test bấm "Mở" là khởi chạy app nhắn tin desktop thật, trái tinh thần §7 và ràng buộc "không khởi chạy app nhắn tin".
- Đề xuất: `core.LaunchingExternalUriScheme += (_, e) => { e.Cancel = true; log("EXTURI scheme=<scheme đã làm sạch>"); }`.

**N3. Popup `about:blank` hoặc URI rỗng vượt được danh sách host cho phép.** `NewWindowPolicy.cs:56-63`: `about:` → `ChildWindow` **kể cả khi không do người dùng bấm**; URI rỗng mà do người dùng bấm cũng thành `ChildWindow`. `WebHostManager.cs:617-640`: cửa sổ con không có `NavigationStarting`.
- Tái hiện: trang gọi `w = window.open('about:blank'); w.location = 'https://bat-ky.example/'`, trang lạ được nạp trong cửa sổ con dùng profile/cookie của TK, trái spec "host khác → trình duyệt mặc định". MultiDepLao xử lý đúng ca này bằng khung ẩn bắt điều hướng http(s) đầu tiên (`WebAccountHost.cs:192-225`).
- Đề xuất: gắn `NavigationStarting` cho cửa sổ con. Điều hướng tới host không thuộc danh sách thì `Cancel`; nếu do người dùng bấm thì mở bằng trình duyệt ngoài. Popup `about:` không do người dùng bấm thì `Block`.

**N4. Tên trùng có TOCTOU, có thể ghi đè.** `DownloadPath.cs:50-57`, `WebHostManager.cs:573-579`.
- Lập luận: chỉ kiểm `File.Exists` tại thời điểm `DownloadStarting`. Chromium ghi vào tệp tạm `.crdownload` và chỉ đổi sang tên đích khi tải xong, nên 2 lượt tải cùng tên chạy đồng thời đều nhận cùng `safePath`. Chưa chắc Chromium sẽ tự đổi tên hay ghi đè khi `ResultFilePath` bị đặt cứng.
- Đề xuất: giữ `HashSet` các tên đã đặt chỗ theo TK trong phiên, hoặc tạo file giữ chỗ bằng `FileMode.CreateNew`.

**N5. `in_account_dir` tính theo đường dẫn dự định chứ không theo đường dẫn thực tế.** `WebHostManager.cs:589-597` dùng biến `safePath`, không dùng `op.ResultFilePath`.
- Đề xuất: khi `Completed`, đọc `op.ResultFilePath` rồi mới tính `IsUnder` và đo bytes.

**N6. Tên thiết bị có nhiều chấm chưa bị chặn.** `DownloadPath.cs:15-20,89-92`.
- Lập luận: `SplitName` cắt ở dấu chấm **cuối**, nên `nul.tar.gz` có stem `nul.tar`, không khớp danh sách. Tài liệu Windows ghi `NUL.tar.gz` tương đương `NUL`. Danh sách cũng thiếu `COM¹²³`, `LPT¹²³`, `CONIN$`, `CONOUT$`. File không ra ngoài thư mục TK, nhưng dữ liệu tải về có thể mất hoặc gây lỗi. Chưa chắc hành vi trên Windows 11 (đã nới quy tắc này).
- Đề xuất: so khớp phần trước dấu chấm **đầu tiên** (sau Trim) với danh sách mở rộng.

**N7. Selftest dùng lại nguyên gốc `OMNIDOCK_SPIKE_ROOT` nếu biến đã đặt.** `App.xaml.cs:42-45`; các check dễ dương tính giả: `SelftestRunner.cs:160-164,181-192`.
- Lập luận: log được ghi nối, `log_events` dùng `Contains("TITLE count=3")`, nên có thể đạt nhờ dòng của lần chạy trước. `localStorage` của test-1 từ lần trước cũng làm check `val1` đạt dù lần này `setItem` thất bại. Báo cáo của người viết cho thấy họ có đặt biến này.
- Đề xuất: luôn tạo thư mục con `selftest-<guid>` dưới gốc, hoặc từ chối chạy nếu gốc không rỗng. Chỉ đọc phần log ghi sau mốc bắt đầu.

**N8. Race Tắt→Bật khi đang khởi động.** `WebHostManager.cs:311-316,353-357,377-384,387-399`; `MainWindow.xaml.cs:75-76` (nút Tắt bật được khi đang Starting; sau khi Tắt, nút Bật lại bật được ngay).
- Lập luận: lần `StartAsync` thứ 2 đặt `s.Closed=false`. Lần 1 chạy tiếp sau `await` với view đã dispose, nên sẽ ném lỗi. Khi đó `catch` thấy `s.Closed==false` và đặt `Failed`, đè lên trạng thái của lần 2; hoặc sự kiện bị gắn trên view sai.
- Đề xuất: dùng bộ đếm thế hệ (generation) theo phiên, kiểm `ReferenceEquals(s.View, view)` sau mỗi `await`.

**N9. Thiếu test quan trọng.** `WebSpike.Tests/*`:
- `SafeExtension` với tên có dấu chấm ở giữa (B1).
- `nul.tar.gz`, `COM¹` (N6); ADS `a.txt:stream`; tên dài trên 80 ký tự.
- Shape với emoji, `²`, U+2028, U+202E, cặp surrogate ở vị trí 40.
- `NewWindowPolicy` với `about:blank` không do người dùng bấm.
- `App.ParseMode`; các phương thức `SafeLog` khác.
- Một test khẳng định không phương thức `SafeLog` nào đưa được `SECRET` vào log (hiện chỉ kiểm qua `LogTitle`).
- Test "shape không chứa chữ" chỉ kiểm `Rune.IsLetter`, không kiểm ký tự số và ký hiệu.

### Vặt

| # | Tệp:dòng | Mô tả, đề xuất |
|---|---|---|
| V1 | `WebHostManager.cs:546-570` | Notifications/Mic/Camera và ScreenCapture được cấp cho **mọi origin** (kể cả trang lạ trong cửa sổ con). Đúng chữ của spec, nhưng MultiDepLao chỉ cấp cho miền nội bộ (`WebAccountHost.cs:233`). Nên giới hạn theo `NewWindowPolicy.IsHostInList` |
| V2 | `TitleBadge.cs:126-132` | Ký tự No/Nl (`²`, `①`), emoji, Cf (RLO, ZWJ), C1 (U+0085), U+2028/2029 khi không nằm giữa chữ đi thẳng vào log. Không lộ chữ cái, nhưng lộ emoji; RLO đảo hiển thị dòng log; U+2028 bị một số trình xem coi là xuống dòng. Nên đổi No/Nl thành `9`, bỏ Cf/C1/Zl/Zp. Đổi emoji thành `*` hay giữ nguyên cần trưởng phòng quyết |
| V3 | `TitleBadge.cs:88,137` | Cắt 40 theo đơn vị UTF-16, có thể cắt đôi cặp surrogate (emoji) thành ký tự lỗi trong log. Nên cắt theo rune |
| V4 | `TitleBadge.cs:22-28` | Nhận cả `[N]` ở cuối và ngoặc lệch `(3]`, `[3)`; spec chỉ có `(N)`/`[N]` ở đầu và `(N)` ở cuối |
| V5 | `SelftestRunner.cs:210` | Ghi `ex.Message` vào `logs\selftest.txt` (chỉ trong selftest, dữ liệu test), không qua kiểm bí mật. Nên chỉ ghi tên kiểu + HRESULT |
| V6 | `ProcessMemory.cs:67-99` | Lấy hậu duệ theo PPID mà không kiểm thời điểm tạo, nên PID tái dùng có thể làm cộng nhầm tiến trình mồ côi ngoài cây. Nên kiểm thời điểm tạo của con > của cha (`GetProcessTimes`). Chỉ là sai số đo |
| V7 | `WebHostManager.cs:495-543` | Cửa sổ con không gắn `NotificationReceived`, nên thông báo đi qua toast mặc định của WebView2 (OS hiện tiêu đề/nội dung) và không được đếm. Không rò vào log |
| V8 | `WebHostManager.cs:620-644` | `EnsureCoreWebView2Async` của cửa sổ con lỗi thì cửa sổ trống vẫn mở. Nên đóng popup trong `catch` |
| V9 | `WebHostManager.cs:290-295` | Bỏ tick "Tự giảm RAM khi ẩn" không trả các TK về `Normal`, dễ làm lệch số đo RAM khi test tay |
| V10 | `App.xaml.cs:45` | Thư mục selftest trong `%TEMP%` không bao giờ được dọn, mỗi lần chạy để lại 2 UDF |
| V11 | `WebHostManager.cs:264-273` | Selftest không tắt kiểm tra danh tiếng tải về (`IsReputationCheckingRequired`). Chưa chắc lượt tải blob có gọi SmartScreen qua mạng không |
| V12 | `DownloadPath.cs:73-80` | Không lọc ký tự định hướng (U+202E…) trong tên file, ví dụ `doc‮txt.exe` hiện như `.txt` trong Explorer khi bấm "Mở thư mục tải về" |

## Điều chưa chắc / cần test tay
- Hành vi Chromium khi `ResultFilePath` trùng tên (N4) và khi tự nối đuôi theo MIME (B1).
- Chế độ profile: Tắt TK cuối cùng rồi Bật lại có tái dùng được environment cũ không (`_sharedEnvTask` chỉ bị xóa khi `ProcessFailed`). Chế độ udf: Tắt rồi Bật nhanh cùng UDF khi browser cũ chưa thoát hẳn.
- Thanh tải mặc định (chế độ thường giữ `Handled=false`) có cho người dùng "Lưu thành…" ra ngoài thư mục TK không. Theo hiểu biết của mình thì không, nhưng chưa kiểm.
- `NUL.tar.gz` trên Windows 11 (N6).
