# Plan: Nâng cấp VideoDownloader cho video/phim dài 1–2 tiếng (Mọi nền tảng & Website → MP4 chất lượng gốc)

## 1. Bài toán & Mục tiêu (User Story)
- **Người dùng:** Người xem phim hoặc chương trình video thời lượng dài (**1–2 tiếng**) trên trình duyệt web.
- **Vấn đề:** Khi đang xem phải tạm dừng ra ngoài, lúc quay lại trang web tự reload khiến không thể xem tiếp đoạn đang dở (mất vị trí, hết phiên phát hoặc phải tải lại từ đầu).
- **Mục tiêu:** Dán đường link từ **bất kỳ nền tảng hoặc website nào có chứa video** (không bó gọn trong YouTube, Facebook, TikTok) vào web app đơn giản → hệ thống tải về file **`.mp4` chất lượng cao nhất / ngang bằng chất lượng gốc** để người dùng lưu máy và xem offline chủ động, không bị gián đoạn.

## 2. Khảo sát hiện trạng repo (`d:\IT\Projects\VideoDownloader`)
- **Đã có (`src/VideoDownloader.Web`):**
  - Nền tảng ASP.NET Core .NET 10 Minimal API + `YoutubeDLSharp` (`yt-dlp` + `FFmpeg` tự động cài đặt qua `ToolManagerService`).
  - Các endpoint cơ bản: `/api/tools/status`, `/api/tools/install`, `/api/video/info`, `/api/downloads` (POST/GET/DELETE), `/api/downloads/{jobId}/file` (đã có `enableRangeProcessing: true`).
  - Giao diện web tĩnh tại `wwwroot/` (`index.html`, `app.js`, `styles.css`) có sẵn luồng phân tích link, nút tải nhanh, hiển thị danh sách job.
- **Còn thiếu / Cần nâng cấp:**
  1. **Khóa cứng nền tảng ở cả Backend & Frontend:** `ValidateUrl` chỉ cho phép `YouTube` và `TikTok`; `BuildQualityOptions` và `GetFormatSelector` chỉ xử lý 2 nền tảng này; `index.html`/`app.js` đang hardcode nhãn, placeholder và CSS badge cho YouTube/TikTok.
  2. **Thiếu hỗ trợ trang web bất kỳ & xử lý lỗi thân thiện:** Chưa cấu hình `User-Agent`/`Referer` cho trang web lạ (generic extractor) hoặc link stream trực tiếp (`.mp4`, `.m3u8`, `.mpd`); chưa chuẩn hóa thông báo lỗi tiếng Việt dễ hiểu khi gặp trang có DRM, yêu cầu đăng nhập hoặc không tìm thấy video.
  3. **Thiếu bảo vệ chống SSRF khi mở rộng URL:** Chưa chặn các scheme nguy hiểm (`file://`, `ftp://`, `javascript:`) và địa chỉ mạng nội bộ (`localhost`, `127.0.0.1`, `::1`, dải IP private `10.x`, `172.16–31.x`, `192.168.x`, link-local `169.254.x`).
  4. **Thiếu tối ưu cho video dài 1–2 tiếng (file nặng nhiều GB):**
     - Chưa bật cơ chế resume & retry (`--continue`, `--retries`, `--fragment-retries`) để chịu rớt mạng tạm thời.
     - Chưa tối ưu tải song song phân đoạn (`--concurrent-fragments`) cho stream HLS/DASH dài.
     - Chưa tối ưu chiến lược ghép `.mp4` ưu tiên remux không re-encode (tránh tốn hàng chục phút CPU) và sanitize tên file an toàn cho Windows/Linux.
  5. **Thiếu quản lý cấu hình tập trung:** Chưa có section cấu hình trong `appsettings.json` + `IOptions<DownloadOptions>` (giới hạn tải đồng thời, TTL tự dọn file, số lần retry, thư mục lưu).
  6. **Thiếu quản lý vòng đời tác vụ & tài nguyên:**
     - Chưa giới hạn số job tải đồng thời (`SemaphoreSlim`) → dễ nghẽn mạng và ổ đĩa khi tải nhiều phim dài cùng lúc.
     - Chưa gắn `CancellationTokenSource` cho từng job → khi xóa/hủy job, tiến trình `yt-dlp`/`ffmpeg` vẫn chạy ngầm và để lại file rác (`.part`, `.ytdl`).
     - Chưa có endpoint hủy tải riêng (`POST /api/downloads/{jobId}/cancel`) và nút **Hủy** + trạng thái `Cancelled` trên UI.
     - Chưa có dịch vụ nền (`BackgroundService`) tự động dọn thư mục file đã tải quá hạn (TTL) và dọn file dở dang khi app khởi động lại.
  7. **Thiếu kiểm thử tự động & đóng gói triển khai:** Chưa có project `tests/VideoDownloader.Tests` (xUnit), chưa có endpoint `/health`, chưa có cấu hình đóng gói (`dotnet publish` / `Dockerfile`).

