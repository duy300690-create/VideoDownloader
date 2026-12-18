---
name: deploy
description: Đóng gói ứng dụng .NET (Publish / Docker), kiểm tra phụ thuộc `yt-dlp` và `ffmpeg`, tạo tài liệu vận hành `.projects/tasks/{task_name}/deploy-guide.md`.
---

# Skill 05: Deploy

## Parameters
- `task_name` (bắt buộc, string): Tên task đã pass bước `test`.

## Workflow
1. Kiểm tra điều kiện tiên quyết: `dotnet build -c Release` và `dotnet test` đều pass.
2. Chuẩn bị cấu hình triển khai phù hợp môi trường chạy (chọn 1 hoặc cả 2 theo yêu cầu user):
   - **Chạy local / máy chủ Windows-Linux:** `dotnet publish -c Release` + kiểm tra tự động tải/nhận diện `yt-dlp` và `ffmpeg`.
   - **Chạy Docker (nếu cần):** `Dockerfile` multi-stage (.NET 10 ASP.NET runtime + `ffmpeg` + `yt-dlp` + volume lưu `downloads/`).
3. Kiểm tra endpoint sức khỏe (`/health` hoặc `/api/tools/status`) và xác minh app khởi động sạch từ bản build Release.
4. Viết hướng dẫn chạy, cấu hình biến môi trường, và cách dọn dung lượng ổ đĩa vào `.projects/tasks/{task_name}/deploy-guide.md` (và cập nhật `README.md` nếu cần).
5. Tóm tắt toàn bộ kết quả 5 bước và bàn giao cho user.
