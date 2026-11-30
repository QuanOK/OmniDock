# Điều phối OmniDock

Orchestrator: Claude Opus 5.5 (phiên chính). Đề bài gốc: `PROMPT_omnidock.md`.
Nguyên tắc: lập kế hoạch xong mới fan-out, tối đa 3 việc song song (A + B), soát chéo hãng
(Claude viết → `kiem-tra-ma` soát; Gemini viết → `kiem-tra-claude` soát, Orchestrator kiểm lại + build/test).
Số liệu làm căn cứ: `docs/MODEL-EVAL.md` (bản 2026-11-27). Dữ liệu thực tế trong DELEGATION-LOG được ưu tiên.

## A. Subagent Claude (công cụ Agent, quota gói Claude)
| Model / effort | Dùng cho |
|---|---|
| haiku / low | Tìm file/code, grep, rà checklist trong phiên |
| haiku / medium | Tóm tắt log/tài liệu cho quyết định ngay (không viết code) |
| sonnet / high | Sửa nhanh cần ngữ cảnh phiên, việc code nhỏ (AA 41, rẻ) |
| opus / high | Code rủi ro cao: Win32, tiến trình, nhúng cửa sổ, an toàn dữ liệu (AA 52, rẻ và mạnh hơn sonnet/xhigh) |
| opus / xhigh | Kiến trúc/review thiết kế (ít, quan trọng); leo thang code; debug khó |
| max, fable, sonnet/xhigh | Không dùng (max +1 điểm, +66% chi phí; sonnet/xhigh thua opus/high) |
Phần rủi ro cao về tiến trình giữ ở A vì bot Gemini chạy `--dangerously-skip-permissions`.

## B. Bot thợ (BotWorker, phòng `omnidock`, quota Google AI Pro)
Chạy: `python D:\Projects\BotWorker\giao_viec.py chay --dept omnidock <bot...>` (nền).
Đề bài: `.doi-bot/_chung/nhiem-vu/<bot>.md`; kết quả: `.doi-bot/_chung/ket-qua/<bot>.md`;
nhật ký: `.doi-bot/_chung/nhat-ky/<bot>.log`. Bot lập trình làm ở `D:\Projects\OmniDock-wt\<bot>`
(nhánh `bot/<bot>`, không commit). Mỗi đề bài phải chép lại ràng buộc cứng.
Hai bể quota tách nhau: "Gemini Models" (Neon/Carbon/Hydrogen dùng chung) và "Claude and GPT models".
Xem: `MSYS_NO_PATHCONV=1 "$HOME/.gemini/bin/agy.exe" -p "/usage"`. Chỉ dùng Gemini 4 trở lên.

Thang leo thang (B → A): hydrogen-high → neon-medium → neon-high → neon-xhigh → opus/high (A) → opus/xhigh (A).
Carbon: không dùng mặc định (Neon high cùng điểm, rẻ bằng nửa). Argon, 3.8 Flash, GPT-OSS: bị gỡ 30/11/2026.
Thử nghiệm sau: `gemini-pro-orchestrator-neon` (Neon lập kế hoạch + Hydrogen thực thi) cho việc code dài.

## Bảng đăng ký
| Loại | Tên | Model / effort | Vai trò | Ngày |
|---|---|---|---|---|
| Bot B | lap-trinh | gemini-4-neon-high (worktree) | Code việc độc lập spec rõ: provider Web, UI, test, build | 2026-11-23 (đổi từ codex gpt-6-luna) |
| Bot B | kiem-tra-ma | gemini-4-neon-medium | Soát diff code do Claude viết, chấm ĐẠT/CHƯA ĐẠT | 2026-11-23 |
| Bot B | kiem-tra-claude | claude-opus-5-5-high (qua agy) | Soát chéo hãng code do Gemini viết; bể Claude của Google | 2026-11-27 (mới) |
| Bot B | nghien-cuu | gemini-4-neon-medium | Nghiên cứu tài liệu công khai, bắt buộc URL nguồn | 2026-11-27 (đổi từ hydrogen-high) |
| Bot B | nghien-cuu-2 | gemini-4-hydrogen-high | Ý kiến thứ hai, khác model với nghien-cuu | 2026-11-27 (đổi từ carbon-high sau thử nghiệm) |
| Bot B | tro-ly | gemini-4-hydrogen-medium | Việc khối lượng lớn, đơn giản (tóm tắt, định dạng) | 2026-11-23 |
| Agent A | win32-engineer | opus / high (`.claude/agents/win32-engineer.md`) | Mã rủi ro cao: tiến trình, chốt PID, dán cửa sổ, focus/IME, DPI | 2026-11-27 |
| Skill | de-bai-gemini | `.claude/skills/de-bai-gemini/` | Mẫu đề bài bot thợ + ràng buộc chép sẵn + đề bài soát mã + vòng sửa | 2026-11-27 |
| Skill | an-toan-tien-trinh | `.claude/skills/an-toan-tien-trinh/` | Chụp tiến trình thật trước/sau, gỡ biến môi trường, chốt PID, đóng an toàn, checklist review | 2026-11-27 |
| Spec | S0-SPEC | `docs/S0-SPEC.md` | Hợp đồng chung GĐ0 (thư mục, TK, log làm sạch, badge, WebSpike, NativeSpike) | 2026-11-27 |

