---
name: dev
description: Triển khai code backend .NET và frontend theo đúng `design.md` và bộ rules, sau đó tự verify build trước khi sang bước `test`.
---

# Skill 03: Dev

## Parameters
- `task_name` (bắt buộc, string): Tên task đã có `plan.md` và `design.md` được duyệt.

## Workflow
1. Đọc `.projects/tasks/{task_name}/plan.md` và `design.md`.
2. Lập danh sách các bước code ngắn gọn theo format `[Bước] → verify: [kiểm tra]`.
3. Thực thi code tuân thủ nghiêm ngặt `must-follow-rule.md`, `dotnet-coding-convention.md` và `video-download-rule.md`:
   - Cập nhật cấu hình (`appsettings.json`), models, services, Minimal API endpoints và giao diện `wwwroot/`.
   - Chỉ sửa phần liên quan trực tiếp đến thiết kế, không refactor lan man.
4. Tự kiểm tra:
   - Chạy `dotnet build` đảm bảo 0 lỗi, không cảnh báo nghiêm trọng.
   - Rà lại toàn bộ `Done Criteria` trong `plan.md`.
5. Báo cáo danh sách file đã sửa/tạo và đề xuất chuyển sang skill `test`.
