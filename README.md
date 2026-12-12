# Đề tài 12 - Hệ thống phê duyệt tài liệu phân tán

Mốc hiện tại: tuần 9/9 — Docker Compose và kiểm thử.

## Chạy Document API
Cần .NET 10 SDK và VS Code. Mở terminal tại thư mục project:

```powershell
dotnet run --project src/DocumentApi --urls http://localhost:5080
```

Kiểm tra `http://localhost:5080/health`. Xem [hướng dẫn tuần 9](docs/week-09.md).

Đây là đồ án demo: tên người dùng được nhập trực tiếp, chưa có đăng nhập/xác thực thật.

## Chạy đầy đủ (tuần 9)

```powershell
docker compose up -d --build
```
- Website: http://localhost:5080
- Notification API: http://localhost:5081/notifications
- RabbitMQ: http://localhost:15672 (demo / demo-local, chỉ dùng cục bộ)
- Kiểm thử: `powershell -ExecutionPolicy Bypass -File tests/smoke.ps1`

Hoặc chạy RabbitMQ bằng `docker compose up -d rabbitmq` và chạy hai project .NET riêng bằng hai terminal như hướng dẫn tuần 7.

Xem [kiến trúc](docs/architecture.md) và các tài liệu tuần 01–09 trong `docs/`.
