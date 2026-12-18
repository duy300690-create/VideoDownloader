---
name: design
description: Thiết kế kiến trúc, luồng xử lý (Mermaid), API contract, cấu hình và giao diện vào `.projects/tasks/{task_name}/design.md`, dừng chờ user duyệt trước khi sang bước `dev`.
---

# Skill 02: Design

## Parameters
- `task_name` (bắt buộc, string): Tên task đã được duyệt ở bước `plan`.

## Workflow
1. Đọc `.projects/tasks/{task_name}/plan.md` và các rule (`dotnet-coding-convention.md`, `video-download-rule.md`).
2. Đọc mẫu `.agents/skills/design/design_template.md` và viết thiết kế chi tiết vào `.projects/tasks/{task_name}/design.md`:
   - **Kiến trúc & Thành phần:** Danh sách file sẽ sửa/tạo mới và trách nhiệm từng service.
   - **Sơ đồ luồng (Mermaid):** Sequence diagram từ lúc user dán link → lấy thông tin → xếp hàng tải → cập nhật tiến độ → hủy/hoàn tất → tải file `.mp4` về máy.
   - **API Contract:** Request/Response JSON của từng endpoint (đảm bảo tương thích ngược với API đang chạy).
   - **Chiến lược tải video dài:** Cấu hình `yt-dlp` / `ffmpeg`, giới hạn concurrency, cơ chế cancel & auto-cleanup file tạm.
   - **UI/UX đơn giản:** Mô tả thao tác tối giản (dán link → chọn chất lượng mặc định cao nhất MP4 → xem tiến độ/hủy → bấm tải về).
3. **Dừng lại** gửi `design.md` cho user review. Nếu user có comment chỉnh sửa, cập nhật thiết kế trước khi chuyển sang skill `dev`.
