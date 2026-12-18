---
name: plan
description: Phân tích yêu cầu người dùng, khảo sát repo hiện tại và lập file kế hoạch `.projects/tasks/{task_name}/plan.md`, dừng chờ user duyệt trước khi sang bước `design`.
---

# Skill 01: Plan

## Parameters
- `task_name` (bắt buộc, string): Tên task dạng `kebab-case` (VD: `long-video-mp4-upgrade`).
- `requirement` (bắt buộc, string): Mô tả vấn đề và yêu cầu của người dùng.

## Workflow
1. Chuẩn hóa `task_name` sang `kebab-case` (`a-z`, `0-9`, `-`).
2. Khảo sát nhanh cấu trúc hiện tại của repo (`Program.cs`, `Services/`, `Models/`, `wwwroot/`) để biết cái gì đã có, cái gì còn thiếu.
3. Đọc mẫu `.agents/skills/plan/plan_template.md` và viết đầy đủ vào `.projects/tasks/{task_name}/plan.md`:
   - Bài toán thực tế & mục tiêu (User Story).
   - Phạm vi làm (In-scope) và không làm (Out-of-scope) để giữ app đơn giản tối đa.
   - Rủi ro kỹ thuật đặc thù (video dài 1–2 tiếng, dung lượng lớn, mạng chập chờn, codec MP4).
   - Tiêu chí hoàn thành (`Done Criteria`) đo lường được.
4. **Dừng lại** trình bày `plan.md` cho user review. Chỉ chuyển sang skill `design` khi user xác nhận đồng ý.
