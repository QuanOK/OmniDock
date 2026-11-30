# Giới hạn đã biết (bản nháp sau Giai đoạn 0, 2026-11-30)

## Chung
- RAM cao: mỗi TK Web 0,4–1,2 GB; 10 TK chế độ UDF ≈ 9 GB. Cần chế độ ngủ/bộ nhớ thấp và giới hạn số TK chạy cùng lúc.
- Thông báo Windows chỉ "Có tin mới" + nền tảng + TK, suy ra từ badge tăng. Các trang không gửi thông báo qua
  Notification API mà WebView2 bắt được, nên không có tên người gửi hay nội dung (đúng chủ ý).
- Điều khoản Zalo cấm công cụ bên thứ ba; dùng app đa tài khoản có rủi ro tài khoản (áp dụng cho mọi app tương tự).

## Web
- Zalo Web: không có số chưa đọc trong tiêu đề, badge lấy từ favicon. Đăng nhập Zalo Web có thể đá phiên Zalo PC cùng TK.
- Teams Web: tenant có Conditional Access có thể chặn; SSO doanh nghiệp ngoài Microsoft (Okta, ADFS) có thể cần thêm host.
- Messenger: phiên mới có thể phải nhập PIN Secure Storage để xem lịch sử.
- Link mở app ngoài (`zalo:`, `tg:`, `msteams:`) bị chặn trong OmniDock.

## Native (Zalo PC, Telegram Desktop)
- Gõ tiếng Việt bằng Unikey khi cửa sổ được dán chưa ra dấu (đang điều tra, xem SPIKE §4).
- Zalo PC: file tải về có thể vào thư mục Downloads thật của Windows; nên đặt thư mục lưu trong cài đặt Zalo của từng TK.
- Zalo PC: chỉ 1 instance giữ quyền gọi; dùng bản sao không có ZaloCap (mất nút chụp màn hình của Zalo).
- Zalo PC: không có số chưa đọc, chỉ biết "có tin mới".
- Zalo PC và Telegram Desktop tự đăng ký lại link `zalo://`, `tg://` về bản OmniDock chạy mỗi lần khởi động.
- Đóng cửa sổ Zalo PC chỉ thu xuống khay; OmniDock phải tắt theo PID đã chốt.
- Telegram Desktop dùng bản portable chính thức riêng, không dùng bản đã cài (tránh đụng dữ liệu thật).
