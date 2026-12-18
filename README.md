# VideoDownloader (.NET 10)

Ứng dụng ASP.NET Core Web App đơn giản giúp tải video/phim thời lượng dài (**1–2 tiếng**) từ **mọi nền tảng và bất kỳ website nào có chứa video** (YouTube, Facebook, TikTok, Vimeo, trang web có trình phát nhúng, link stream `.m3u8`/`.mpd`/`.mp4`...) về máy dưới dạng **`.mp4` chất lượng cao nhất ngang bản gốc** để xem offline chủ động, không lo reload.

## Tính năng chính

- **Hỗ trợ đa nền tảng & mọi website:** Không giới hạn YouTube/TikTok; tự nhận diện nguồn video và chặn SSRF (`localhost`, IP mạng nội bộ, scheme nguy hiểm).
- **Tối ưu cho video dài 1–2 tiếng:** Tự động bật `continue`, `retries`, `fragment-retries`, tải song song phân đoạn (`concurrent-fragments`) và ưu tiên **remux `.mp4` không re-encode** giữ nguyên chất lượng gốc.
- **Quản lý tác vụ an toàn:** Giới hạn tải đồng thời (`SemaphoreSlim`), nút **Hủy** dừng thật tiến trình `yt-dlp`/`FFmpeg` và xóa sạch file tạm (`.part`), stream file về trình duyệt hỗ trợ `Range` (resume tải & tua mượt), tự động dọn file quá hạn TTL (`24` giờ).

## Cấu trúc Solution

- `VideoDownloader.slnx` — Solution .NET 10
- `src/VideoDownloader.Web` — ASP.NET Core Minimal API + giao diện Web UI (`wwwroot/`)
  - `Options/DownloadOptions.cs` — Cấu hình tải video & TTL dọn đĩa (`appsettings.json`)
  - `Services/UrlValidationService.cs` — Kiểm tra URL mọi website & chống SSRF
  - `Services/ToolManagerService.cs` — Tự động tìm hoặc tải `yt-dlp` và `FFmpeg`
  - `Services/VideoDownloadService.cs` — Phân tích link, tải video dài `.mp4`, hủy tác vụ & dọn dẹp
  - `Services/DownloadCleanupBackgroundService.cs` — Dịch vụ nền tự dọn file rác & quá hạn
- `tests/VideoDownloader.Tests` — Unit tests (xUnit)
- `Dockerfile` — Đóng gói đa tầng tích hợp sẵn `FFmpeg` và `yt-dlp`

## Cách chạy

```powershell
cd d:\IT\Projects\VideoDownloader
dotnet run --project src/VideoDownloader.Web
```

Chạy kiểm thử tự động:

```powershell
dotnet test VideoDownloader.slnx
```

Đóng gói Release hoặc chạy Docker xem chi tiết tại [.projects/tasks/long-video-mp4-upgrade/deploy-guide.md](.projects/tasks/long-video-mp4-upgrade/deploy-guide.md).

> Lần đầu chạy trực tiếp trên máy (không qua Docker), ứng dụng sẽ tự động tải `yt-dlp` và `FFmpeg` vào thư mục `src/VideoDownloader.Web/tools/` nếu máy chưa cài sẵn trong `PATH`.
