---
name: de-bai-gemini
description: Mẫu viết đề bài cho bot thợ Gemini/agy của phòng omnidock (lap-trinh, kiem-tra-ma, kiem-tra-claude, nghien-cuu, nghien-cuu-2, tro-ly). Dùng MỖI KHI ghi .doi-bot/_chung/nhiem-vu/<bot>.md, kể cả vòng sửa và việc soát mã.
---

# Đề bài cho bot thợ (OmniDock)

Bot chạy `agy -p --dangerously-skip-permissions`, KHÔNG thấy hội thoại, KHÔNG nhớ lần chạy trước. Đề bài phải tự đủ.
Ghi vào `D:\Projects\OmniDock\.doi-bot\_chung\nhiem-vu\<bot>.md`, chạy nền:
`python "D:\Projects\BotWorker\giao_viec.py" chay --dept omnidock --phut <N> <bot...>` (mặc định 40 phút).

## Khung bắt buộc (giữ đúng thứ tự mục)
```markdown
# Nhiệm vụ <bot>: <tên việc> (<mã việc, ví dụ S0-A>)

## Mục tiêu
<1–3 câu: làm gì, cho ai đọc/dùng, vì sao>

## Thư mục làm việc
- lap-trinh: `D:\Projects\OmniDock-wt\lap-trinh` (worktree, nhánh bot/lap-trinh). Chỉ sửa trong <đường dẫn con>.
- bot khác: thư mục riêng `D:\Projects\OmniDock\.doi-bot\<bot>\`; sản phẩm lưu thành tệp ở đó.

## Đầu vào (đọc trước, theo đoạn)
- <đường dẫn tuyệt đối + mục cần đọc>. Repo tham chiếu `D:\Projects\MultiDepLao`: CHỈ ĐỌC.

## Việc cần làm
1. ...

## RÀNG BUỘC CỨNG (bắt buộc)
<chép nguyên khối "Ràng buộc chép sẵn" bên dưới, thêm ràng buộc riêng của việc>

## Tiêu chí đạt (kiểm được)
- Lệnh build/test phải qua: `& "C:\Program Files\dotnet\dotnet.exe" build <sln>` → 0 lỗi; `... test <sln>` → xanh.
- Hành vi/tệp cần thấy: ...

## Định dạng báo cáo (mục "## Kết quả" trong ket-qua, cô đọng, KHÔNG dán log dài)
- Trạng thái: XONG / XONG MỘT PHẦN / BỊ CHẶN
- File đã đổi + tóm tắt thay đổi
- Đã kiểm chứng thế nào (lệnh đã chạy + kết quả ngắn)
- Vấn đề còn tồn, giả định đã đặt, mức tự tin
```

## Ràng buộc chép sẵn
```markdown
- Chỉ tạo/sửa tệp trong thư mục làm việc đã nêu. Không sửa `D:\Projects\OmniDock` (repo chính), không sửa
  `D:\Projects\MultiDepLao` (chỉ đọc), không sửa thư mục bot khác.
- KHÔNG commit, KHÔNG push, KHÔNG đổi nhánh, KHÔNG xóa tệp ngoài những tệp mình vừa tạo trong việc này.
- KHÔNG kill/dừng/đóng tiến trình nào không do chính bạn khởi chạy trong việc này. Cấm `taskkill /IM`,
  `Stop-Process -Name`, đóng theo tên tiến trình. Máy đang chạy Zalo thật và Teams thật.
- KHÔNG khởi chạy app nhắn tin (Zalo, Telegram, Teams, Messenger, WhatsApp...) trừ khi đề bài cho phép rõ.
- KHÔNG mở/liệt kê/đọc `%APPDATA%\ZaloData`, `%APPDATA%\Telegram Desktop` (cả exe), `%LOCALAPPDATA%\Packages\MSTeams_*`.
  Dữ liệu thử chỉ ở `%LOCALAPPDATA%\OmniDock-Spike\` hoặc thư mục tạm.
- KHÔNG đọc, ghi log, xuất nội dung tin nhắn, tiêu đề thô, nội dung thông báo, URL đầy đủ, tên file tải về.
- KHÔNG patch binary, KHÔNG inject, KHÔNG gọi API nội bộ không công khai, KHÔNG tự động gửi tin/thao tác hàng loạt.
- KHÔNG cài phần mềm toàn hệ thống, KHÔNG sửa registry/biến môi trường hệ thống/startup/firewall, KHÔNG dùng quyền admin.
  Được `dotnet restore` gói NuGet công khai vào thư mục dự án.
- KHÔNG đọc/ghi token, cookie, mật khẩu; không ghi chúng vào repo.
- Khi khởi chạy app Electron/Chromium/Qt (nếu được phép): gỡ `ELECTRON*`, `VSCODE*`, `NODE_*`, `CHROME*` khỏi môi trường con.
```

## Đề bài soát mã (kiem-tra-ma / kiem-tra-claude)
- Đầu vào: worktree + lệnh `git -C <worktree> diff` (và `git -C <worktree> status --short` để thấy tệp mới chưa track:
  bảo bot đọc trực tiếp các tệp `??`), đề bài gốc của việc được soát, `docs/S0-SPEC.md` hoặc spec tương ứng.
- Yêu cầu: chấm **ĐẠT / CHƯA ĐẠT**; danh sách lỗi, mỗi lỗi: mức (chặn / nên sửa / vặt), tệp:dòng, mô tả, cách tái hiện,
  đề xuất sửa. Ưu tiên: vi phạm ràng buộc cứng (an toàn tiến trình, dữ liệu thật, rò nội dung vào log) > sai logic > thiếu test.
- Bot soát KHÔNG sửa mã, KHÔNG chạy app nhắn tin; được chạy build/test và `--selftest`.
- Ghi báo cáo vào `D:\Projects\OmniDock\.doi-bot\<bot>\soat-<mã việc>.md` và tóm tắt vào ket-qua.

## Vòng sửa
Thêm cuối đề bài cũ mục `## Vòng sửa N (ngày)`: lỗi cụ thể (tệp:dòng), cách tái hiện, tiêu chí cần đạt; nhắc "mã cũ
vẫn còn trong worktree, sửa tiếp, không làm lại từ đầu". Tối đa 2 vòng mỗi bậc, rồi leo thang theo `docs/ORCHESTRATION.md`.

## Sau khi bot xong
1. Đọc dòng đầu `ket-qua/<bot>.md` (thời gian, token, trạng thái); lỗi thì xem `nhat-ky/<bot>.log`.
2. Không tin báo cáo: tự `git -C <worktree> diff`/`status`, tự build/test/selftest.
3. Ghi một dòng vào `docs/DELEGATION-LOG.md`.
