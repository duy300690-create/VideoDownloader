---
name: test
description: Viết và chạy automated tests cùng checklist kiểm thử thực tế cho video dài, lưu kết quả vào `.projects/tasks/{task_name}/test-report.md`.
---

# Skill 04: Test

## Parameters
- `task_name` (bắt buộc, string): Tên task cần kiểm thử.

## Workflow
1. Đọc `Done Criteria` trong `.projects/tasks/{task_name}/plan.md` và API/luồng trong `design.md`.
2. **Automated Test (`dotnet test`):**
   - Tạo/cập nhật project `tests/VideoDownloader.Tests` (xUnit).
   - Viết unit test đặt tên `MethodName_Condition_ExpectedResult` cho:
     - Validate URL (hợp lệ đa nền tảng, sai định dạng, chặn SSRF/local IP).
     - Chọn format selector ưu tiên chất lượng gốc `.mp4`.
     - Quản lý vòng đời job, giới hạn concurrency, hủy job (`CancellationToken`) và dọn thư mục tạm.
   - Chạy `dotnet test` và đảm bảo pass 100%.
3. **Checklist kiểm thử thực tế (Manual / E2E Verify):**
   - Link video ngắn (kiểm tra nhanh luồng tải + phát `.mp4` có đủ hình & tiếng).
   - Link video/chương trình dài (1–2 tiếng): kiểm tra hiển thị tiến độ/tốc độ/ETA, chất lượng đầu ra khớp bản gốc, tải file về máy mượt (hỗ trợ Range/resume).
   - Case lỗi & biên: link sai/chết, bấm **Hủy** giữa chừng (xác minh tiến trình `yt-dlp` dừng và file `.part` bị xóa).
4. Ghi kết quả vào `.projects/tasks/{task_name}/test-report.md`. Nếu có lỗi, quay lại bước `dev` để sửa; nếu đạt hết, chuyển sang skill `deploy`.
