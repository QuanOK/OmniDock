# Kế hoạch OmniDock (bản 1, 2026-11-23; ĐÃ DUYỆT 2026-11-27 kèm điều chỉnh: WhatsApp vào spike,
# Telegram Native dùng bản portable, định tuyến model theo `docs/ORCHESTRATION.md` bản 2026-11-27)

## Quyết định của người dùng (2026-11-23)
1. Tái dùng MultiDepLao bằng **sao chép** lớp cần thiết (ghi nguồn), OmniDock theo **GPL-3.0**.
2. Zalo: **Web + Native** ngay từ bản đầu (chọn khi thêm tài khoản).
3. Telegram: **Web + Native** ngay từ bản đầu.
4. Thông báo: chỉ "Có tin mới" + nền tảng + tên tài khoản (+ số tin). Không đọc/giữ tên người gửi hay nội dung.
Giả định tự đặt: ≤ 12 tài khoản chạy đồng thời trên máy 16 GB, có tự ngủ; dữ liệu ở `%LOCALAPPDATA%\OmniDock`
(portable: `<exe>\data`); dữ liệu spike ở `%LOCALAPPDATA%\OmniDock-Spike` (tách riêng, xóa được sau spike).

## Kiến trúc provider (đề xuất, chốt sau Giai đoạn 0)
Tài khoản = (nền tảng, chế độ). 6 provider: ZaloWeb, ZaloNative, MessengerWeb, TeamsWeb, TelegramWeb, TelegramNative.
```
OmniDock.Core       config/profile (AtomicFile), DataRoot, Account, IPlatformProvider, IAccountSession,
                    máy trạng thái Chạy/Ngủ/Tắt/Lỗi, MemoryGovernor, AppLock, gom badge, chính sách thông báo
OmniDock.Win32      GlueWindow, ProcessTree, GracefulCloser, InstanceIdentity (chốt PID), WinRtToast, IdleTime
OmniDock.Web        WebAccountHost chung: UDF hoặc profile, thư mục tải về theo TK, quyền cam/mic,
                    chặn NotificationReceived (KHÔNG đọc nội dung) → toast "Có tin mới", badge từ title/favicon
OmniDock.Native     NativeHost chung: chạy exe với môi trường/thư mục riêng, chốt PID, gắn cửa sổ kiểu "dán"
OmniDock.Providers  mô tả từng nền tảng: URL/exe, bộ phân tích badge, quirks (Teams tắt SSO Windows...)
OmniDock.App        WPF: sidebar nhóm theo nền tảng, thêm TK (nền tảng + chế độ), khay, phím tắt, khóa
```
IAccountSession: Start/Sleep/Wake/Stop, sự kiện StateChanged / BadgeChanged(int?) / NewMessageSignal, và một
"bề mặt hiển thị" (control WebView2 hoặc cửa sổ native được dán). Thêm nền tảng = viết một provider.

## Giai đoạn 0: Spike (trước UI). Mục tiêu mỗi nền tảng × chế độ:
2 TK chạy đồng thời và cô lập · hiển thị/gắn trong cửa sổ chính · tín hiệu badge · gửi/tải file đúng thư mục TK ·
còn đăng nhập sau khởi động lại · ghi khả năng gọi. Thất bại → no-go + phương án thay thế, không chặn nền tảng khác.

