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
