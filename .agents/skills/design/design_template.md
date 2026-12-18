# Design: <Tên tính năng / task>

## 1. Kiến trúc & Danh sách file thay đổi
| File | Hành động (Sửa / Tạo mới) | Trách nhiệm |
| :--- | :--- | :--- |
| `<đường dẫn>` | `<Sửa/Tạo mới>` | `<Mô tả ngắn>` |

## 2. Sơ đồ luồng xử lý (Sequence Diagram)
```mermaid
sequenceDiagram
    participant U as User (Browser)
    participant API as ASP.NET Core API
    participant SVC as VideoDownloadService
    participant YT as yt-dlp / FFmpeg
    U->>API: <Luồng chính>
```

## 3. Cấu hình (`appsettings.json` & Options)
- <Các key cấu hình mới và giá trị mặc định>

## 4. API Contract
- <Endpoint, Request, Response, Status Codes — đảm bảo không phá vỡ API hiện có>

## 5. Chiến lược kỹ thuật cho video dài (1–2 tiếng)
- **Format & MP4 Remux:** <Chi tiết selector & merge>
- **Retry / Resume:** <Chi tiết cờ `yt-dlp`>
- **Concurrency & Cancel:** <Cơ chế `SemaphoreSlim` + `CancellationTokenSource`>
- **Cleanup ổ đĩa:** <Cơ chế dọn file tạm & file hết hạn>

## 6. Thiết kế giao diện đơn giản (`wwwroot/`)
- <Thay đổi tối giản giúp user thao tác 1-chạm>
