# PROGRESS OmniDock

## Giai đoạn hiện tại: Kế hoạch ĐÃ DUYỆT (2026-11-27, thêm WhatsApp vào spike, Telegram Native dùng bản portable).
Đã đánh giá lại model (`docs/MODEL-EVAL.md`) và chỉnh đội; chờ người dùng xem rồi bắt đầu Giai đoạn 0.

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
