# Đề tài 12 - Hệ thống phê duyệt tài liệu phân tán

Mốc hiện tại: tuần 4/9 — Quy trình phê duyệt.

## Chạy Document API
Cần .NET 10 SDK và VS Code. Mở terminal tại thư mục project:

```powershell
dotnet run --project src/DocumentApi --urls http://localhost:5080
```

Kiểm tra `http://localhost:5080/health`. Xem [hướng dẫn tuần 4](docs/week-04.md).

Đây là đồ án demo: tên người dùng được nhập trực tiếp, chưa có đăng nhập/xác thực thật.
