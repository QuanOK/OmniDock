# Checklist test tay Giai đoạn 0 (S0-E)

Nháp: bot tro-ly (`.doi-bot/tro-ly/checklist-s0.md`); Orchestrator chỉnh theo giao diện thật của hai spike (2026-11-28).

> **BẢO MẬT:** KHÔNG dán nội dung tin nhắn, tên người, số điện thoại, ảnh chụp có nội dung chat vào báo cáo.
> Chỉ ghi `OK` / `Lỗi` / `Không thử` / `Không hỗ trợ` + mô tả hiện tượng. Log trong `logs\` đã được làm sạch.

## 0. Chuẩn bị
- [ ] TK TEST (không dùng TK chính): Zalo ×2, Facebook ×2, Teams ×2, Telegram ×2, WhatsApp ×2; điện thoại để quét QR.
- [ ] Zalo: TK test KHÔNG được đang đăng nhập trên Zalo PC thật. Zalo chỉ giữ 1 phiên máy tính/TK: đăng nhập Web và PC cùng TK sẽ đá nhau (mục C1 kiểm việc này).
- [ ] KHÔNG đóng Zalo/Teams thật. KHÔNG bấm link `zalo:`, `tg:`, `msteams:` trong lúc test (WebSpike chặn; nhưng khi NativeSpike đang chạy, link ngoài app có thể mở nhầm bản spike).
- [ ] Hai app spike (Orchestrator đã build):
  - WebSpike: `D:\Projects\OmniDock\spike\WebSpike\bin\Debug\net10.0-windows\WebSpike.exe`
  - NativeSpike: `D:\Projects\OmniDock\spike\NativeSpike\bin\Debug\net10.0-windows\NativeSpike.exe`
  - Chạy bằng cách mở PowerShell mới (không chạy từ terminal của VS Code), ví dụ: `& "<đường dẫn>" --mode udf`.
- [ ] Dữ liệu + log: `%LOCALAPPDATA%\OmniDock-Spike\` (`logs\web-spike.log`, `native-spike.log`, `web-mem.csv`, `native-mem.csv`).
- [ ] Thứ tự gợi ý nếu ít thời gian: A (Zalo, Messenger, Teams, Telegram) → C1 → C2 → A5 WhatsApp → B.

## A. WebSpike, chế độ udf (`WebSpike.exe --mode udf`)
Cột trái: 10 TK, trạng thái, badge (`T:` số từ tiêu đề, `Z:` favicon Zalo, `N:` số thông báo), MB.
Nút: **Bật, Tắt, Ngủ, Thức, Bộ nhớ thấp, Tải lại, Mở thư mục tải về**; thanh trên: **Bật tất cả, Đo RAM, Mở thư mục log, Tự giảm RAM khi ẩn**.

Làm cho MỖI nền tảng (A1 Zalo `zalo-1/2`, A2 Messenger `messenger-1/2`, A3 Teams `teams-1/2`, A4 Telegram `telegram-1` = Web K /
`telegram-2` = Web A, A5 WhatsApp `whatsapp-1/2`):
- [ ] Chọn TK 1 → **Bật** → đăng nhập TK test 1. Chọn TK 2 → **Bật** → đăng nhập TK test 2.
- [ ] Chuyển qua lại vài lần: mỗi bên vẫn đúng TK của nó, TK ẩn không bị đăng xuất.
- [ ] Đang chọn TK khác, dùng TK 2 (hoặc điện thoại) nhắn cho TK 1 → cột trái TK 1 có badge? Log có `TITLE count=` / `FAVICON` / `NOTIFY`?
- [ ] Có hiện thông báo của trang không (spike chỉ đếm, không hiện toast — ghi `N:` có tăng không).
- [ ] TK 1 gửi 1 file cho TK 2; TK 2 tải file về → **Mở thư mục tải về**: file nằm trong `downloads\<TK 2>\`? Log `DOWNLOAD done … in_account_dir=true`?
- [ ] Gửi file từ máy lên (nút đính kèm của trang) có mở được hộp chọn file và gửi được không.
- [ ] Gọi thoại, gọi video (giữa 2 TK hoặc với điện thoại): có tiếng/hình hai chiều không? Chia sẻ màn hình (nếu có). Log `PERMISSION` / `SCREENCAP`.
- [ ] **Ngủ** TK 1 → nhắn cho TK 1 → **Thức**: tin đến lúc ngủ có hiện sau khi thức? Badge có cập nhật khi đang ngủ không?
- [ ] **Bộ nhớ thấp** cho TK 1 khi đang ẩn → nhắn cho TK 1: còn nhận badge/thông báo không? **Đo RAM** trước/sau.
- [ ] **Tắt** TK 1: TK 2 vẫn chạy bình thường. **Bật** lại TK 1: còn đăng nhập.
- [ ] Đóng WebSpike, mở lại `--mode udf`, **Bật** cả 2 TK: còn đăng nhập (không phải quét QR lại)?
- [ ] Để yên 2 phút → **Đo RAM** → ghi MB mỗi TK.

Ghi riêng theo nền tảng:
- [ ] A1 Zalo Web: gọi thoại/video trên web có dùng được không.
- [ ] A2 Messenger: có bị checkpoint/chặn đăng nhập trong WebView2 không; có hỏi PIN Secure Storage không; tiêu đề có số không.
- [ ] A3 Teams: lúc đăng nhập KHÔNG tự dính TK Windows của máy (SSO)? TK cá nhân có chuyển sang `teams.live.com` không? Popup đăng nhập có mở được không (nếu bị đẩy ra trình duyệt ngoài, ghi lại; có thể thêm host vào `extraAuthHosts` trong `web-accounts.json`).
- [ ] A4 Telegram: so Web K và Web A: badge, gọi, file.
- [ ] A5 WhatsApp: gọi trên web có hỗ trợ không.

## B. WebSpike, chế độ profile (`WebSpike.exe --mode profile`)
Dữ liệu chế độ profile TÁCH RIÊNG chế độ udf → phải đăng nhập lại.
- [ ] Đóng WebSpike udf. Chạy `--mode profile`. Đăng nhập `zalo-1`, `zalo-2` và 2 TK nền tảng khác (ví dụ `messenger-1`, `teams-1`).
- [ ] Cô lập: 2 TK Zalo không lẫn nhau; các nền tảng không lẫn cookie.
- [ ] **Tắt** 1 TK: các TK khác không ảnh hưởng (chế độ này dùng chung tiến trình trình duyệt).
- [ ] Đóng, mở lại `--mode profile`: cả 4 TK còn đăng nhập. Để yên 2 phút → **Đo RAM**: so với chế độ udf.

## C. NativeSpike (`NativeSpike.exe`)
Nút: **Bật, Đóng êm, Ép tắt, Gắn / Tháo, Mở thư mục TK, Đo RAM TK, Đo RAM, Mở thư mục log**.
Zalo PC khi **Đóng êm** thường thu xuống khay thay vì thoát → dùng **Ép tắt** (chỉ tắt đúng tiến trình spike đã chạy).
Orchestrator chụp và khôi phục registry `zalo:`/`tg:` trước/sau lượt test này (bạn đã cho phép trong GĐ0) — báo tôi khi xong.

### C1. Zalo PC (`zalopc-1`, `zalopc-2`)
- [ ] Chọn `zalopc-1` → **Bật** → quét QR TK test 1. Chọn `zalopc-2` → **Bật** → quét QR TK test 2.
- [ ] Cửa sổ Zalo nằm đúng vùng phải; di chuyển, đổi kích thước, thu nhỏ, phóng to cửa sổ chính (kéo sang màn hình 2 nếu có): Zalo bám theo đúng? Có cửa sổ Zalo thừa trên taskbar/Alt+Tab không?
- [ ] Bấm vào ô nhập tin của Zalo, gõ tiếng Việt Telex (Unikey hoặc bộ gõ Windows) "Tiếng Việt có dấu": chữ đúng? Con trỏ có mất không? Log `FOCUS fg=account main=true`?
- [ ] **Gắn / Tháo** hai lần: cửa sổ tháo ra thành cửa sổ thường rồi gắn lại đúng chỗ.
- [ ] Đang chọn TK khác, nhắn cho `zalopc-1` → log có `TITLE` / `FLASH`? (Lần 2: chạy lại với `NativeSpike.exe --no-toolwindow`, kiểm `FLASH` có xuất hiện không và taskbar/Alt+Tab có hiện thêm cửa sổ không.)
- [ ] Nhận 1 file ở `zalopc-2` → **Mở thư mục TK**: file nằm dưới thư mục TK hay Downloads thật? (Ghi thư mục, KHÔNG ghi tên file.)
- [ ] Gọi thoại/video: TK nào gọi được? (Chỉ 1 instance giữ quyền gọi; Zalo thật đang chạy có thể đang giữ — không cần đóng Zalo thật, chỉ ghi nhận.)
- [ ] Đá phiên Web ↔ PC: đăng nhập TK test 1 ở `zalopc-1` trong khi `zalo-1` (WebSpike) vẫn đăng nhập TK đó → phiên nào bị đá?
- [ ] **Đóng êm** (rồi **Ép tắt** nếu cần) `zalopc-1`: `zalopc-2` và Zalo thật không ảnh hưởng.
- [ ] Đóng NativeSpike, mở lại, **Bật** 2 TK: còn đăng nhập? Để yên 2 phút → **Đo RAM** → MB mỗi TK.

### C2. Telegram Desktop (`tgdesk-1`, `tgdesk-2`; bản portable 7.4.7 ở `engines\telegram\`)
- [ ] **Bật** `tgdesk-1`, `tgdesk-2` → đăng nhập 2 TK test (QR hoặc số điện thoại). Hai bản chạy song song được?
- [ ] Dán, bám theo khi di chuyển/đổi kích thước/thu nhỏ/màn hình 2; **Gắn / Tháo**.
- [ ] Gõ tiếng Việt Telex trong ô chat của Telegram (cửa sổ Qt): chữ đúng, con trỏ không mất?
- [ ] Nhắn cho `tgdesk-1` khi đang ẩn: log `TITLE count=` có số? `FLASH`?
- [ ] Nhận file: lưu ở đâu (dưới `native\telegram\<acc>\` hay Downloads thật)? Gọi thoại/video được không?
- [ ] **Đóng êm** `tgdesk-1`: `tgdesk-2` không ảnh hưởng. Mở lại app: còn đăng nhập? **Đo RAM**.

## D. Mẫu báo cáo (gửi lại Orchestrator)
Ô: `OK` / `Lỗi` / `Không thử` / `Không hỗ trợ`.

| Nền tảng/chế độ | 2 TK đồng thời | Cô lập | Hiển thị/gắn | Badge | Thông báo | Gửi file | Tải đúng thư mục TK | Gọi thoại | Gọi video | Chia sẻ MH | Còn đăng nhập sau khởi động lại | Tắt 1 TK không ảnh hưởng TK khác | RAM/TK (MB) | Ghi chú |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Zalo / Web-udf | | | | | | | | | | | | | | |
| Zalo / Web-profile | | | | | | | | | | | | | | |
| Zalo / PC | | | | | | | | | | | | | | |
| Messenger / Web | | | | | | | | | | | | | | |
| Teams / Web | | | | | | | | | | | | | | |
| Telegram / Web K | | | | | | | | | | | | | | |
| Telegram / Web A | | | | | | | | | | | | | | |
| Telegram / Desktop | | | | | | | | | | | | | | |
| WhatsApp / Web | | | | | | | | | | | | | | |

Thêm:
- Gõ tiếng Việt trong cửa sổ dán: Zalo PC … / Telegram … ; FLASH có/không (thường / `--no-toolwindow`); đá phiên Zalo Web ↔ PC: …
- Lỗi gặp phải: bước | hiện tượng | dòng log liên quan (nếu có).
- Gửi kèm: thư mục `%LOCALAPPDATA%\OmniDock-Spike\logs` (hoặc chỉ cần báo "đã xong", tôi tự đọc log).

> **Nhắc lại:** không dán nội dung chat, tên người, số điện thoại, ảnh chụp có nội dung chat.
