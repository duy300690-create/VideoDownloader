---
trigger: manual
description: Áp dụng khi thao tác nhánh, commit hoặc tạo Pull Request.
---

# Git Rule

- **Nhánh:** Không commit trực tiếp vào `main`, `production`. Làm việc trên nhánh `feature/<mô-tả>`, `fix/<mô-tả>`, `chore/<mô-tả>`. Không tự ý tạo nhánh mới khi chưa có sự đồng ý của user.
- **Commit:** Chuẩn Conventional Commits bằng tiếng Việt: `<type>(<scope>): <mô tả ngắn>`. Type hợp lệ: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`.
- **Trước khi commit:** Chạy `dotnet build` và `dotnet test` (pass 100%), rà `git diff` đảm bảo không dính file tải về (`downloads/`), công cụ (`tools/`) hoặc secret.
- **Không tự ý merge/push:** Không tự ý merge PR, push lên remote khi chưa có sự đồng ý của user. Luôn chờ user review và cho phép merge.

## Quy tắc tạo nhánh

- Không tự ý tạo nhánh mới khi chưa có sự đồng ý của user.
- Chỉ tạo nhánh sau khi user đã đồng ý và cung cấp tên nhánh.

## Quy tắc merge PR

- Không tự ý merge PR.
- Luôn chờ user review và cho phép merge.
