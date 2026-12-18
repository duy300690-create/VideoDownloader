# Deploy Guide: VideoDownloader (.NET 10)

## 1. Kết quả kiểm chứng trước bàn giao
- `dotnet test VideoDownloader.slnx -c Release`: **42/42 Passed** (`0 Failed`, `0 Warning`, `0 Error`).
- `dotnet publish src/VideoDownloader.Web/VideoDownloader.Web.csproj -c Release -o publish`: **Thành công**.
- Smoke test bản Release (`publish/VideoDownloader.Web.dll`):
  - `GET /health` → `200 OK` (`{"status":"ok", ...}`).
  - `GET /api/tools/status` → `200 OK`.
  - `POST /api/downloads` với URL nội bộ (`http://127.0.0.1/test.mp4`) → `400 Bad Request` (chặn SSRF).

---

## 2. Cách 1: Chạy trực tiếp trên Windows / Linux (`dotnet publish`)

### Bước 1: Đóng gói bản Release
```powershell
cd d:\IT\Projects\VideoDownloader
dotnet publish src/VideoDownloader.Web/VideoDownloader.Web.csproj -c Release -o publish
```

### Bước 2: Khởi chạy ứng dụng
```powershell
cd publish
dotnet VideoDownloader.Web.dll --urls "http://0.0.0.0:5000"
```

> **Phụ thuộc `yt-dlp` & `FFmpeg`:** Nếu máy chưa cài sẵn trong `PATH`, mở giao diện web và bấm **Cài đặt tự động** (hoặc hệ thống sẽ tự tải vào thư mục `tools/` ở lần tải video đầu tiên).

---

## 3. Cách 2: Triển khai bằng Docker (Khuyến nghị cho máy chủ)

`Dockerfile` đã tích hợp sẵn **.NET 10 ASP.NET Runtime + `FFmpeg` + `yt-dlp`** và cấu hình `HEALTHCHECK` tại `/health`.

```powershell
# Build image
docker build -t videodownloader:latest .

# Chạy container (mount volume lưu file tải về để không đầy tầng container)
docker run -d `
  --name videodownloader `
  -p 8080:8080 `
  -v videodownloader_data:/app/downloads `
  -e Download__MaxConcurrentDownloads=2 `
  -e Download__FileRetentionHours=24 `
  videodownloader:latest
```

Truy cập trình duyệt tại `http://localhost:8080`.

---

## 4. Cấu hình vận hành & Quản lý dung lượng ổ đĩa

Mọi tham số có thể tùy chỉnh trong `appsettings.json` hoặc qua biến môi trường (dùng dấu `__`):

| Biến môi trường | Mặc định | Ý nghĩa |
| :--- | :--- | :--- |
| `Download__DownloadsDirectory` | `downloads` | Thư mục lưu video tải về (nên trỏ tới ổ đĩa còn nhiều dung lượng trống khi tải phim 1–2 tiếng). |
| `Download__MaxConcurrentDownloads` | `2` | Giới hạn số video tải song song, tránh nghẽn băng thông và ổ đĩa. |
| `Download__FileRetentionHours` | `24` | Tự động xóa file đã tải sau số giờ cấu hình để không đầy ổ đĩa. |
| `Download__CleanupIntervalMinutes` | `30` | Chu kỳ quét dọn file quá hạn. |
| `Download__Retries` | `10` | Số lần thử lại khi rớt mạng tạm thời. |
| `Download__FragmentRetries` | `10` | Số lần thử lại từng phân đoạn khi tải stream HLS/DASH dài. |
| `Download__ConcurrentFragments` | `4` | Số phân đoạn tải song song cho stream HLS/DASH. |

### Lưu ý vận hành video dài 1–2 tiếng
- Một bộ phim Full HD / 4K dài 1–2 tiếng thường nặng **2–10 GB**; đảm bảo phân vùng chứa `DownloadsDirectory` luôn trống tối thiểu **20–30 GB**.
- Khi ứng dụng khởi động lại, `DownloadCleanupBackgroundService` tự động dọn sạch các thư mục rác mồ côi còn sót từ phiên trước.
- Kiểm tra sức khỏe dịch vụ định kỳ qua `GET /health`.
