# PROGRESS OmniDock

## Giai đoạn hiện tại: Giai đoạn 0 (spike) ĐANG CHẠY từ 2026-11-27.
- Spec chung `docs/S0-SPEC.md`; skill `de-bai-gemini`, `an-toan-tien-trinh`; agent `win32-engineer` (opus/high).
- S0-A WebSpike: ĐẠT sau vòng sửa 1 (nhánh `bot/lap-trinh` 0e2ad5e; 164 test, selftest udf/profile qua).
- S0-B NativeSpike: ĐẠT sau vòng sửa 1 (111 test, selftest 50/50, smoke Zalo ×2 + Telegram ×2 song song).
- 2026-11-28: gộp `bot/lap-trinh` + `bot/win32-engineer` vào master; build/test/selftest lại trên master: xanh.
- Đang chờ: người dùng chạy `docs/CHECKLIST-S0.md` (S0-E). Sau đó: SPIKE §4, PROVIDERS.md, LIMITATIONS.md.
- Cần hỏi người dùng: Zalo thật đang chạy lúc 21:18 (57/57 sau smoke vòng 0) nhưng không chạy lúc vòng 1;
  không có sự kiện crash, không cập nhật, máy không khởi động lại.
- S0-C checklist: xong → `docs/CHECKLIST-S0.md` (Orchestrator chỉnh theo UI thật).
- Telegram portable 7.4.7 tải từ telegram.org (td.telegram.org, SHA-256 4E3B268E…2230), Authenticode Telegram FZ-LLC hợp lệ,
  ở `%LOCALAPPDATA%\OmniDock-Spike\engines\telegram\`.
- Sự cố: bản sao Zalo nocap ghi đè `HKCU\Software\Classes\zalo\shell\open\command` → đã khôi phục (người dùng đồng ý).
  Người dùng cho phép trong GĐ0: chụp + khôi phục khóa zalo/tg/tonsite/TelegramDesktop (HKCU) quanh mỗi lượt chạy spike native.
  Bản chụp: scratchpad phiên 2026-11-27 `reg-before\*.reg`.
- Đã xóa `smoke/` trong worktree lap-trinh (người dùng đồng ý).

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
