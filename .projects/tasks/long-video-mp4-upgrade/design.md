# Design: Nâng cấp VideoDownloader cho video/phim dài 1–2 tiếng (Mọi website → MP4 chất lượng gốc)

## 1. Kiến trúc & Danh sách file thay đổi

Giữ nguyên kiến trúc gọn nhẹ **ASP.NET Core .NET 10 Minimal API + Static Web UI**, không thêm database hay abstraction thừa; chỉ tách đúng 2 phần có trách nhiệm rõ ràng (validate URL chống SSRF và dọn file nền) để dễ đọc và dễ viết unit test.

| File | Hành động | Trách nhiệm |
| :--- | :--- | :--- |
| `src/VideoDownloader.Web/Options/DownloadOptions.cs` | Tạo mới | POCO cấu hình bind từ `appsettings.json` (`Download`), có hằng số tên section và giá trị mặc định an toàn. |
| `src/VideoDownloader.Web/Services/UrlValidationService.cs` | Tạo mới | Validate URL đa nền tảng/website bất kỳ (`http`/`https`), chặn SSRF (scheme nguy hiểm, `localhost`, IP private/loopback/link-local IPv4 & IPv6), tự nhận diện tên nền tảng/domain. |
| `src/VideoDownloader.Web/Models/VideoModels.cs` | Sửa | Bổ sung `DownloadJobStates` (const tránh magic string, thêm `Cancelled`), giữ nguyên toàn bộ field JSON hiện có để bảo toàn tương thích ngược. |
| `src/VideoDownloader.Web/Services/VideoDownloadService.cs` | Sửa | Tích hợp `IOptions<DownloadOptions>`, `UrlValidationService`, `SemaphoreSlim` giới hạn tải đồng thời, `CancellationTokenSource` hủy job thật, cấu hình `yt-dlp` cho video dài 1–2h (resume/retry/fragment/MP4 remux), thông báo lỗi tiếng Việt (DRM/login), và hàm dọn file quá hạn. |
| `src/VideoDownloader.Web/Services/DownloadCleanupBackgroundService.cs` | Tạo mới | `BackgroundService` dọn thư mục rác khi app khởi động và định kỳ xóa job/file quá hạn TTL. |
| `src/VideoDownloader.Web/Program.cs` | Sửa | Đăng ký `DownloadOptions`, `DownloadCleanupBackgroundService`; thêm `POST /api/downloads/{jobId}/cancel` và `GET /health`. |
| `src/VideoDownloader.Web/appsettings.json` | Sửa | Thêm cấu hình mặc định cho section `Download`. |
| `src/VideoDownloader.Web/wwwroot/index.html` | Sửa | Cập nhật tiêu đề, badge, placeholder sang hỗ trợ **mọi nền tảng & website có video** (MP4 chất lượng gốc). |
| `src/VideoDownloader.Web/wwwroot/app.js` | Sửa | Bổ sung xử lý nút **Hủy** (`POST /api/downloads/{jobId}/cancel`), trạng thái `Cancelled`, badge nền tảng động, bỏ chữ hardcode "YouTube hoặc TikTok". |
| `src/VideoDownloader.Web/wwwroot/styles.css` | Sửa | Bổ sung style badge mặc định cho website bất kỳ và nút Hủy (`btn-warning` / `btn-secondary`). |

---

## 2. Sơ đồ luồng xử lý (Sequence Diagram)

```mermaid
sequenceDiagram
    participant U as User (Browser)
    participant API as Minimal API (Program.cs)
    participant VAL as UrlValidationService
    participant SVC as VideoDownloadService
    participant YT as yt-dlp + FFmpeg
    participant BG as CleanupBackgroundService

    U->>API: POST /api/downloads { url, qualityId: "best" }
    API->>VAL: ValidateUrl(url)
    alt URL không hợp lệ hoặc SSRF (localhost / IP private)
        VAL-->>API: Invalid + thông báo lỗi tiếng Việt
        API-->>U: 400 Bad Request
    else URL hợp lệ (Mọi website / stream)
        VAL-->>API: Valid + Platform/Domain
        API->>SVC: StartDownload(req)
        SVC-->>API: 202 Accepted (JobId, State = Queued)
        API-->>U: 202 Accepted

        SVC->>SVC: Chờ SemaphoreSlim (MaxConcurrentDownloads)
        SVC->>YT: RunVideoDownload (Continue, Retries, FragmentRetries, Remux MP4, ct)
        loop Polling mỗi 1.2s
            U->>API: GET /api/downloads
            API-->>U: Progress %, Speed, ETA, State
        end

        alt User bấm Hủy giữa chừng
            U->>API: POST /api/downloads/{jobId}/cancel
            API->>SVC: CancelJob(jobId)
            SVC->>YT: cts.Cancel() → dừng tiến trình ngay
            SVC->>SVC: Xóa thư mục tạm (.part, .ytdl), State = Cancelled
            API-->>U: 200 OK (Job Cancelled)
        else Tải & ghép MP4 hoàn tất
            YT-->>SVC: Output .mp4
            SVC->>SVC: Lưu đường dẫn, FileSizeBytes, State = Completed
            U->>API: GET /api/downloads/{jobId}/file
            API-->>U: Stream .mp4 (enableRangeProcessing: true)
        end
    end

    loop Định kỳ (CleanupIntervalMinutes)
        BG->>SVC: CleanupExpiredJobs(FileRetentionHours)
        SVC->>SVC: Xóa job & thư mục quá hạn TTL
    end
```

