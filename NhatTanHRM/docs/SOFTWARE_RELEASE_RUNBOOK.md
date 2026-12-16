# Publish website thông thường

Build/Publish trực tiếp từ mã nguồn. Không dùng package có chữ ký, manifest, receipt, hash, release gate hoặc cờ kích hoạt.

Production hiện ở `%LOCALAPPDATA%\NhatTanHRM\Production`, chạy Kestrel bằng Windows identity hiện hành, HTTPS 7190, domain `nhattannhahang.cameraddns.net` (cập nhật 06/12/2026). Cấu hình môi trường đang dùng nằm tại `%LOCALAPPDATA%\NhatTanHRM\ProductionHost\host-environment.json`; không đưa bí mật vào Git. Giữ kho IsupKeys, certificate, cấu hình nghiệp vụ, appsettings.Production.json và các thư mục PrivateUploads, wwwroot/uploads, App_Data.

1. Dừng đúng tiến trình website và các phiên F5 trước khi cập nhật/copy. Không dừng hoặc sửa ISUP Worker.
2. Build, kiểm tra migration và áp dụng bằng EF khi cần. Chỉ dùng HRM_DB; giữ dữ liệu và grants Authorization V2. Không tạo database hoặc tự chạy fixture dữ liệu.
3. Publish vào thư mục Production cố định:

```powershell
dotnet publish src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release -o "$env:LOCALAPPDATA/NhatTanHRM/Production"
```

4. Khởi động website bằng launcher thông thường trong repo:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Start-Website.ps1 -Urls "https://0.0.0.0:7190"
```

5. Kiểm tra đăng nhập/đăng xuất, quyền/CSRF, trang nghiệp vụ, Workspace theo tài khoản nhân viên phù hợp và log lỗi. tools/Check-Website.py là smoke đọc với credential SuperAdmin cục bộ có sẵn; tài khoản này không liên kết nhân viên nên chỉ kiểm giới hạn truy cập Workspace, không thay thế nghiệm thu thao tác nhân viên.

Không tự sao lưu database, mã nguồn hoặc Production theo chỉ đạo ngày 05/12/2026. Không giữ binary/package cũ. Khi dọn output phải bảo toàn tệp nghiệp vụ, tài liệu, ảnh, khóa và cấu hình đang dùng. Không xóa DLL/runtime của ISUP Worker. Không dùng Down/restore để khôi phục mù sau migration; xử lý lỗi theo hướng sửa tiến và dừng nếu có nguy cơ mất dữ liệu.

Ngày 05/12/2026 đã cập nhật đủ 9 migration Workspace, bỏ package cũ và tool ký/xác minh, Publish và khởi động Production. Quy trình Development: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md).

Nếu ISUP Worker đang chạy từ output Release của solution, chỉ build/publish dự án website; build solution có thể bị khóa khi chép assembly tham chiếu vào output Worker. Không dừng Worker để giải phóng khóa. Launcher hỗ trợ `-Urls`; giá trị mặc định lịch sử vẫn là HTTPS 7189/HTTP 5057, nên dùng tham số 7190 như trên cho cấu hình hiện tại.

## Project kiểm thử sau khi gộp — 14/12/2026

Solution NhatTanHRM chỉ có ba project: ứng dụng, ISUP Worker và `tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj`. Build cả Debug/Release, rồi chạy `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-build -- --all` để thực thi hồi quy console offline/RAM. `dotnet test` không thực thi các chương trình console này. Xem [hướng dẫn](../tests/NhatTanHRM.Tests/README.md) cho nhóm có điều kiện và browser; không tạo/phục hồi database hoặc chạy Worker Production để nghiệm thu thay đổi cấu trúc solution.
