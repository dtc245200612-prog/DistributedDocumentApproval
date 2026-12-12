# Tuần 6: RabbitMQ và Transactional Outbox

Cài Docker Desktop, chạy `docker compose up -d rabbitmq`. Trang http://localhost:15672 (demo / demo-local). Chạy API như README, tạo rồi submit tài liệu. Queue document.events nhận sự kiện Submitted, Approved, Rejected. Nếu broker tắt, trạng thái vẫn được lưu và outbox tự gửi lại khi broker hoạt động. Publisher confirm rồi mới đánh dấu đã gửi; có thể lặp sự kiện nếu tiến trình dừng giữa hai bước.
