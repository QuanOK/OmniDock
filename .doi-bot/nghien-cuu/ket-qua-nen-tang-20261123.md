<!-- nghien-cuu | gemini gemini-4-hydrogen-high | xong | 2026-11-23 22:36:56 | 9 phút 52 giây | 218913 token -->
## Kết quả

- **Trạng thái:** XONG
- **Tệp sản phẩm:** [nen-tang.md](file:///D:/Projects/OmniDock/.doi-bot/nghien-cuu/nen-tang.md) (83 dòng, trả lời đủ câu 1–15 kèm URL nguồn và mức xác minh).
- **Tóm tắt các kết luận quan trọng nhất:**
  1. **WebView2:** Mỗi User Data Folder (UDF) cô lập hoàn toàn cookie/cache/storage và tạo một nhóm tiến trình riêng (tăng RAM khi mở nhiều UDF, MS Learn không công bố mức MB cố định). Toàn bộ API cần thiết đều sẵn có (`DocumentTitleChanged`, `FaviconChanged` từ SDK `1.0.1293.44`, `NotificationReceived` từ SDK `1.0.2739.15`, `DownloadStarting`/`ResultFilePath`, `PermissionRequested`, `ScreenCaptureStarting`/`getDisplayMedia` từ SDK `1.0.2903.40`, `TrySuspendAsync` & `MemoryUsageTargetLevel`). `TrySuspendAsync` dừng JS nên không dùng khi cần giữ cuộc gọi WebRTC hoặc nhận thông báo nền.
  2. **Facebook Messenger:** App desktop Windows đã ngừng từ **15/12/2025** và `messenger.com` đã đóng/chuyển hướng về `facebook.com/messages` từ **04/2026** → **chỉ còn phương án Web (WebView2)**. Đăng nhập mới trên web cần mã PIN/khôi phục cho E2EE (Secure Storage); cần UDF bền vững để giảm rủi ro checkpoint/khóa đăng nhập.
  3. **Microsoft Teams:** Teams 2.x desktop dùng WebView2 + React, đóng gói **MSIX**, không có tham số `-workdir` và không hỗ trợ chạy nhiều instance cô lập dữ liệu trên cùng tài khoản Windows → **ưu tiên Web (WebView2)** tại `teams.cloud.microsoft` / `teams.live.com` (cần third-party cookies; lưu ý mất pop-out, gallery tối đa 9 ô và có thể bị Entra ID Conditional Access chặn nếu thiết bị không quản lý).
  4. **Telegram:** Mã nguồn `tdesktop` xác nhận hỗ trợ chính thức `-workdir` và chạy song song nhiều instance (`sandbox.cpp` băm MD5 đường dẫn `cWorkingDir()`); mỗi instance chứa 3 tài khoản miễn phí, tối đa **6** với Premium (`kPremiumMaxAccounts = 6` trong `main_domain.h`). → **Ưu tiên Native (`tdesktop -workdir`)** (hoặc Web `/k`, `/a` nếu muốn đồng nhất kiến trúc WebView2).
  5. **Zalo:** `zalo.vn/dieukhoan` và `help.zalo.me` cấm công cụ bên thứ ba, giả lập, bot và spam; trang `zalo.me/ott/` ghi nhận có gọi thoại/video trên web nhưng một số nguồn thứ cấp cho thấy chia sẻ màn hình/gọi nâng cao ổn định hơn trên Zalo PC, và 1 tài khoản thường chỉ giữ 1 phiên web/PC đồng thời. → **Đề xuất Web (`chat.zalo.me` trong WebView2)** cho đa số nhu cầu nhắn tin, giữ tùy chọn Native (`Zalo PC`) nếu spike cần gọi nhóm/chia sẻ màn hình.
  6. **Mở rộng (Q15):** WhatsApp Web (`web.whatsapp.com`), Discord (`discord.com/app`), Slack (`app.slack.com`) đều có thể chạy cô lập trong WebView2 UDF; bản desktop chỉ có giới hạn built-in (WhatsApp tối đa 2, Discord tối đa 5 trong 1 cửa sổ, Slack hỗ trợ đa workspace).
- **Đã kiểm chứng thế nào:** Đọc trực tiếp tài liệu chính thức trên Microsoft Learn (`concepts/process-model`, `concepts/user-data-folder`, `concepts/performance`, `release-notes/sdk/*`, `microsoftteams/teams-client-web`, `teams-desktop-client-features`, `teams-client-bulk-install`), Microsoft Tech Community, mã nguồn `github.com/telegramdesktop/tdesktop` (`launcher.cpp`, `sandbox.cpp`, `main_domain.h/.cpp`), `morethanwords/tweb`, `Ajaxy/telegram-tt`, TechCrunch (15/12/2025 và 19/02/2026), Meta Newsroom/Developer Blog, `zalo.vn/dieukhoan` và `help.zalo.me`. Toàn bộ link redirect tìm kiếm đã được phân giải thành URL gốc.
- **Vấn đề còn tồn, giả định, mức tự tin:**
  - *Mức tự tin:* Cao cho WebView2, Messenger (tình trạng ngừng app/web & E2EE), Teams (kiến trúc/web vs desktop/CA), Telegram (`tdesktop` mã nguồn). Trung bình cho Zalo Web và hành vi thực tế của Facebook/Teams trên WebView2 do thiếu tài liệu chính thức chi tiết về chuỗi `DocumentTitle`, giới hạn 1 phiên web Zalo, và chưa chạy spike trên máy thật.
  - *Giả định:* `teams.cloud.microsoft` và `facebook.com/messages` hoạt động tương thích với nhân Chromium của WebView2 khi cấu hình đúng UDF bền vững và cookies; cần xác minh trong bước spike.

## Tệp đã tạo

- [nen-tang.md](file:///D:/Projects/OmniDock/.doi-bot/nghien-cuu/nen-tang.md) — Bảng khảo sát đầy đủ 15 câu hỏi, URL nguồn kèm ngày, đề xuất Native/Web cho 4 nền tảng và danh sách 5 đầu việc cần kiểm chứng ở bước spike.

## Chưa chắc / cần trưởng phòng quyết

1. **Zalo (Native vs Web):** Cần chạy spike kiểm chứng trực tiếp `chat.zalo.me` trong WebView2 (gọi thoại/video, chia sẻ màn hình, đá phiên web, định dạng `DocumentTitle`) trước khi chốt hoàn toàn Web hay giữ cả Native (`Zalo PC`).
2. **Facebook Messenger trên WebView2:** Cần thử đăng nhập thật một tài khoản test vào `facebook.com/messages` trong WebView2 (không chỉnh sửa/spoof thô User-Agent trước) để chắc chắn Meta không chặn WebView2 desktop như Android WebView và kiểm tra chuỗi `DocumentTitle` mới sau 04/2026.
3. **Microsoft Teams Web + WAM SSO:** Cần quyết định tắt `AllowSingleSignOnUsingOSPrimaryAccount` trên môi trường WebView2 cho Teams để các profile không tự động kế thừa phiên Windows WAM của nhau, và chốt phương án xử lý khi tenant doanh nghiệp bật Conditional Access chặn trình duyệt không quản lý.
4. **Telegram (Native `-workdir` vs Web `/k` hoặc `/a`):** Cần trưởng phòng quyết định ưu tiên độ ổn định/gọi/tải file của `tdesktop -workdir` (nhúng cửa sổ Win32) hay sự đồng nhất kiến trúc WebView2 (`web.telegram.org/k` hoặc `/a`).
