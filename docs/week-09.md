# Tuần 9: Docker Compose và kiểm thử

Chạy `docker compose up -d --build` từ thư mục gốc, đợi các dịch vụ sẵn sàng; mở http://localhost:5080. Kiểm thử bằng `powershell -ExecutionPolicy Bypass -File tests/smoke.ps1` trên Windows. Dùng `docker compose logs -f` xem log, `docker compose down` để dừng (giữ dữ liệu). Xem architecture.md. Kịch bản smoke test được cung cấp nhưng chưa được chạy trong môi trường tạo mã nguồn vì không có .NET SDK/Docker.
