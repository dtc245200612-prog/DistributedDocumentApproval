# Tuần 7: Dịch vụ thông báo độc lập

Khởi chạy RabbitMQ: `docker compose up -d rabbitmq`. Mở hai terminal: `dotnet run --project src/DocumentApi --urls http://localhost:5080` và `dotnet run --project src/NotificationService --urls http://localhost:5081`. Tạo và submit tài liệu, GET http://localhost:5081/notifications?user=QuanLy. Consumer lưu thông báo cho người tạo và người duyệt vào SQLite riêng, ack sau khi lưu, chống trùng bằng khóa (EventId, Recipient).
