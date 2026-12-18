# VideoDownloader (.NET 10)

Ứng dụng ASP.NET Core Web App hỗ trợ tải video chất lượng cao từ **YouTube** (4K / 2K / 1080p / 720p / MP3) và **TikTok** (HD không logo).

## Cấu trúc Solution

- `VideoDownloader.slnx` — Solution .NET trùng tên thư mục `VideoDownloader`
- `src/VideoDownloader.Web` — ASP.NET Core Web App (Minimal API + giao diện Web UI)
  - `Services/ToolManagerService.cs` — Tự động tìm hoặc tải `yt-dlp` và `FFmpeg`
  - `Services/VideoDownloadService.cs` — Phân tích link YouTube/TikTok, chọn độ phân giải cao nhất, ghép video + âm thanh MP4 hoặc xuất MP3

## Cách chạy

```powershell
cd d:\IT\Projects\VideoDownloader
dotnet run --project src/VideoDownloader.Web
```

Mở đường dẫn hiển thị trên terminal (mặc định `http://localhost:5000` hoặc cổng ASP.NET Core sinh ra), dán link YouTube hoặc TikTok để tải.

> Lần đầu sử dụng, ứng dụng sẽ tự động tải `yt-dlp.exe` và `ffmpeg.exe` vào thư mục `src/VideoDownloader.Web/tools/` nếu máy chưa cài sẵn trong `PATH`.