---

## 3. Cấu hình (`appsettings.json` & `DownloadOptions`)

Bổ sung section `Download` vào `src/VideoDownloader.Web/appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Download": {
    "DownloadsDirectory": "downloads",
    "MaxConcurrentDownloads": 2,
    "FileRetentionHours": 24,
    "CleanupIntervalMinutes": 30,
    "Retries": 10,
    "FragmentRetries": 10,
    "ConcurrentFragments": 4,
    "UserAgent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"
  }
}
```

- `DownloadsDirectory`: Đường dẫn tương đối theo `ContentRootPath` (hoặc tuyệt đối nếu user cấu hình ổ đĩa dung lượng lớn).
- `MaxConcurrentDownloads`: Tối đa `2` tác vụ chạy song song (tác vụ thứ 3 giữ trạng thái `Queued` chờ đến lượt).
- `FileRetentionHours`: Tự động xóa file đã hoàn tất/thất bại/hủy sau `24` giờ để không đầy ổ đĩa khi tải nhiều phim dài.

---

## 4. API Contract (Bảo toàn 100% API hiện có)

| Method & Route | Trạng thái | Request / Response |
| :--- | :--- | :--- |
| `GET /health` | **Mới** | `200 OK` `{ "status": "ok", "timestampUtc": "..." }` |
| `GET /api/tools/status` | Giữ nguyên | `200 OK` `ToolsStatusResponse` |
| `POST /api/tools/install` | Giữ nguyên | `200 OK` `ToolsStatusResponse` / `500` |
| `POST /api/video/info` | Giữ nguyên contract | `200 OK` `VideoInfoResponse` / `400` (URL lỗi/SSRF) / `500` (lỗi tiếng Việt rõ cho DRM/login/không thấy video) |
| `POST /api/downloads` | Giữ nguyên contract | `202 Accepted` `DownloadJobStatus` / `400` |
| `GET /api/downloads` | Giữ nguyên contract | `200 OK` `IReadOnlyList<DownloadJobStatus>` |
| `GET /api/downloads/{jobId}` | Giữ nguyên contract | `200 OK` `DownloadJobStatus` / `404` |
| `POST /api/downloads/{jobId}/cancel` | **Mới** | `200 OK` `DownloadJobStatus` (đã chuyển `Cancelled`) / `404` (không tìm thấy) / `409 Conflict` (job đã kết thúc không thể hủy) |
| `GET /api/downloads/{jobId}/file` | Giữ nguyên | Stream file từ đĩa với `enableRangeProcessing: true` / `404` |
| `DELETE /api/downloads/{jobId}` | Giữ nguyên contract, **nâng cấp hành vi** | Tự động hủy `CancellationTokenSource` nếu job đang chạy rồi xóa thư mục tạm, trả `204 No Content`. |

---

## 5. Chiến lược kỹ thuật chi tiết

