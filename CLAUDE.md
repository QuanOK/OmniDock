# OmniDock (tên tạm)

App desktop Windows 10/11 x64 chạy LOCAL: nhiều tài khoản của nhiều nền tảng nhắn tin (Zalo, Messenger, Teams, Telegram;
sau này WhatsApp, Discord, Slack...) trong một cửa sổ. Sidebar trái nhóm tài khoản theo nền tảng, vùng chính hiển thị
tài khoản đang chọn, mỗi tài khoản cô lập dữ liệu hoàn toàn. Đề bài gốc: `PROMPT_omnidock.md`.

## Trạng thái
Đọc `docs/PROGRESS.md` trước khi làm gì. Dữ kiện khảo sát + go/no-go: `docs/SPIKE.md`.

## Ràng buộc cứng
- KHÔNG patch binary, KHÔNG inject vào tiến trình app nhắn tin, KHÔNG gọi API/giao thức nội bộ không công khai,
  KHÔNG tự động gửi tin/kết bạn/thao tác hàng loạt.
- KHÔNG đọc, thu thập, ghi log hay xuất nội dung tin nhắn. Badge chỉ từ tín hiệu công khai (tiêu đề, favicon,
  Notification API của WebView2...).
- KHÔNG telemetry, KHÔNG server trung gian, KHÔNG cần quyền admin.
- KHÔNG đụng dữ liệu thật của app đã cài: `%APPDATA%\ZaloData`, `%APPDATA%\Telegram Desktop` (cả exe lẫn `tdata`),
  `%LOCALAPPDATA%\Packages\MSTeams_*`... Thử nghiệm chỉ dùng thư mục mới + tài khoản test.
- KHÔNG kill tiến trình mà OmniDock không tự khởi chạy (máy đang chạy Zalo thật và Teams thật).
- Dữ liệu tài khoản nằm NGOÀI repo; không ghi token/cookie/credentials vào repo.
- Hỏi người dùng trước khi: xóa dữ liệu, kill tiến trình, sửa registry/biến môi trường hệ thống/startup/firewall,
  cài phần mềm, push git, dùng secrets.
- `D:\Projects\MultiDepLao` (GPL-3.0, cùng chủ sở hữu): CHỈ ĐỌC, không sửa gì trong đó.

## Kiến trúc (định hướng, chốt sau Giai đoạn 0)
- Lõi chung: sidebar, profile, vòng đời tiến trình/WebView, badge, thông báo, khóa app, ngủ, cấu hình, đóng gói.
- Provider cắm vào lõi: (a) Native = app desktop chính thức + thư mục dữ liệu riêng + gắn cửa sổ kiểu "dán"
  (owner + đặt vị trí, không SetParent); (b) Web = WebView2, mỗi tài khoản một UDF hoặc profile riêng.
- Stack dự kiến: .NET 10 WPF + Win32 interop + WebView2 (như MultiDepLao); Inno Setup + portable.

## Lệnh build/test
Spike GĐ0 (`spike/`, dữ liệu ở `%LOCALAPPDATA%\OmniDock-Spike`, spec `docs/S0-SPEC.md`):
- `dotnet build spike\WebSpike.sln` / `dotnet test spike\WebSpike.sln`; `WebSpike.exe --selftest --mode udf|profile` (mã 0 = đạt)
- `dotnet build spike\NativeSpike.sln` / `dotnet test spike\NativeSpike.sln`; `NativeSpike.exe --selftest` (chỉ app giả)
- `NativeSpike.exe --smoke zalopc-1,tgdesk-1` chạy app thật: theo skill `an-toan-tien-trinh` + chụp/khôi phục registry (dưới)

## Bẫy môi trường
- Shell của Claude Code trong IDE có `ELECTRON_RUN_AS_NODE=1`, `VSCODE_*`, `NODE_*`, `CHROME_CRASHPAD_PIPE_NAME`.
  Khi khởi chạy app Electron/Chromium (Zalo, Discord...) PHẢI gỡ các biến `ELECTRON*`, `VSCODE*`, `NODE_*`, `CHROME*`
  khỏi môi trường con, nếu không app thoát ngay.
- .NET SDK 10.0.404 có trong PATH (`C:\Program Files\dotnet\dotnet.exe`). Inno Setup: `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`.
- Telegram Desktop thật cài trùng thư mục dữ liệu; updater thay exe tại chỗ → Native Telegram phải dùng bản sao exe riêng.
- Zalo nocap và Telegram portable TỰ GHI ĐÈ protocol HKCU `Software\Classes\{zalo,tg,tonsite}\shell\open\command` mỗi lần
  chạy. Trước lượt chạy native: `reg export` các khóa đó; sau: `reg import` + so khớp (cần người dùng cho phép; GĐ0 đã cho).
- Agent mới trong `.claude/agents/` chỉ nạp khi mở phiên mới; `isolation: worktree` lỗi trên repo này (xem ORCHESTRATION).

## Điều phối
Chi tiết `docs/ORCHESTRATION.md`; nhật ký giao việc `docs/DELEGATION-LOG.md`. Bot Gemini đọc đề bài ở
`.doi-bot/_chung/nhiem-vu/`, bot lập trình làm trong `D:\Projects\OmniDock-wt\<bot>` và không commit.

## Đội bot
@.doi-bot/truong-phong-ky-thuat.md