Ghi chú cấu hình: sửa trường `model` của bot trong `D:\Projects\BotWorker\team.json`, chỉ phòng `omnidock`.
Sau khi sửa team.json: `python D:\Projects\BotWorker\start_team.py init --dept omnidock --force` để tạo lại GEMINI.md.

## Bẫy công cụ Agent (2026-11-27)
- Agent mới trong `.claude/agents/` chỉ nạp khi khởi động phiên. Trong phiên tạo agent: dùng `general-purpose` +
  `model`/`effort` tương ứng, câu đầu prompt bảo đọc `.claude/agents/<tên>.md` và làm đúng vai trò đó.
- `isolation: "worktree"` bị từ chối trên repo này (so `d:\Projects` với `D:/Projects`, khác hoa/thường ổ đĩa). Thay bằng
  worktree tự tạo: `git worktree add -b bot/<tên> D:/Projects/OmniDock-wt/<tên> master`, prompt ghi rõ thư mục làm việc.

## Quota khi dùng model Claude qua agy
2026-11-27, lần đầu chạy `kiem-tra-claude` (claude-opus-5-5-high) qua `giao_viec.py`: dòng đầu ket-qua đọc đúng thời gian,
token (208.552) và quota trước/sau; báo cáo đúng định dạng. Chi phí rất cao: **một lượt soát 7,5 phút ăn 51% bể
"Claude and GPT models" 5 giờ và 38% bể tuần** (Gemini neon-medium soát việc tương đương: ~3% bể Gemini 5 giờ).
→ Chỉ dùng kiem-tra-claude cho lượt soát đầu của mã Gemini rủi ro cao; soát lại vòng sửa do Orchestrator tự làm
(hoặc kiem-tra-ma). Tối đa ~2 lượt opus-high qua agy mỗi tuần.
2026-11-27: `claude-sonnet-5-5-low` qua agy trừ vào bể **"Claude and GPT models" của Google AI Pro**
(5 giờ: 100% → 99%), không trừ gói Claude. Chỉ có cho gói AI Pro không phải bản dùng thử; effort tối đa qua agy là high.

## Đề xuất chỉnh định tuyến sau GĐ0 (2026-11-30, từ DELEGATION-LOG)
- Giữ lap-trinh = neon-high cho code spec rõ: vòng 0 tốt (11 phút, ~8% bể 5h), nhưng sót 1 lỗi rò dữ liệu → soát chéo bắt buộc.
- Giữ kiem-tra-ma = neon-medium: lỗi cụ thể, đúng, rẻ (~3% bể 5h). Dùng làm người soát mặc định cho MỌI vòng.
- kiem-tra-claude (opus-high qua agy): chất lượng cao nhất nhưng 51% bể 5h/38% tuần mỗi lượt → chỉ lượt soát đầu của mã
  Gemini có rủi ro dữ liệu/tiến trình; thử `claude-sonnet-5-5-high` qua agy ở GĐ1 để đo chi phí/chất lượng.
- Subagent opus/high cho Win32/tiến trình: 0 lỗi chặn, tự phát hiện tác dụng phụ registry → giữ; vòng sửa qua SendMessage
  (giữ ngữ cảnh) thay vì agent mới.
- tro-ly hydrogen-medium: đủ cho nháp checklist (1 phút), Orchestrator phải chỉnh theo UI thật → đưa tên nút/flag vào đề bài.
- Orchestrator tự soát lại vòng sửa (diff nhỏ) + build/test/selftest; không trả lại bot soát nếu không có thay đổi rủi ro mới.
