---
trigger: always_on
---

# Quy tắc kỹ thuật tải Video dài (1–2 tiếng) & Chất lượng MP4

## 1. Chất lượng & Định dạng đầu ra
- **Mặc định chất lượng cao nhất ngang bản gốc** và xuất file **`.mp4`**.
- Khi ghép video + audio (`FFmpeg`), ưu tiên **remux không re-encode** (tránh tốn hàng chục phút CPU cho phim 1–2 tiếng); chỉ fallback chuyển đổi khi container `.mp4` không chứa được codec gốc.
- Luôn truyền `NoPlaylist = true` trừ khi user yêu cầu tải playlist, tránh tải nhầm hàng chục video dài.

## 2. Độ ổn định cho video thời lượng dài (file lớn nhiều GB)
- Bắt buộc cấu hình **resume & retry** (`continue`, `retries`, `fragment-retries`) để chịu được rớt mạng tạm thời khi tải file dài.
- **Không nạp toàn bộ file video vào RAM.** Khi trả file về trình duyệt, luôn stream từ ổ đĩa với `enableRangeProcessing: true` (hỗ trợ resume tải và tua video).
- Giới hạn số lượng job tải đồng thời (mặc định tối đa `2`–`3`, cấu hình được) bằng `SemaphoreSlim` để tránh nghẽn băng thông và ổ đĩa.
- Cập nhật tiến độ (`Progress`, `DownloadSpeed`, `Eta`, `State`) liên tục để người dùng biết tác vụ đang chạy, không bị treo.

## 3. Hủy tác vụ & Quản lý ổ đĩa
- Mỗi `DownloadJob` phải gắn một `CancellationTokenSource` riêng; khi user hủy hoặc xóa job, phải **dừng ngay tiến trình `yt-dlp`/`ffmpeg`** đang chạy và xóa thư mục tạm (`.part`, `.ytdl`, file dở dang).
- Có cơ chế kiểm tra/dọn dẹp tự động các file đã tải quá hạn (TTL cấu hình được, VD: 24h) để không đầy ổ đĩa khi tải nhiều phim dài.

## 4. An toàn đường dẫn & Hỗ trợ đa website (Universal Video URL)
- Hỗ trợ tải video từ **mọi nền tảng và bất kỳ website nào có chứa video** (không bó gọn trong Facebook, YouTube, TikTok) — bao gồm hơn 1.000 trang `yt-dlp` hỗ trợ sẵn, trang web thông thường có thẻ `<video>` / nhúng player (generic extractor), và link stream trực tiếp (`.mp4`, HLS `.m3u8`, DASH `.mpd`).
- Nếu link từ trang web lạ không có extractor riêng, cho phép `yt-dlp` tự động dùng generic extractor kèm `User-Agent`/`Referer` hợp lệ (và trả thông báo tiếng Việt rõ ràng nếu trang đó có DRM hoặc yêu cầu đăng nhập).
- Chặn các scheme nguy hiểm (`file://`, `ftp://`, `javascript:`) và chặn địa chỉ mạng nội bộ (`localhost`, `127.0.0.1`, dải IP private `10.x`, `172.16-31.x`, `192.168.x`) để tránh lỗ hổng SSRF.
- Sanitize tên file đầu ra, tránh ký tự đặc biệt gây lỗi hệ điều hành Windows/Linux.