## 3. Phạm vi (Scope)
### In-Scope (Làm)
1. **Hỗ trợ tải video trên mọi nền tảng & website có chứa video (Universal URL + Bảo mật):**
   - Bỏ hoàn toàn giới hạn nền tảng (không bó gọn trong YouTube, Facebook, TikTok).
   - Cho phép mọi link `http://`/`https://` hợp lệ: 1.000+ nền tảng `yt-dlp` hỗ trợ, **bất kỳ website nào có nhúng video** (generic extractor kèm `User-Agent`/`Referer` phù hợp), và **link video/stream trực tiếp** (`.mp4`, HLS `.m3u8`, DASH `.mpd`).
   - Tự động nhận diện tên nền tảng/domain để hiển thị trên UI; chặn scheme nguy hiểm và địa chỉ mạng nội bộ (SSRF).
2. **Tối ưu tải video dài 1–2 tiếng chất lượng gốc `.mp4`:**
   - Mặc định chọn chất lượng cao nhất ngang bản gốc và ghép/remux sang `.mp4` (ưu tiên không re-encode).
   - Bật cơ chế resume & retry khi mạng chập chờn (`Continue`, `Retries`, `FragmentRetries`, `ConcurrentFragments`, `NoPlaylist = true`).
   - Sanitize tên file đầu ra, tránh ký tự lỗi hệ điều hành.
3. **Quản lý tác vụ, cấu hình & tài nguyên an toàn:**
   - Đưa tham số cấu hình vào `appsettings.json` qua `IOptions<DownloadOptions>`.
   - Giới hạn số job tải đồng thời bằng `SemaphoreSlim` (mặc định `2`).
   - Bổ sung `CancellationTokenSource` theo từng `JobId` + endpoint hủy tải (`POST /api/downloads/{jobId}/cancel`) để dừng thật `yt-dlp`/`ffmpeg`, chuyển trạng thái `Cancelled` và xóa sạch file tạm.
   - Thêm `BackgroundService` tự động dọn các file đã tải quá hạn (TTL mặc định `24` giờ) và dọn thư mục mồ côi khi khởi động.
4. **Cập nhật giao diện đơn giản (`wwwroot/`):**
   - Cập nhật tiêu đề, mô tả, placeholder cho mọi website có video (không chỉ YouTube/TikTok).
   - Giữ trải nghiệm tối giản: dán link → **Tải nhanh bản nét nhất (MP4)** 1 chạm, hoặc **Phân tích video** để xem thông tin/chọn độ phân giải.
   - Bổ sung nút **Hủy** cho tác vụ đang chạy/chờ và hiển thị rõ trạng thái `Queued / PreparingTools / Downloading / Processing / Completed / Cancelled / Failed`.
5. **Kiểm thử & Triển khai:**
   - Thêm project `tests/VideoDownloader.Tests` (xUnit) kiểm thử unit cho URL validation/SSRF, format selector, quản lý vòng đời job & hủy tải.
   - Thêm endpoint `/health`, `Dockerfile` (tùy chọn) và hướng dẫn đóng gói/chạy Release (`deploy-guide.md`).

