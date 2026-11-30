# Checklist test tay Giai đoạn 0 — OmniDock Spike (S0-C)

> **CẢNH BÁO BẢO MẬT (ĐỌC TRƯỚC KHI LÀM):**
> **KHÔNG** dán nội dung tin nhắn, tên người, số điện thoại hay ảnh chụp màn hình có nội dung chat vào báo cáo. Chỉ ghi `OK` / `Lỗi` / `Không thử` / `Không hỗ trợ` và mô tả hiện tượng.

---

## Chuẩn bị
- [ ] Chuẩn bị TK TEST (không dùng TK chính): Zalo ×2, Facebook ×2, Teams ×2 (TK cá nhân được; thêm 1 TK cơ quan nếu muốn thử Conditional Access), Telegram ×2, WhatsApp ×2; chuẩn bị điện thoại để quét QR.
- [ ] **Cảnh báo Zalo:** Zalo Web/PC đăng nhập mới có thể đá phiên máy tính cũ — TK test Zalo **KHÔNG** được là TK đang đăng nhập trên Zalo PC thật.
- [ ] **Lưu ý Messenger:** Lần đầu đăng nhập có thể hỏi mã PIN Secure Storage (E2EE).
- [ ] **Lưu ý Teams:** TK cá nhân có thể tự chuyển từ `teams.microsoft.com/v2/` sang `teams.live.com`.
- [ ] **An toàn app thật:** KHÔNG đóng Zalo/Teams thật đang chạy trên máy, trừ khi bước đó ghi rõ và bạn tự quyết định.
- [ ] Mở thư mục log `%LOCALAPPDATA%\OmniDock-Spike\logs` (`Win + R` → dán đường dẫn → Enter, hoặc bấm `Mở thư mục log` trong WebSpike *(tên nút có thể khác)*) để đối chiếu `web-spike.log`, `native-spike.log`, `web-mem.csv`, `native-mem.csv`.

---

## Phần A — WebSpike chế độ udf (`WebSpike.exe --mode udf`)