### 5.1. Universal URL & Chống SSRF (`UrlValidationService`)
- Chỉ chấp nhận scheme `http` hoặc `https` có `Host` hợp lệ.
- Chặn tên miền nội bộ: `localhost`, `*.localhost`, `*.local`, `*.internal`.
- Nếu `Host` là địa chỉ IP (IPv4/IPv6): chặn loopback (`127.0.0.0/8`, `::1`), private (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`), link-local (`169.254.0.0/16`, `fe80::/10`), unspecified (`0.0.0.0`, `::`), multicast.
- Tự nhận diện `Platform` thân thiện:
  - Các nền tảng phổ biến (YouTube, TikTok, Facebook, Instagram, Vimeo, Dailymotion, Twitch, X/Twitter, Bilibili, Reddit...) → hiển thị tên nền tảng.
  - Link kết thúc bằng `.m3u8`, `.mpd`, `.mp4`, `.webm`, `.mkv` → hiển thị `Direct Stream`.
  - Website bất kỳ khác → hiển thị domain gốc (VD: `example.com`) để user biết rõ nguồn đang tải.

### 5.2. Chất lượng gốc `.mp4` & Tối ưu video dài (1–2 tiếng)
- **Format Selector (`GetFormatSelector`):**
  - Mặc định `best`: `bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best` → ưu tiên chọn đúng stream gốc MP4/M4A chất lượng cao nhất để `FFmpeg` **remux tức thì không re-encode**; nếu nguồn chỉ có WebM/HLS/DASH vẫn lấy bản nét nhất rồi đóng gói sang `.mp4`.
  - Các mức độ phân giải (`2160`, `1440`, `1080`, `720`): `bestvideo[height<=H][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=H]+bestaudio/best[height<=H]/best`.
- **Cờ `yt-dlp` trong `OptionSet`:**
  - `NoPlaylist = true` (tránh tải nhầm cả playlist dài).
  - `Continue = true` (hỗ trợ tiếp tục phần đã tải khi rớt mạng).
  - `Retries = _options.Retries` (`10`), `FragmentRetries = _options.FragmentRetries` (`10`).
  - `ConcurrentFragments = _options.ConcurrentFragments` (`4` — tăng tốc rõ rệt khi tải phim HLS `.m3u8` dài 1–2 tiếng).
  - `WindowsFilenames = true` (sanitize tên file tự động, tránh ký tự đặc biệt gây lỗi Windows/Linux).
  - `MergeOutputFormat = DownloadMergeFormat.Mp4`.
  - Truyền `UserAgent` và `Referer` (origin của URL) qua `AddCustomOption` để trang web lạ không chặn request từ generic extractor.
- **Chuẩn hóa lỗi tiếng Việt (`FormatFriendlyError`):**
  - Nhận diện các chuỗi lỗi phổ biến của `yt-dlp` (`DRM`, `Unsupported URL`, `Sign in` / `login` / `cookies`, `Private video`, `HTTP Error 403/404`) và trả câu giải thích tiếng Việt dễ hiểu cho người dùng cuối.

### 5.3. Concurrency, Cancel & Auto-Cleanup
- **Concurrency:** `SemaphoreSlim(_options.MaxConcurrentDownloads, _options.MaxConcurrentDownloads)`. Job chờ ở `await _concurrencyGate.WaitAsync(cts.Token)` với `State = "Queued"` — nếu user hủy lúc đang xếp hàng, job lập tức thoát và không chiếm slot.
- **Cancel:** Lưu `CancellationTokenSource` trong `_jobCts[jobId]`. Khi gọi `CancelJob` hoặc `DeleteJob`, gọi `cts.Cancel()`, truyền `cts.Token` trực tiếp vào `RunVideoDataFetch` / `RunVideoDownload` / `RunAudioDownload` của `YoutubeDLSharp` (thư viện sẽ kill process `yt-dlp` khi token bị cancel). Trong block `catch (OperationCanceledException)` đặt `State = "Cancelled"` và xóa sạch `jobDir` (bao gồm `.part`, `.ytdl`).
- **Auto-Cleanup (`DownloadCleanupBackgroundService`):**
  - Lúc khởi động: xóa mọi thư mục con còn sót trong `downloads/` (vì danh sách job hiện lưu in-memory nên thư mục từ phiên chạy trước là rác mồ côi).
  - Định kỳ mỗi `CleanupIntervalMinutes`: xóa các job đã kết thúc (`Completed`, `Failed`, `Cancelled`) có tuổi vượt quá `FileRetentionHours` cùng thư mục tương ứng.

---

## 6. Thiết kế giao diện đơn giản (`wwwroot/`)
- **Đơn giản tối đa — thao tác 1 chạm:**
  - Tiêu đề & mô tả: nhấn mạnh hỗ trợ **mọi nền tảng & website có video** (phim/video dài 1–2 tiếng → xuất **`.mp4` chất lượng gốc**).
  - Ô dán link với placeholder mở rộng: `Dán link video từ bất kỳ website nào (YouTube, Facebook, TikTok, Vimeo, link phim/stream .m3u8...)`.
  - Giữ 2 nút rõ ràng: **Tải nhanh bản nét nhất (MP4)** và **Phân tích video** (nếu user muốn xem thời lượng/chọn độ phân giải).
- **Quản lý danh sách tác vụ:**
  - Job đang ở trạng thái hoạt động (`Queued`, `PreparingTools`, `Downloading`, `Processing`) hiển thị nút **Hủy** cạnh nút **Xóa**.
  - Job `Completed` hiển thị nút **Lưu về máy** (kèm dung lượng file) và nút **Xóa**.
  - Job `Cancelled` hiển thị nhãn **Đã hủy** rõ ràng; dừng polling khi không còn job hoạt động.
