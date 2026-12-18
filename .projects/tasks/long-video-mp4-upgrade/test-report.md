# Test Report: Nâng cấp VideoDownloader cho video/phim dài 1–2 tiếng

## 1. Kết quả Automated Tests (`dotnet test`)

- **Lệnh chạy:** `dotnet test VideoDownloader.slnx --verbosity normal`
- **Build:** `0 Warning(s), 0 Error(s)`
- **Tổng số test case:** `42`
- **Kết quả:** **42 Passed / 0 Failed / 0 Skipped** (thời gian chạy: `0.92s`)

### Chi tiết các nhóm test đã kiểm chứng
| Test Class | Nhóm kịch bản | Số case | Trạng thái |
| :--- | :--- | :---: | :---: |
| `UrlValidationServiceTests` | URL công khai đa nền tảng & website bất kỳ (YouTube, TikTok, Facebook, Vimeo, Dailymotion, custom domain, `.m3u8`, `.mp4`) | 10 | Pass |
| `UrlValidationServiceTests` | URL rỗng, sai định dạng, scheme nguy hiểm (`file://`, `ftp://`, `javascript:`) | 7 | Pass |
| `UrlValidationServiceTests` | Chặn SSRF (`localhost`, `*.localhost`, `127.0.0.1`, `10.x`, `172.16.x`, `192.168.x`, `169.254.x`, `::1`, `fc00::/7`, host nội bộ, `.local`) | 11 | Pass |
| `VideoDownloadServiceTests` | `GetFormatSelector` ưu tiên chất lượng cao nhất tương thích remux `.mp4` (mặc định `best`, `2160`, `1080`, `720`, rỗng) | 6 | Pass |
| `VideoDownloadServiceTests` | `FormatFriendlyError` chuẩn hóa thông báo tiếng Việt cho lỗi DRM, yêu cầu đăng nhập, Unsupported URL | 3 | Pass |
| `VideoDownloadServiceTests` | Chặn SSRF ở `StartDownload`, hủy job (`NotFound`, `Cancelled`, `AlreadyFinished`), dọn thư mục mồ côi & dọn job quá hạn TTL | 5 | Pass |

---

## 2. Checklist kiểm thử thực tế (Manual / E2E Verify)

Khi chạy ứng dụng (`dotnet run --project src/VideoDownloader.Web`), thực hiện kiểm thử thủ công theo danh sách sau để xác minh môi trường thực tế:

- [ ] **Kiểm tra công cụ & sức khỏe:** Truy cập `GET /health` trả `200 OK`; banner công cụ hiển thị `yt-dlp và FFmpeg đã sẵn sàng`.
- [ ] **Video ngắn (kiểm tra nhanh):** Dán 1 link video bất kỳ (YouTube / Facebook / Vimeo / trang web có `<video>` hoặc `.m3u8`) → bấm **Tải nhanh MP4 nét nhất** → tải về mở xem có đủ hình & tiếng.
- [ ] **Video / phim dài (1–2 tiếng):** Dán link video dài → kiểm tra hiển thị liên tục tiến độ `%`, tốc độ, `ETA` → tải về kiểm tra độ phân giải khớp bản gốc và hỗ trợ tua mượt khi phát offline.
- [ ] **Hủy tác vụ giữa chừng:** Trong lúc đang tải video dài, bấm nút **Hủy** → trạng thái chuyển ngay sang **Đã hủy**, tiến trình `yt-dlp` dừng và thư mục con trong `src/VideoDownloader.Web/downloads/` bị xóa sạch (không còn file `.part`).
- [ ] **Case lỗi & bảo mật:** Dán `http://127.0.0.1/test.mp4` hoặc `file:///C:/test.mp4` → trả lỗi tiếng Việt chặn địa chỉ nội bộ/scheme không hợp lệ.

---

## 3. Kết luận
- Toàn bộ automated tests đạt **42/42 Pass (100%)**, đáp ứng các tiêu chí kỹ thuật cốt lõi trong `plan.md`.
- Đủ điều kiện chuyển sang **Bước 5 (`Deploy`)**.