### A1. Zalo Web (`zalo-1`, `zalo-2` — `https://chat.zalo.me/`)
- [ ] Chọn `zalo-1`, bấm `Bật` *(tên nút có thể khác)* và đăng nhập bằng TK test 1 (QR/mật khẩu).
- [ ] Chọn `zalo-2`, bấm `Bật` và đăng nhập bằng TK test 2 khác.
- [ ] Chuyển qua lại `zalo-1` ↔ `zalo-2`: xác nhận hai TK hiển thị đúng phiên của mình, không lẫn nhau.
- [ ] Kiểm tra đá phiên: thử đăng nhập lại `zalo-1` trên một phiên Web/PC khác (nếu tiện) và ghi nhận có đá phiên cũ không.
- [ ] Để `zalo-1` ở trạng thái ẩn (đang chọn TK khác), dùng `zalo-2` nhắn cho `zalo-1`: kiểm tra badge ở cột trái và log `TITLE count=` / `FAVICON` / `NOTIFY` trong `web-spike.log`.
- [ ] Gửi 1 file từ `zalo-1`, tải file đó ở `zalo-2`: bấm `Mở thư mục tải về` *(tên nút có thể khác)*, xác nhận file nằm trong `downloads\zalo-2\` và log có `DOWNLOAD done ... in_account_dir=true`.
- [ ] Thử gọi thoại, gọi video (giữa 2 TK hoặc với điện thoại) và chia sẻ màn hình (nếu có): kiểm tra `PERMISSION` / `SCREENCAP` trong log.
- [ ] Chọn `zalo-1`, bấm `Ngủ` *(tên nút có thể khác)*, dùng `zalo-2` nhắn cho `zalo-1`, rồi bấm `Thức`: kiểm tra tin đến lúc ngủ có hiện sau khi thức không.
- [ ] Bật `Bộ nhớ thấp` *(tên nút có thể khác)* cho `zalo-1` khi ẩn, gửi tin từ `zalo-2`: kiểm tra còn nhận thông báo không.
- [ ] Bấm `Tắt` *(tên nút có thể khác)* `zalo-1`: xác nhận `zalo-2` vẫn chạy bình thường.
- [ ] Đóng WebSpike, mở lại và bật `zalo-1`, `zalo-2`: xác nhận cả 2 TK còn đăng nhập.
- [ ] Bấm `Đo RAM` *(tên nút có thể khác)*: ghi nhận RAM (MB) ở cột trái / `web-mem.csv`.

### A2. Facebook Messenger (`messenger-1`, `messenger-2` — `https://www.facebook.com/messages/`)
- [ ] Chọn `messenger-1`, bấm `Bật` và đăng nhập TK test 1; ghi nhận có bị Meta chặn/checkpoint hay hỏi PIN Secure Storage không.
- [ ] Chọn `messenger-2`, bấm `Bật` và đăng nhập TK test 2 khác.
- [ ] Chuyển qua lại `messenger-1` ↔ `messenger-2`: xác nhận hai TK cô lập, không lẫn phiên.
- [ ] Để `messenger-1` ẩn, dùng `messenger-2` nhắn cho `messenger-1`: kiểm tra badge cột trái và log `TITLE count=` / `shape=` / `NOTIFY`.
- [ ] Gửi 1 file từ `messenger-1`, tải ở `messenger-2`: xác nhận file nằm đúng `downloads\messenger-2\`.
- [ ] Thử gọi thoại, gọi video và chia sẻ màn hình (nếu có): kiểm tra `PERMISSION` / `SCREENCAP` trong log.
- [ ] Thử `Ngủ` → nhắn tin → `Thức` với `messenger-1`: kiểm tra tin nhắn có hiện sau khi thức không.
- [ ] Thử `Bộ nhớ thấp` với `messenger-1` khi ẩn.
- [ ] Bấm `Tắt` `messenger-1`: xác nhận `messenger-2` vẫn chạy bình thường.
- [ ] Đóng WebSpike, mở lại và bật cả 2 TK: xác nhận còn đăng nhập (không đòi lại phiên mới).
- [ ] Bấm `Đo RAM`: ghi nhận RAM (MB) mỗi TK.

### A3. Microsoft Teams (`teams-1`, `teams-2` — `https://teams.microsoft.com/v2/`)
- [ ] Chọn `teams-1`, bấm `Bật` và đăng nhập TK test 1: xác nhận KHÔNG tự dính tài khoản Windows đang đăng nhập máy (SSO).
- [ ] Chọn `teams-2`, bấm `Bật` và đăng nhập TK test 2 khác: xác nhận hai TK cô lập, không lẫn nhau.
- [ ] Để `teams-1` ẩn, dùng `teams-2` nhắn cho `teams-1`: kiểm tra badge cột trái và log `TITLE count=` / `NOTIFY`.
- [ ] Gửi 1 file từ `teams-1`, tải ở `teams-2`: xác nhận file nằm đúng `downloads\teams-2\`.
- [ ] Thử gọi thoại, gọi video và chia sẻ màn hình (nếu có): kiểm tra `PERMISSION` / `SCREENCAP` trong log.
- [ ] Thử `Ngủ` → nhắn tin → `Thức` và thử `Bộ nhớ thấp` với `teams-1`.
- [ ] Bấm `Tắt` `teams-1`: xác nhận `teams-2` vẫn chạy; đóng và mở lại app: xác nhận cả 2 TK còn đăng nhập.
- [ ] Bấm `Đo RAM`: ghi nhận RAM (MB) mỗi TK.

### A4. Telegram Web (`telegram-1` = Web K `/k/`, `telegram-2` = Web A `/a/`)
- [ ] Chọn `telegram-1` (Web K), bấm `Bật` và đăng nhập TK test 1.
- [ ] Chọn `telegram-2` (Web A), bấm `Bật` và đăng nhập TK test 2 khác; chuyển qua lại xác nhận không lẫn nhau.
- [ ] Để `telegram-1` ẩn, dùng `telegram-2` nhắn cho `telegram-1`, rồi làm ngược lại (`telegram-2` ẩn, `telegram-1` nhắn): kiểm tra badge và log `TITLE count=` / `shape=` / `NOTIFY` cho cả Web K và Web A.
- [ ] Gửi 1 file từ `telegram-1`, tải ở `telegram-2`: xác nhận file nằm đúng `downloads\telegram-2\`.
- [ ] Thử gọi thoại, gọi video, chia sẻ màn hình (nếu có) trên cả Web K (`telegram-1`) và Web A (`telegram-2`): kiểm tra `PERMISSION` / `SCREENCAP`.
- [ ] Thử `Ngủ` → nhắn tin → `Thức` và thử `Bộ nhớ thấp` với `telegram-1`.
- [ ] Bấm `Tắt` `telegram-1`: xác nhận `telegram-2` vẫn chạy; đóng và mở lại app: xác nhận cả 2 TK còn đăng nhập.
- [ ] Bấm `Đo RAM`: ghi nhận RAM (MB) cho Web K và Web A.

### A5. WhatsApp Web (`whatsapp-1`, `whatsapp-2` — `https://web.whatsapp.com/`)
- [ ] Chọn `whatsapp-1`, bấm `Bật` và quét QR bằng TK test 1; chọn `whatsapp-2`, bấm `Bật` và quét QR bằng TK test 2.
- [ ] Chuyển qua lại `whatsapp-1` ↔ `whatsapp-2`: xác nhận hai TK cô lập, không lẫn nhau.
- [ ] Để `whatsapp-1` ẩn, dùng `whatsapp-2` nhắn cho `whatsapp-1`: kiểm tra badge cột trái và log `TITLE count=` / `NOTIFY`.
- [ ] Gửi 1 file từ `whatsapp-1`, tải ở `whatsapp-2`: xác nhận file nằm đúng `downloads\whatsapp-2\`.
- [ ] Thử gọi thoại, gọi video, chia sẻ màn hình (nếu nền tảng web hỗ trợ): ghi nhận `OK` hoặc `Không hỗ trợ`.
- [ ] Thử `Ngủ` → nhắn tin → `Thức` và thử `Bộ nhớ thấp` với `whatsapp-1`.
- [ ] Bấm `Tắt` `whatsapp-1`: xác nhận `whatsapp-2` vẫn chạy; đóng và mở lại app: xác nhận cả 2 TK còn đăng nhập.
- [ ] Bấm `Đo RAM`: ghi nhận RAM (MB) mỗi TK.

---

## Phần B — WebSpike chế độ profile (`WebSpike.exe --mode profile`)
- [ ] Đóng WebSpike cũ, chạy `WebSpike.exe --mode profile`.
- [ ] Bật và đăng nhập 2 TK của 2 nền tảng bất kỳ (ví dụ `messenger-1`, `teams-1`) và 2 TK cùng nền tảng (`zalo-1`, `zalo-2`).
- [ ] Chuyển qua lại kiểm tra cô lập: các TK cùng nền tảng không bị lẫn phiên hay dính cookie.
- [ ] Đóng app, mở lại ở `--mode profile`: xác nhận cả 4 TK còn đăng nhập.
- [ ] Bấm `Đo RAM`: so sánh tổng RAM và RAM/TK (MB) với chế độ `udf` ở Phần A.

---

## Phần C — NativeSpike (`NativeSpike.exe`)

### C1. Zalo PC (`zalopc-1`, `zalopc-2`)
- [ ] Chọn `zalopc-1`, bấm `Bật` *(tên nút có thể khác)* và quét QR bằng TK test 1 (KHÔNG dùng TK đang chạy trên Zalo PC thật).
- [ ] Chọn `zalopc-2`, bấm `Bật` và quét QR bằng TK test 2; chuyển qua lại xác nhận hai TK cô lập.
- [ ] Kiểm tra gắn cửa sổ: cửa sổ Zalo PC dán đúng vùng phải; di chuyển, đổi kích thước, thu nhỏ, phóng to cửa sổ chính NativeSpike (và kéo sang màn hình khác nếu có) — cửa sổ dán có bám theo đúng không.
- [ ] Bấm vào ô nhập liệu trong cửa sổ đã dán và gõ tiếng Việt (Unikey hoặc bộ gõ Windows, Telex: `"Tiếng Việt có dấu"`): xác nhận chữ ra đúng dấu và con trỏ không bị mất (`FOCUS` trong `native-spike.log`).
- [ ] Bấm `Tháo` rồi `Gắn` *(tên nút có thể khác)*: xác nhận hoạt động đúng và log có `GLUE`.
- [ ] Gửi/nhận 1 file giữa 2 TK: kiểm tra file nhận về nằm ở đâu (thường dưới `native\zalo\<acc>\`) — chỉ ghi đường dẫn thư mục thực tế, KHÔNG ghi tên file.
- [ ] Để `zalopc-1` ẩn, nhắn tin tới `zalopc-1`: kiểm tra dòng `TITLE` / `FLASH` trong `native-spike.log`.
- [ ] Thử gọi thoại/video: ghi nhận hiện tượng (Zalo PC chỉ 1 TK giữ quyền gọi; Zalo thật đang chạy có thể đang giữ — KHÔNG bắt buộc đóng Zalo thật).
- [ ] Bấm `Đóng êm` *(tên nút có thể khác)* `zalopc-1`: xác nhận `zalopc-2` không ảnh hưởng và Zalo PC thật không ảnh hưởng.
- [ ] Đóng NativeSpike, mở lại và bấm `Bật` `zalopc-1`, `zalopc-2`: xác nhận còn đăng nhập; bấm `Đo RAM` ghi nhận MB mỗi TK (`MEM` / `native-mem.csv`).

### C2. Telegram Desktop (`tgdesk-1`, `tgdesk-2`)
- [ ] Chọn `tgdesk-1`, bấm `Bật` và quét QR bằng TK test 1; chọn `tgdesk-2`, bấm `Bật` và quét QR bằng TK test 2.
- [ ] Kiểm tra dán cửa sổ vùng phải khi di chuyển, đổi kích thước, thu nhỏ, phóng to, kéo sang màn hình khác (nếu có).
- [ ] Bấm vào cửa sổ Qt đã dán và gõ tiếng Việt Telex (`"Tiếng Việt có dấu"`): xác nhận chữ đúng dấu, con trỏ không mất (`FOCUS` trong log).
- [ ] Bấm `Tháo` rồi `Gắn`: xác nhận hoạt động đúng (`GLUE` trong log).
- [ ] Gửi/nhận 1 file: ghi lại đường dẫn thư mục thực tế chứa file tải về (dưới `native\telegram\<acc>\` hoặc thư mục Downloads; chỉ ghi thư mục, KHÔNG ghi tên file).
- [ ] Để `tgdesk-1` ẩn, nhắn tin tới `tgdesk-1`: kiểm tra badge / `TITLE` / `FLASH` trong `native-spike.log`.
- [ ] Thử gọi thoại, gọi video và chia sẻ màn hình (nếu có).
- [ ] Bấm `Đóng êm` `tgdesk-1`: xác nhận `tgdesk-2` không ảnh hưởng; đóng app, mở lại → cả 2 TK còn đăng nhập; bấm `Đo RAM` ghi nhận MB mỗi TK.

---

## Phần D — Mẫu báo cáo để điền
Điền giá trị: `OK` / `Lỗi` / `Không thử` / `Không hỗ trợ`.

| Nền tảng | Chế độ | 2 TK đồng thời | Cô lập | Hiển thị/gắn | Badge | Thông báo | Gửi file | Tải file đúng thư mục | Gọi thoại | Gọi video | Chia sẻ màn hình | Còn đăng nhập sau khởi động lại | Tắt 1 TK không ảnh hưởng TK khác | RAM/TK (MB) | Ghi chú |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Zalo/Web-udf | udf | | | | | | | | | | | | | | |
| Zalo/Web-profile | profile | | | | | | | | | | | | | | |
| Zalo/PC | native | | | | | | | | | | | | | | |
| Messenger/Web | udf | | | | | | | | | | | | | | |
| Teams/Web | udf | | | | | | | | | | | | | | |
| Telegram/Web-K | udf | | | | | | | | | | | | | | |
| Telegram/Web-A | udf | | | | | | | | | | | | | | |
| Telegram/Desktop | native | | | | | | | | | | | | | | |
| WhatsApp/Web | udf | | | | | | | | | | | | | | |

### Lỗi gặp phải
- Bước: ... | Hiện tượng: ... | Mã lỗi / dòng log (nếu có): ...

### Gửi kèm
- Thư mục `%LOCALAPPDATA%\OmniDock-Spike\logs` (chỉ chứa log đã làm sạch, không có nội dung tin nhắn).

> **NHẮC LẠI TRƯỚC KHI GỬI:**
> **KHÔNG** dán nội dung tin nhắn, tên người, số điện thoại hay ảnh chụp màn hình có nội dung chat vào báo cáo. Chỉ gửi bảng trên, mô tả hiện tượng lỗi và thư mục `logs`.
