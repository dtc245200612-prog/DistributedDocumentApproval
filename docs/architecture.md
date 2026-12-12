# Kiến trúc hệ thống

Client → Document API → SQLite (Documents, History, Outbox) → RabbitMQ → Notification Service → SQLite riêng → Client (polling).

- Draft → Submitted → Approved / Rejected. Không cho phép duyệt bản nháp hoặc xử lý lại tài liệu đã kết thúc.
- Trạng thái, lịch sử, outbox được ghi cùng giao dịch. Publisher định kỳ đọc outbox, gửi thông điệp persistent và đợi confirm. Consumer lưu thông báo idempotent rồi ACK.
- Notification Service chạy độc lập, có cơ sở dữ liệu riêng. Client truy vấn thông báo qua HTTP.
- Demo học tập, chưa có đăng nhập thật, phân quyền bảo mật, tải tệp nhị phân, email, TLS hoặc triển khai production. Nội dung tài liệu dạng văn bản. Không công khai các cổng dịch vụ ra internet.

## API
| Method | Path | Mô tả |
|---|---|---|
| POST | /documents | Tạo bản nháp |
| GET | /documents?status=&handler= | Danh sách và lọc |
| GET | /documents/{id} | Chi tiết |
| POST | /documents/{id}/submit | Gửi duyệt |
| POST | /documents/{id}/approve | Duyệt |
| POST | /documents/{id}/reject | Từ chối |
| GET | /documents/{id}/history | Lịch sử |
| GET | :5081/notifications?user= | Thông báo |