| Việc | Bên | Model | Nội dung |
|---|---|---|---|
| S0-A WebSpike | B lap-trinh | neon-high | App WPF thử: N WebView2 (chế độ UDF/TK và profile/TK) cho Zalo, Messenger, Teams, Telegram và **WhatsApp** (`web.whatsapp.com`, spike phụ), log đã làm sạch (title chỉ giữ số + tên nền tảng, đếm thông báo không đọc nội dung, tải file → `downloads\<id>`), đo RAM theo cây tiến trình, nút ngủ (TrySuspend / MemoryLow). Test đơn vị cho bộ làm sạch + phân tích badge |
| S0-B NativeSpike | A win32-engineer | **opus/high** | App WPF thử: Zalo PC (chép lớp cô lập + bản sao nocap từ MultiDepLao) và Telegram Desktop (**bản portable chính thức từ telegram.org**, kiểm chữ ký Authenticode, đặt ở `%LOCALAPPDATA%\OmniDock-Spike\engines\telegram\`, hỏi người dùng ngay trước khi tải; `-workdir` riêng), dán cửa sổ, chốt PID, log title đã làm sạch, đo RAM, thử focus/gõ tiếng Việt với cửa sổ Qt |
| S0-C Checklist test tay | B tro-ly | hydrogen-medium | Checklist cho người dùng theo nền tảng × chế độ, gồm cả WhatsApp Web (đăng nhập, 2 TK, gửi/tải file, badge, thông báo, gọi, khởi động lại, tắt 1 TK) |
| S0-D Soát chéo | B kiem-tra-ma (neon-medium) soát S0-B; B kiem-tra-claude (claude-opus-5-5-high qua agy) soát S0-A; Orchestrator kiểm lại + build/test | | Diff + build/test |
| S0-E Test thật | Người dùng | | Chạy checklist (quét QR, đăng nhập TK test), gửi kết quả; Orchestrator đọc log → SPIKE §4, PROVIDERS.md, LIMITATIONS.md |
Song song: S0-A, S0-B, S0-C (3 việc). Tạo trong giai đoạn này: skill `de-bai-gemini` (mẫu đề bài + ràng buộc cứng),
skill `an-toan-tien-trinh` (chốt PID, gỡ biến ELECTRON*, chỉ tắt tiến trình của mình), agent `win32-engineer` (opus/high).
Hợp đồng chung cho S0-A/B/C: `docs/S0-SPEC.md`.

## Giai đoạn 1: Lõi + giao diện provider
- Orchestrator viết spec giao diện (IPlatformProvider/IAccountSession) → opus/high review thiết kế (1 lượt).
- A sonnet/high: Core vòng đời/tiến trình/MemoryGovernor + Win32 (chép từ MultiDepLao, bỏ phần riêng Zalo).
- B lap-trinh: config/profile/DataRoot/AppLock/Loc + test xUnit. B kiem-tra-ma soát phần của A.

## Giai đoạn 2: Provider Web ×4 (ZaloWeb, MessengerWeb, TeamsWeb, TelegramWeb)
- B lap-trinh neon-high, mỗi provider một đề bài (phần chung WebAccountHost làm trước). Orchestrator soát + build/test.
## Giai đoạn 3: Provider Native ×2 (ZaloNative, TelegramNative)
- A win32-engineer sonnet/high (leo thang opus/high nếu cần); B kiem-tra-ma soát.
## Giai đoạn 4: App hoàn chỉnh
- B lap-trinh: sidebar nhóm nền tảng, hộp thêm TK, trạng thái/badge, khay, toast, khóa, ngủ, cài đặt.
- A sonnet/high: phần gắn cửa sổ native vào layout, đa màn hình/DPI. Người dùng test tay theo checklist.
## Giai đoạn 5: Đóng gói + tài liệu
- B lap-trinh: chép/chỉnh `publish.ps1`, `package.ps1`, `installer.iss` (bản cài + portable).
- B tro-ly: nháp HUONG-DAN, LIMITATIONS, PROVIDERS; Orchestrator duyệt. Nghiệm thu 6 tiêu chí với người dùng.

## Ước lượng quota (thấp / vừa / cao)
| GĐ | Google (Gemini) | Claude subagent | Orchestrator |
|---|---|---|---|
| 0 Spike | vừa (3–4 lượt neon/hydrogen) | vừa (sonnet ×1–2 vòng) | vừa |
| 1 Lõi | vừa | vừa (sonnet + 1 opus review) | vừa |
| 2 Web ×4 | cao (4–6 lượt neon-high + soát) | thấp | vừa |
| 3 Native ×2 | thấp (soát) | cao (sonnet ×2, có thể leo thang) | vừa |
| 4 App | cao | vừa | vừa |
| 5 Đóng gói | vừa | thấp | thấp |

## Người dùng cần chuẩn bị cho Giai đoạn 0
- Tài khoản test: Zalo ×2 (không đang đăng nhập trên Zalo PC thật để khỏi bị đá phiên), Facebook ×2, Teams ×2
  (cá nhân được; thêm 1 TK cơ quan nếu muốn thử Conditional Access), Telegram ×2, WhatsApp ×2.
- Telegram Native: đã chọn tải bản portable chính thức từ telegram.org (hỏi lại ngay trước khi tải).
