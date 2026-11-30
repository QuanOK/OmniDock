# Ma trận provider OmniDock (sau Giai đoạn 0, 2026-11-30)

Nguồn: `docs/SPIKE.md` §4 (test tay + log đã làm sạch). ✔ đã kiểm thật · ◐ kiểm một phần · ✘ lỗi/không hỗ trợ · ? chưa thử.

| Tính năng | ZaloWeb | MessengerWeb | TeamsWeb | TelegramWeb | WhatsAppWeb | ZaloNative | TelegramNative |
|---|---|---|---|---|---|---|---|
| Cô lập TK | ✔ UDF | ✔ UDF | ✔ UDF, không dính SSO Windows | ✔ UDF | ✔ UDF | ✔ hồ sơ giả (biến môi trường) | ✔ `-workdir` |
| 2 TK khác nhau cùng lúc | ✔ | ◐ (1 TK test) | ◐ | ◐ | ◐ | ✔ | ◐ |
| Hiển thị | WebView2 | WebView2 | WebView2 | WebView2 | WebView2 | dán (owner + SetWindowPos) | dán |
| Nguồn badge (số) | favicon `data:` | tiêu đề `(N) …` | tiêu đề `(N) …` | tiêu đề `N Telegram` / `N,NNN Telegram` | tiêu đề `(N) WhatsApp` | không có số (tiêu đề nhấp nháy) | tiêu đề `Telegram (N)` |
| Tín hiệu "Có tin mới" | favicon tăng | badge tăng | badge tăng | badge tăng | badge tăng | tiêu đề nhấp nháy | badge tăng |
| Notification API của trang | ✘ (0 sự kiện) | ✘ | ✘ | ✘ | ✘ | – | – |
| Tải file đúng thư mục TK | ✔ | ? | ✔ | ✔ | ? | ✘ (Downloads thật) | ? |
| Gọi thoại/ghi âm | ? | ? | ✔ (cần cấp quyền host `teams.cloud.microsoft`) | ✔ ghi âm | ✔ ghi âm | ✔ gọi (1 instance giữ quyền gọi) | ✔ ghi âm |
| Chia sẻ màn hình | ? | ? | ? | ? | ? | ? | ? |
| Còn đăng nhập sau mở lại | ✔ | ✔ | ✔ | ✔ | ✔ | ? | ? |
| Gõ tiếng Việt (Unikey) | ? | ? | ? | ? | ? | ✘ khi dán (đang điều tra) | ✘ khi dán (đang điều tra) |
| RAM private/TK | 560–900 MB | 385–900 MB | 830–1215 MB | 650–920 MB | 570–970 MB | 880–1025 MB | 440–490 MB |
| Tác dụng phụ | – | – | – | – | – | ghi đè HKCU `zalo:` | ghi đè HKCU `tg:`, `tonsite:` |

Việc phải làm khi viết provider thật:
- TeamsWeb: thêm `cloud.microsoft` vào danh sách host cấp quyền micro/camera/màn hình.
- TelegramWeb: bộ phân tích tiêu đề nhận `N Telegram` và số có dấu phẩy nghìn.
- Mọi Web: "Có tin mới" suy từ badge tăng (không dựa Notification API); host ngoài nền tảng ghi log là `other`.
- Native: chụp/khôi phục protocol HKCU khi người dùng cho phép; đóng êm khi thoát app; gắn lại theo od.pid.
- Chưa đo chế độ profile (một UDF, nhiều profile) → đo ở đầu GĐ2 trước khi chốt mặc định.
