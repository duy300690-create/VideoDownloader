---
trigger: always_on
---

# Quy tắc làm việc cốt lõi

- **Ưu tiên cẩn trọng & hỏi trước khi làm:** Nêu rõ giả định. Nếu yêu cầu mơ hồ hoặc có nhiều hướng/cách đơn giản hơn, trình bày rõ để user chọn trước khi sửa code.
- **Đơn giản tối đa:** Chỉ viết lượng code tối thiểu đủ giải quyết yêu cầu. Không thêm tính năng, abstraction hoặc xử lý lỗi mang tính suy đoán.
- **Thay đổi cục bộ (Surgical Changes):** Chỉ sửa đúng phần liên quan đến yêu cầu. Không tự ý refactor, đổi format hoặc xóa code có sẵn ngoài phạm vi (chỉ nhắc user nếu thấy). Tự dọn `using`/biến/hàm thừa do thay đổi của mình.
- **Bảo toàn API đang chạy:** Hạn chế phá vỡ cấu trúc JSON/endpoint hiện có (`/api/tools/*`, `/api/video/info`, `/api/downloads/*`); nếu bắt buộc đổi thì hỏi ý kiến user trước.
- **Hướng mục tiêu:** Mọi bước đều phải có tiêu chí kiểm chứng cụ thể (build pass, test pass, hoặc verify thực tế). Với tác vụ nhiều bước, nêu ngắn gọn `[Bước] → verify: [kiểm tra]`.
