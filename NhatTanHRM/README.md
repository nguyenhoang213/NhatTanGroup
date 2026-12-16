# NhatTanHRM

Ứng dụng ASP.NET Core MVC/Identity, EF Core và SQL Server trên .NET 10. Mở [NhatTanHRM.slnx](NhatTanHRM.slnx) để phát triển.

```text
src/
  NhatTanHRM.Web/             Web MVC; project NhatTanHRM.csproj
  NhatTanHRM.ISUP.Worker/     ISUP Worker
tests/NhatTanHRM.Tests/       Project kiểm thử duy nhất
docs/                        Tài liệu
tools/                       Công cụ hỗ trợ theo nghiệp vụ
scripts/                     Script chạy từ kho mã
deployment/ubuntu/           Cấu hình và công cụ triển khai Ubuntu
artifacts/                   Kết quả build, publish và kiểm tra; bỏ qua Git
logs/                        Nhật ký cục bộ; bỏ qua Git
```

Web giữ namespace, AssemblyName, DLL `NhatTanHRM.dll`, UserSecretsId và định danh ứng dụng. Worker giữ DLL `NhatTanHRM.ISUP.Worker.dll`. Solution chỉ có hai ứng dụng và một project kiểm thử.

`Directory.Build.props` gom đầu ra mặc định vào `artifacts/build/bin/<project>/<configuration>/` và `artifacts/build/obj/`. Các công cụ dùng `--artifacts-path` vẫn chọn thư mục riêng trong `artifacts/`.

Từ thư mục kho mã:

```powershell
dotnet build NhatTanHRM.slnx -c Debug
dotnet run --project tests/NhatTanHRM.Tests --no-build -- --all
dotnet run --project src/NhatTanHRM.Web/NhatTanHRM.csproj --launch-profile https
dotnet publish src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release -o artifacts/publish/web
dotnet publish src/NhatTanHRM.ISUP.Worker/NhatTanHRM.ISUP.Worker.csproj -c Release -o artifacts/publish/worker
```

Chỉ chạy Web trên localhost khi cần kiểm tra Development. Build, test và publish không triển khai hoặc khởi động Worker. Xem [kiểm thử](tests/NhatTanHRM.Tests/README.md), [quy trình phát triển](docs/DEVELOPMENT_WORKFLOW.md) và [phát hành](docs/SOFTWARE_RELEASE_RUNBOOK.md).

`App_Data`, `PrivateUploads`, `wwwroot/uploads`, cấu hình cục bộ và dữ liệu ngoài kho mã phải được bảo toàn. Đường dẫn tương đối với content root vẫn nằm dưới thư mục Web mới; đường dẫn dữ liệu tuyệt đối, kho khóa và thư mục VPS giữ nguyên. Không commit dữ liệu runtime, bí mật hoặc đầu ra publish. Không xóa các thư mục dữ liệu khi clean build.

SDK Hikvision nạp native DLL/so qua `Isup:SdkPath`, không đến từ NuGet. Bộ SDK Windows đang được sử dụng nằm tại `src/NhatTanHRM.Web/Hikvision.ISUP.SDK/lib64`; script `scripts/run-isup-worker.ps1` tham chiếu đường dẫn này. Giữ DLL và thư viện phụ thuộc. Cấu hình Ubuntu trong `deployment/ubuntu/` giữ nguyên tên service và đường dẫn runtime trên VPS; việc sắp xếp kho mã không triển khai hoặc khởi động dịch vụ.

Xem [hướng dẫn đổi tên và tương thích dữ liệu](docs/PROJECT_RENAME_NHATTANHRM.md).