### Out-of-Scope (Không làm ở đợt này)
- Không xây dựng hệ thống đăng nhập, phân quyền người dùng hay database (EF Core).
- Không tải hàng loạt cả playlist/kênh cùng lúc.
- Không vượt DRM (Netflix, Disney+, v.v.) hay vượt CAPTCHA/tường đăng nhập có bản quyền.

## 4. Rủi ro kỹ thuật & Giả định
- **Dung lượng lớn (2–10 GB cho phim 1–2 tiếng):** Stream trực tiếp từ ổ đĩa với `enableRangeProcessing: true`, không nạp vào RAM; bật TTL tự dọn tránh đầy ổ đĩa.
- **Website lạ chặn bot hoặc nhúng player phức tạp:** Giảm thiểu bằng `User-Agent`/`Referer` hợp lệ trên `yt-dlp`; nếu trang dùng DRM hoặc yêu cầu đăng nhập thì trả thông báo tiếng Việt rõ ràng.
- **Codec không tương thích MP4 (VP9/AV1/Opus):** Ưu tiên chọn stream tương thích tốt hoặc remux không re-encode để giữ chất lượng gốc và tốc độ ghép nhanh.
- **Mạng rớt giữa chừng:** Giảm thiểu bằng `continue`, `retries`, `fragment-retries` của `yt-dlp`.
- **Giả định:** Môi trường chạy có kết nối internet để `yt-dlp` tải video và lần đầu tải binary `yt-dlp`/`ffmpeg` (hoặc cài sẵn trong container/máy chủ).

## 5. Lộ trình thực thi 5 giai đoạn
1. **Plan (hiện tại):** Chốt yêu cầu, phạm vi và `Done Criteria` trong `plan.md` → *verify: user duyệt*.
2. **Design:** Thiết kế kiến trúc, sơ đồ Mermaid, API contract, cấu hình `DownloadOptions`, chiến lược `yt-dlp`/`FFmpeg` và UI vào `design.md` → *verify: user duyệt*.
3. **Dev:** Triển khai code Backend (.NET 10) + Frontend (`wwwroot/`) theo `design.md` và bộ rules → *verify: `dotnet build` pass 0 lỗi*.
4. **Test:** Tạo `tests/VideoDownloader.Tests`, chạy `dotnet test` + kiểm thử thực tế với video ngắn/dài/website khác nhau & case hủy tải → *verify: `test-report.md` pass 100%*.
5. **Deploy:** Build Release / cấu hình `Dockerfile` + `/health`, viết hướng dẫn vận hành vào `deploy-guide.md` → *verify: ứng dụng khởi động sạch ở bản Release*.

## 6. Tiêu chí hoàn thành (Done Criteria)
- [ ] Dán và tải được video từ **mọi nền tảng hoặc website bất kỳ có chứa video** (không bó gọn trong YT/FB/TT, bao gồm cả trang web có video nhúng hoặc link stream `.m3u8`/`.mp4`); chặn được link sai định dạng và link nội bộ (`localhost`, `127.0.0.1`, `192.168.x.x`, `file://`).
- [ ] Tải video mặc định ra file `.mp4` chất lượng cao nhất ngang bản gốc, có đủ hình + tiếng, ưu tiên remux nhanh không re-encode.
- [ ] Tác vụ tải hiển thị tiến độ (%, tốc độ, ETA); bấm **Hủy** dừng được tiến trình `yt-dlp`/`ffmpeg` và xóa sạch file tạm (`.part`, `.ytdl`).
- [ ] Số lượng tải đồng thời và thời gian tự dọn file (TTL) được cấu hình qua `appsettings.json` (`IOptions<DownloadOptions>`) và hoạt động đúng.
- [ ] `dotnet build` và `dotnet test` pass 100%, không phá vỡ các API hiện có (`/api/tools/*`, `/api/video/info`, `/api/downloads/*`).
- [ ] Đóng gói chạy được ở chế độ Release, có endpoint `/health` và tài liệu hướng dẫn triển khai rõ ràng.
