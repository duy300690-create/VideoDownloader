---
trigger: always_on
---

# .NET 10 / C# Coding Convention (VideoDownloader)

## Naming & Cấu trúc file
- PascalCase: Class/Record/Struct/Enum, Interface (tiền tố `I`), Method (async thêm hậu tố `Async`), Property, Constant, Namespace (theo thư mục).
- camelCase: biến cục bộ, tham số, private field (tiền tố `_`). Generic parameter dùng tiền tố `T`.
- Ưu tiên 1 public type / 1 file (trừ các DTO record ngắn cùng nhóm nghiệp vụ). Thứ tự trong class: `const` → `field` → `ctor` → `property` → `public method` → `private method`.
- Dùng **file-scoped namespace**. Thứ tự `using`: `System` → third-party → project (cách nhau 1 dòng trống). Không để `using` thừa.

## Cấu hình & Bảo mật
- Mọi tham số cấu hình (thư mục lưu file, giới hạn tải đồng thời, thời gian tự dọn file, giới hạn dung lượng) đưa vào `appsettings.json` với giá trị mặc định an toàn, bind qua `IOptions<T>`.
- Không commit `bin/`, `obj/`, `.vs/`, `tools/`, `downloads/` và không lưu secret/cookie thật trong source code.

## Async, Null safety & Exception
- Không dùng `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, hoặc `async void`.
- Mọi method `async` nhận `CancellationToken ct = default` và truyền xuyên suốt xuống `yt-dlp` / HTTP / File I/O.
- Bật `<Nullable>enable</Nullable>`. Validate input bằng `ArgumentNullException.ThrowIfNull` / `ArgumentException.ThrowIfNullOrWhiteSpace`. Không trả `null` cho collection (trả `[]`).
- Không nuốt exception âm thầm; log lỗi kèm `JobId` và ngữ cảnh rõ ràng. Luôn giải phóng resource (`CancellationTokenSource`, stream, process) bằng `using` / `await using`.

## Minimal API & Comment
- Route dùng `kebab-case` hoặc nhất quán với API hiện tại (`/api/video/...`, `/api/downloads/...`). Trả mã HTTP chuẩn (`200`, `202`, `400`, `404`, `409`, `500`) và thông báo lỗi tiếng Việt rõ ràng.
- XML Doc (`///`) **bằng tiếng Việt** cho `public` type, method, property quan trọng.
- Inline comment chỉ giải thích **"tại sao"** (rule nghiệp vụ, cờ `yt-dlp`/`ffmpeg`, workaround). Không để dead code hoặc commented-out code.
- Không magic number/string (dùng `const`/`enum`). Hạn chế method quá 50 dòng.
