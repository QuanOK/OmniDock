# PROGRESS OmniDock

## Giai đoạn hiện tại: Giai đoạn 0 XONG (2026-11-30). Người dùng: giai đoạn tiếp theo bắt đầu ở session mới.
Lưu ý cho session mới: người dùng nói "giai đoạn 2", trong khi PLAN xếp GĐ1 (lõi + IPlatformProvider/IAccountSession) trước
GĐ2 (provider Web). Hỏi lại người dùng: làm GĐ1 trước, hay gộp GĐ1 vào đầu GĐ2. Việc mở đầu đã biết: đo chế độ profile
WebView2 (RAM); sửa Teams host `cloud.microsoft`, parser tiêu đề Telegram; điều tra gõ tiếng Việt Native (đầu GĐ3).
Agent `win32-engineer` dùng trực tiếp được từ session mới.
- Kết quả: `docs/SPIKE.md` §4 (go/no-go), `docs/PROVIDERS.md`, `docs/LIMITATIONS.md`, checklist `docs/CHECKLIST-S0.md`.
- Web ×5: GO (Teams thêm host `cloud.microsoft`; Telegram sửa parser tiêu đề). Native ×2: GO có điều kiện (gõ tiếng Việt
  Unikey khi dán chưa ra dấu, đang điều tra; Zalo PC tải file vào Downloads thật).
- Mã spike đã gộp main (`spike/`): WebSpike 164 test, NativeSpike 111 test, selftest xanh.
- Chưa kiểm: chế độ profile của WebView2 (RAM), chia sẻ màn hình, 2 TK khác nhau cho Messenger/Teams/Telegram/WhatsApp
  (người dùng chỉ có 1 TK test), tháo cửa sổ khi gõ tiếng Việt.
- Registry: mọi khóa protocol đã khôi phục, khớp bản chụp (2026-11-30 20:3x). Không còn tiến trình spike.
- Người dùng tự tắt Zalo thật trong lúc spike (đã xác nhận), không do spike.

## Ước lượng quota GĐ0 (2026-11-27, trước fan-out: Gemini 5h 100% / tuần 94%; Claude-GPT qua agy 5h 99% / tuần 99%)
| Việc | Bên | Model | Ước lượng |
|---|---|---|---|
| S0-A WebSpike (+ ≤ 2 vòng sửa) | B lap-trinh | neon-high | Gemini 5h 20–40% |
| S0-C checklist | B tro-ly | hydrogen-medium | Gemini 5h ~2–4% |
| S0-D soát S0-B | B kiem-tra-ma | neon-medium | Gemini 5h ~5–10% |
| S0-D soát S0-A | B kiem-tra-claude | claude-opus-5-5-high (agy) | Claude-GPT 5h ~10–25% (lần đầu, chưa có số liệu) |
| S0-B NativeSpike (+ ≤ 1 vòng sửa) | A | opus/high | gói Claude: cao (một việc dài, có chạy thử thật) |
| Orchestrator | | opus | vừa |
Tổng Gemini GĐ0 ≈ 30–55% của một cửa sổ 5 giờ (≈ 5–10% tuần).

## Xong
- 2026-11-23 Cấu hình phòng `omnidock` (BotWorker): lap-trinh đổi codex → gemini-4-neon-high (worktree),
  thêm nghien-cuu (hydrogen-high), tro-ly (hydrogen-medium). Smoke test worktree với Gemini: ĐẠT.
- 2026-11-23 Khảo sát MultiDepLao (haiku), máy hiện tại (haiku), tài liệu công khai 4 nền tảng (nghien-cuu) +
  đối chiếu nguồn then chốt (web-fetch). Kết quả: `docs/SPIKE.md` mục 1–3.

## Quyết định + lý do
- Messenger và Teams: chỉ đi Web (WebView2). Messenger desktop đã ngừng, messenger.com đã đóng; Teams 2.x là MSIX
  không tách được thư mục dữ liệu.
- Người dùng chọn (2026-11-23): sao chép mã MultiDepLao + GPL-3.0; Zalo và Telegram hỗ trợ cả Web lẫn Native
  từ bản đầu; thông báo chỉ "Có tin mới" (không nội dung, không tên người gửi).
- Giả định: ≤ 12 TK chạy đồng thời; mặc định UDF riêng mỗi TK Web, spike đo so với profile chung.

- 2026-11-27 Đánh giá lại model theo benchmark: nghien-cuu → neon-medium, nghien-cuu-2 → hydrogen-high,
  thêm kiem-tra-claude (claude-opus-5-5-high qua agy, bể quota Google); A: opus/high thay sonnet/high cho code rủi ro cao.

## Đang chờ / bị chặn
- Người dùng chuẩn bị tài khoản test (2 mỗi nền tảng, cả WhatsApp) trước bước S0-E.
- Ghi chú cho người dùng: `giao_viec.py` mặc định `gemini-3.8-flash-medium` cho bot không ghi model (3.8 Flash bị gỡ 30/11);
  phòng `omnidock` không bị ảnh hưởng vì mọi bot đều ghi model.

## Ngân sách quota đã dùng (Bước 1)
- Google (Gemini): 2 lượt, ~249k token (nghien-cuu 219k, lap-trinh 29,5k).
- Claude subagent: haiku ~134k token (2 lượt), web-fetch ~90k token (2 lượt), cộng phần Orchestrator.

## Quota thực dùng GĐ0 (2026-11-27 → 30)
- Gemini: 7 lượt bot (lap-trinh ×2, tro-ly, kiem-tra-ma, kiem-tra-claude tính bể khác) ≈ 15% bể 5 giờ, 4% bể tuần (94→90%).
- Claude qua agy (bể Google "Claude and GPT"): 1 lượt opus-high soát = 51% bể 5 giờ, 38% bể tuần (99→61%).
- Claude subagent: opus/high 2 lượt S0-B ≈ 700k token; Orchestrator: phần còn lại.
- 2026-11-30: repo đẩy lên https://github.com/QuanOK/OmniDock (Public, nhánh `main`, LICENSE GPL-3.0). Tác giả commit viết
  lại sang email cá nhân (người dùng chọn); `user.email` của repo = email cá nhân. Nhánh `bot/lap-trinh`, `bot/win32-engineer`
  và `backup/pre-rewrite` (chỉ local) còn lịch sử cũ → session mới tạo lại worktree bot từ `main` trước khi giao việc.
