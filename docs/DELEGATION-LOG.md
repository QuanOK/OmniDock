# Nhật ký giao việc

Mỗi dòng một lần giao. Bên: A = subagent Claude, B = bot Gemini.

| Ngày | Giai đoạn | Việc | Bên | Model / effort | Vòng sửa | Leo thang | Kết quả |
|---|---|---|---|---|---|---|---|
| 2026-11-23 | Khảo sát | Smoke test worktree + .NET SDK | B lap-trinh | gemini-4-neon-high | 0 | | ĐẠT (1m34s, 29,5k token; đã tự kiểm chứng worktree) |
| 2026-11-23 | Khảo sát | Tài liệu công khai 4 nền tảng + WebView2 | B nghien-cuu | gemini-4-hydrogen-high | 0 | | ĐẠT (9m52s, 219k token; đối chiếu 8 URL then chốt: khớp, 1 chi tiết Teams cookie-domain không có trên trang được dẫn) |
| 2026-11-23 | Khảo sát | Đối chiếu nguồn (Messenger, tdesktop, WebView2, Teams) | A web-fetch ×2 | mặc định | 0 | | ĐẠT (90k token tổng) |
| 2026-11-23 | Khảo sát | Bản đồ mã + bài học MultiDepLao | A Explore | haiku / medium | 0 | | ĐẠT (5m16s, 106k token subagent; báo cáo đủ 7 mục, có đường dẫn) |
| 2026-11-23 | Khảo sát | Khảo sát máy: app đã cài, WebView2, công cụ | A Explore | haiku / low | 0 | | ĐẠT (bảng 11 mục, tuân thủ chỉ Test-Path thư mục dữ liệu thật) |
| 2026-11-27 | Đánh giá model | Benchmark các model dùng được (cùng đề bài, so sánh Carbon vs Hydrogen) | B nghien-cuu | gemini-4-hydrogen-high | 0 | | ĐẠT (16m26s, 592k token, 35 nguồn; khuyến nghị Carbon cho Win32 thiếu căn cứ số liệu) |
| 2026-11-27 | Đánh giá model | (cùng đề bài) | B nghien-cuu-2 (mới) | gemini-4-carbon-high | 0 | | ĐẠT, tốt hơn (22m23s, 362k token; số liệu sát trang gốc, bắt lỗi đề bài). Hai lượt ≈ 26% quota Gemini 5 giờ |
| 2026-11-27 | Đánh giá model | Soát chéo benchmark (độc lập, khác hãng) | A general-purpose | haiku / medium | 0 | | XONG: 20 nguồn, phân biệt rõ vendor/thứ cấp; chờ đối chiếu |
| 2026-11-27 | Đánh giá model | Đối chiếu số liệu AA + Antigravity (8 URL) | A web-fetch ×2 | mặc định | 0 | | ĐẠT (91k token) |
| 2026-11-27 | Đánh giá model | Thử Claude qua agy (xác định bể quota) | B (thủ công) | claude-sonnet-5-5-low | 0 | | Bể Google "Claude and GPT" 100→99% |
| 2026-11-27 | GĐ0 | S0-A WebSpike (WPF + N WebView2, udf/profile, selftest) | B lap-trinh | gemini-4-neon-high | 0 | | Xong 11m12s, 161k token; build 0 lỗi, 83 test, selftest 2 chế độ qua; soát chéo: CHƯA ĐẠT (1 chặn: ext= lộ tên file) |
| 2026-11-27 | GĐ0 | S0-C checklist test tay | B tro-ly | gemini-4-hydrogen-medium | 0 | | Xong 1m01s, 48k token; 136 dòng, đủ 6 phần; Orchestrator chỉnh lại theo UI thật |
| 2026-11-27 | GĐ0 | S0-B NativeSpike (Zalo nocap ×2, Telegram portable, dán, chốt PID, selftest, smoke) | A general-purpose (vai win32-engineer) | opus / high | 0 | | Xong 28m, 298k token subagent; 80 test, selftest 40/40, smoke Zalo ×2 đạt, tiến trình thật 57 = 57. Tác dụng phụ: ghi đè HKCU zalo:// (đã khôi phục với sự đồng ý). Tự báo lỡ đọc dấu thời gian thư mục ZaloData |
| 2026-11-27 | GĐ0 | S0-D soát S0-B | B kiem-tra-ma | gemini-4-neon-medium | 0 | | ĐẠT (0 chặn, 8 nên sửa, 7 vặt), 6m12s, 148k token; lỗi cụ thể, có tệp:dòng, đúng |
| 2026-11-27 | GĐ0 | S0-D soát S0-A (lần đầu kiem-tra-claude) | B kiem-tra-claude | claude-opus-5-5-high (agy) | 0 | | CHƯA ĐẠT (1 chặn, 9 nên sửa, 12 vặt), 7m36s, 209k token; chất lượng cao (bắt lỗi rò tên file mà selftest bỏ sót). Tốn: bể Claude-GPT 5h 99→48%, tuần 99→61% |
| 2026-11-27 | GĐ0 | S0-A vòng sửa 1 | B lap-trinh | gemini-4-neon-high | 1 | | ĐẠT (Orchestrator tự kiểm, không soát lại bằng kiem-tra-claude vì quota): 17m21s, 284k token; 164 test, selftest gốc mới mỗi lần |
| 2026-11-28 | GĐ0 | S0-B vòng sửa 1 + REGWATCH + smoke 4 TK (Zalo ×2, Telegram ×2) | A cùng subagent (SendMessage) | opus / high | 1 | | ĐẠT (Orchestrator tự kiểm, không soát lại): 10m, 403k token subagent (tính cả ngữ cảnh cũ); 111 test, selftest 50/50; 2 Telegram song song; ghi đè zalo/tg/tonsite → Orchestrator khôi phục từ bản chụp, so khớp từng byte |
| 2026-11-30 | GĐ0 | S0-E test tay (WebSpike udf ×5 nền tảng, NativeSpike Zalo PC + Telegram) | Người dùng + Orchestrator đọc log | | 0 | | XONG: Web ×5 GO; Native GO có điều kiện (gõ tiếng Việt, tải file Zalo PC). Profile mode chưa đo |
