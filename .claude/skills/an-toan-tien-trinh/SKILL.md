---
name: an-toan-tien-trinh
description: Quy trình an toàn khi khởi chạy, dò, gắn hoặc đóng tiến trình app nhắn tin (Zalo PC, Telegram Desktop, WebView2, app giả) trong OmniDock. Dùng TRƯỚC mọi lệnh hoặc mã khởi chạy/đóng tiến trình, và khi review mã quản lý tiến trình.
---

# An toàn tiến trình (OmniDock)

Máy đang chạy **Zalo thật (~17 tiến trình + ZaloCap)** và **Teams thật**. Telegram thật cài ở `%APPDATA%\Telegram Desktop`
(exe trùng thư mục dữ liệu `tdata`). Vi phạm dưới đây = lỗi chặn.

## 1. Chụp nhanh trước/sau (khi chạy thử thật)
Trước khi khởi chạy bất cứ gì, ghi lại tiến trình thật để so sau:
```powershell
Get-Process -Name Zalo,ZaloCap,ms-teams,msedgewebview2,Telegram -ErrorAction SilentlyContinue |
  Select-Object Name,Id,@{n='Start';e={$_.StartTime.ToString('o')}},Path | Sort-Object Id |
  Export-Csv "$env:TEMP\od-before.csv" -NoTypeInformation -Encoding utf8
```
Sau khi thử xong: chụp lại; mọi PID thật (path KHÔNG nằm dưới `%LOCALAPPDATA%\OmniDock-Spike\`) phải còn đủ, cùng StartTime.
Báo cáo kết quả so sánh (số tiến trình thật trước/sau). Chỉ đọc Name/Id/StartTime/Path, không đọc tiêu đề cửa sổ thật.

## 2. Khởi chạy
- Exe chỉ từ `%LOCALAPPDATA%\OmniDock-Spike\engines\` (bản sao nocap Zalo, Telegram portable) hoặc app giả trong repo.
  Không bao giờ chạy exe trong `%APPDATA%\Telegram Desktop` hay exe Zalo đang cài (thư mục cài chỉ để đọc + chép).
- Kiểm Authenticode trước mỗi lần chạy: Zalo (VNG), Telegram (Telegram FZ-LLC). Sai → không chạy, ghi log.
- Môi trường con: bắt đầu từ môi trường hiện tại, GỠ mọi biến có tiền tố `ELECTRON`, `VSCODE`, `NODE_`, `CHROME`
  (không phân biệt hoa thường). Thiếu bước này app Electron thoát ngay hoặc chạy sai chế độ.
- Cô lập dữ liệu:
  - Zalo PC: `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP`, `TMP` → dưới `<root>\native\zalo\<acc>\` (mẫu `ChildEnvironment`
    của MultiDepLao). Không có biến nào trỏ về hồ sơ thật.
  - Telegram: LUÔN `-workdir <root>\native\telegram\<acc>` (+ `-noupdate`). Thiếu `-workdir` = có thể dùng dữ liệu thật → cấm.
  - Kiểm `Path.GetFullPath` của mọi thư mục dữ liệu nằm dưới `<root>` trước khi chạy.
- Ngay sau khi chạy: ghi `od.pid` (PID, thời điểm tạo tiến trình, đường dẫn exe) vào thư mục TK, ghi atomic.

## 3. Chốt PID trước mọi thao tác đóng/gắn
Chỉ thao tác khi TẤT CẢ đúng:
1. PID có trong `od.pid` của một TK spike (hoặc là con cháu của PID đó, xác nhận bằng PPID + thời điểm tạo sau cha).
2. Tiến trình còn sống, thời điểm tạo khớp `od.pid` (chống PID bị tái dùng).
3. Đường dẫn exe nằm dưới `<root>\engines\` (hoặc thư mục build app giả).
4. Không phải tiến trình hiện tại / cha của nó.
Sai bất kỳ điều nào → từ chối, ghi `REFUSE pid=… reason=…`, không thử cách khác.

## 4. Đóng
- Thứ tự: WM_CLOSE tới cửa sổ chính của TK → chờ (≤ 10 s) → nếu vẫn sống và người dùng chọn ép: `Process.Kill(entireProcessTree:false)`
  từng PID đã chốt (lá trước, gốc sau). Không dùng `Kill(true)` trên PID chưa chốt từng con.
- CẤM: `taskkill /IM`, `taskkill /F` theo tên, `Stop-Process -Name`, `Get-Process X | Stop-Process`, đóng mọi cửa sổ cùng class.
- Trong lệnh shell thủ công: chỉ `Stop-Process -Id <pid>` với PID vừa lấy từ `od.pid` và đã kiểm StartTime trong CÙNG lệnh.

## 5. Dò cửa sổ
- Chỉ `EnumWindows` rồi lọc theo PID thuộc cây đã chốt. Không gửi tin nhắn/phím vào cửa sổ không thuộc cây.
- Tiêu đề cửa sổ chỉ đưa qua bộ làm sạch (count + shape + brand, xem `docs/S0-SPEC.md` §3); không log tiêu đề thô.
- Gắn kiểu "dán": owner (`GWLP_HWNDPARENT`) + `SetWindowPos`, KHÔNG `SetParent` (mất focus/IME với Electron/Qt).

## 6. Review checklist (cho người soát)
- [ ] Có chỗ nào đóng/kill theo tên hay theo class? → chặn
- [ ] Mọi đường đóng đi qua chốt PID §3? → nếu không, chặn
- [ ] Môi trường con gỡ đủ 4 tiền tố? Biến hồ sơ trỏ dưới `<root>`?
- [ ] Telegram luôn có `-workdir`? Exe không bao giờ từ `%APPDATA%\Telegram Desktop`?
- [ ] Log có tiêu đề thô/URL đầy đủ/tên file/nội dung thông báo? → chặn
- [ ] Test/selftest dùng gốc tạm (`OMNIDOCK_SPIKE_ROOT`), không đụng `%LOCALAPPDATA%\OmniDock-Spike` thật?
