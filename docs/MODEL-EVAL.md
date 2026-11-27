# Đánh giá model (2026-11-27)

Nguồn chính: Artificial Analysis (AA) Intelligence Index v5.0.2, bảng so sánh theo mức effort (đã đối chiếu trang gốc
ngày 2026-11-27). "Chi phí/task" = chi phí API trung bình mỗi task của AA, dùng làm **ước lượng mức tốn quota**
(quota Antigravity tính theo khối lượng việc, không theo số lần gọi). Báo cáo đầy đủ:
`.doi-bot/nghien-cuu/benchmark-model.md` (Hydrogen) và `.doi-bot/nghien-cuu-2/benchmark-model.md` (Carbon).

## Gemini 4 (bể quota "Gemini Models", dùng chung)
| Model / effort | AA Index | Terminal-Bench 4.1 | AA-Omniscience | Chi phí/task | Phút/task | Ghi chú |
|---|---|---|---|---|---|---|
| Neon xhigh | 62 | 65,2% | 55 | $6,44 | 27,7 | Coding Agent Index 59 (cao nhất, ngang Opus 5.5 max 58) |
| **Neon high** | 60 | 63,6% | 54 | $3,74 | 14,7 | Ngang Carbon high, chi phí < 1/2, nhanh ~2,5× |
| **Neon medium** | 55 | 55,1% | 51 | $1,90 | 8,8 | Cùng chi phí Hydrogen high nhưng +4 điểm, ít bịa hơn |
| Neon low | 44 | 32,8% | 49 | $0,88 | 3,8 | |
| Carbon high | 60 | — | 54 | $7,76 | ~36–40 | Chậm (51 tok/s), đắt; giá giảm hết 30/11 |
| Hydrogen xhigh | 54 | 55,1% | 46 | $3,16 | 14,4 | |
| **Hydrogen high** | 51 | 56,1% | 44 | $1,87 | 7,7 | Nhanh nhất họ Gemini (184 tok/s) |
| Hydrogen medium | 41 | 28,3% | 42 | $0,80 | 3,8 | Tụt mạnh ở việc agent dài |
| Hydrogen low | 27 | 6,6% | 36 | $0,37 | 1,5 | Tránh |
| Argon | ~50–51 | — | — | ~ Carbon | | **Bị gỡ khỏi Antigravity 30/11/2026** |
Cũng bị gỡ 30/11/2026: Gemini 3.8 Flash, GPT-OSS 120B (AA 4), Claude 4.6. Orchestrator (Carbon lập kế hoạch +
Hydrogen thực thi) theo Google: gần bằng Carbon trên Terminal-Bench 4.0, ít hơn 24% quota, nhanh hơn 19%.

## Claude 5.5
| Model / effort | AA Index | Terminal-Bench 4.1 | Chi phí/task | Phút/task |
|---|---|---|---|---|
| Opus max | 59 | 59,1% | $10,04 | 24,6 |
| Opus xhigh | 58 | 59,6% | $6,05 | 15,4 |
| **Opus high** | 52 | 56,1% | $3,46 | 9,0 |
| Opus medium | 48 | 53,0% | $2,45 | 6,7 |
| Sonnet max | 55 | 65,2% | $10,02 | 31,0 |
| Sonnet xhigh | 50 | 56,6% | $4,09 | 13,7 |
| **Sonnet high** | 41 | 43,9% | $1,64 | 6,8 |
| Haiku (high / max) | 30 / 37 | — | rẻ nhất ($0,10/$0,50 per 1M) | 258 tok/s |
AA-Omniscience (độ trung thực tri thức): Opus 48, Sonnet 30, Haiku 12 — thấp hơn Neon/Carbon (54–55).

## Kết luận dùng cho định tuyến
1. **Opus high trội hơn Sonnet xhigh** (52 vs 50, rẻ hơn, nhanh hơn) → bỏ bậc sonnet/xhigh. Sonnet high (41) chỉ cho sửa nhanh.
2. **max không đáng**: Opus max +1 điểm so với xhigh nhưng +66% chi phí. Giữ quy tắc không dùng max.
3. **Carbon bị Neon high lấn át** (cùng điểm, gấp đôi chi phí, chậm hơn) → không dùng mặc định.
4. **Neon medium thay Hydrogen high cho nghiên cứu**: cùng chi phí, ít bịa nguồn hơn (Omniscience 51 vs 44).
5. **Claude qua agy** dùng bể "Claude and GPT models" của Google AI Pro, tách khỏi gói Claude
   (đã thử 2026-11-27: bể Google 5 giờ 100% → 99%) → dùng cho soát chéo hãng code do Gemini viết.
6. Thực tế cùng đề bài nghiên cứu benchmark: Hydrogen high 16 phút / 592k token; Carbon high 22 phút / 362k token,
   số liệu sát trang gốc hơn và bắt được lỗi trong đề bài. Hai lượt tốn ~26% quota Gemini 5 giờ (~7% tuần).
Giới hạn: AA đo việc tổng quát; chưa có benchmark riêng cho C#/WPF/Win32 và tiếng Việt → dữ liệu trong
`DELEGATION-LOG.md` được ưu tiên khi đã đủ.

## Xem quota
`MSYS_NO_PATHCONV=1 "$HOME/.gemini/bin/agy.exe" -p "/usage"` (Git Bash; trong PowerShell bỏ biến đầu).
