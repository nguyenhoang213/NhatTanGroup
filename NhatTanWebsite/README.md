# NhatTanWebsite

Website và CMS độc lập cho Nhật Tân Group, ASP.NET Core MVC .NET 10, EF Core 10, SQL Server và Identity. Solution riêng: `NhatTanWebsite.slnx`. Không có project reference, connection string hoặc luồng tích hợp database HRM. Thư mục này đang nằm bên trong workspace hiện tại để không ghi sang đường dẫn ngoài phạm vi được cấp; có thể di chuyển nguyên thư mục sang repository riêng.

## Cấu trúc và chạy nhanh local

```text
NhatTanWebsite/
├── src/NhatTanWebsite.Web/
├── tests/
├── docs/
├── tools/
├── scripts/
├── deployment/
├── artifacts/
├── logs/
├── .gitignore
├── .gitattributes
├── AGENTS.md
├── README.md
└── NhatTanWebsite.slnx
```

Với WEBSITE_DB local đã cấu hình, chạy `./scripts/Run-Local.ps1`, mở https://localhost:7240/admin. Website không tự migrate hoặc seed khi khởi động. `./scripts/Check-Database.ps1` chỉ kiểm tra kết nối và migration đang chờ.

**Nhật Tân Studio** dùng GrapesJS Core 0.23.9: kéo thả trực quan, 38 thành phần, 12 mẫu bố cục, thư viện ảnh thumbnail, dữ liệu CMS động, Header/Footer và Global Styles. Xem [hướng dẫn Visual Page Builder](docs/VISUAL_PAGE_BUILDER.md). Preview tự lưu nháp, hỗ trợ ba kích thước và so sánh cạnh nhau; áp dụng kiểm tra chính xác phiên bản đã xem. Nội dung cũ tiếp tục hiển thị, không tự chuyển đổi hàng loạt database.

## Chạy Development

Yêu cầu SDK hỗ trợ .NET 10, ASP.NET Core runtime 10, SQL Server và EF CLI 10. Dùng terminal tại thư mục này. Các lệnh đều chỉ nhắm `src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj`.

```powershell
dotnet restore NhatTanWebsite.slnx
dotnet user-secrets set "ConnectionStrings:Website" "Server=tcp:127.0.0.1,1433;Database=WEBSITE_DB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True" --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj --context WebsiteDbContext
```

Chuỗi trên dùng tài khoản Windows hiện tại, không có mật khẩu. Chỉ dùng `TrustServerCertificate=True` trên máy phát triển. SQL Server cần đang chạy, và tài khoản phải được phép tạo WEBSITE_DB hoặc database đã được quản trị viên chuẩn bị. **Ứng dụng kiểm tra tên database và từ chối mọi tên khác WEBSITE_DB; không cho attach MDF hay UserInstance.** Không lấy connection string từ HRM.

Khởi tạo chủ động sau khi áp migration, không chạy cùng startup web:

```powershell
dotnet user-secrets set "Bootstrap:Email" "<email-quan-tri>" --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj
dotnet user-secrets set "Bootstrap:Password" "<mat-khau-rieng-toi-thieu-8-ky-tu>" --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj
dotnet run --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj -- --initialize
dotnet user-secrets remove "Bootstrap:Password" --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj
dotnet run --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj --urls "https://localhost:7240"
```

Mật khẩu cần chữ hoa, chữ thường, số và ký tự đặc biệt. Không dùng giá trị placeholder ở trên như mật khẩu thật. CLI initialize tạo ba role, một SuperAdmin mới nếu chưa tồn tại và nội dung **bản nháp**; không tự cấp lại quyền cho tài khoản đã có. Không reset nội dung khi chạy lại. Web startup không migrate, seed hoặc tạo tài khoản. `--database-status` chỉ kiểm tra kết nối và pending migrations của WEBSITE_DB.

Trang công khai: `/vi`, `/en`; quản trị: `/admin`. Khi chưa xuất bản trang chủ, website hiển thị thông báo đang hoàn thiện. Nội dung giới thiệu, lịch sử, lãnh đạo, thành tựu, địa chỉ và hình ảnh đều là placeholder chờ phê duyệt. Logo mặc định là bản sao nguyên tệp logo HRM theo yêu cầu người dùng, lưu tại `src/NhatTanWebsite.Web/wwwroot/images/nhat-tan-logo.png`; có thể chọn ảnh đại diện trong cài đặt `group` để thay logo công khai. Không có thông tin hay hình ảnh chính thức tự tạo.

### Tên tài khoản và đăng nhập CMS

Mở `https://localhost:7240/admin`. Ô **Tài khoản/Email** nhận tên tài khoản hoặc email; tài khoản email có sẵn vẫn đăng nhập được. Mật khẩu tài khoản mới tối thiểu **8 ký tự**, có chữ hoa, chữ thường, số và ký tự đặc biệt. Cơ chế lưu/băm mật khẩu, cookie, khóa khi sai nhiều lần và phân quyền đều dùng ASP.NET Core Identity (`WebsiteUser : IdentityUser`).

Có thể tạo riêng quản trị viên bằng CLI Development, chỉ trên local WEBSITE_DB, không tạo nội dung mẫu:

```powershell
$env:Bootstrap__UserName = '<ten-tai-khoan>'
$env:Bootstrap__Password = '<mat-khau-rieng>'
dotnet run --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj --no-launch-profile -c Release -- --environment Development --create-admin --Bootstrap:Email=
Remove-Item Env:Bootstrap__Password
Remove-Item Env:Bootstrap__UserName
```

CLI không ghi đè tài khoản đã tồn tại, không migrate/seed và không chạy web sau khi tạo xong. Tài khoản chỉ có tên đăng nhập không cần email giả. CMS giữ nguyên tên đăng nhập khi cập nhật email; tài khoản hiện theo tên trong danh sách và có thể tìm bằng tên hoặc email. Xem [hướng dẫn bắt đầu với trang chủ](docs/CMS_GUIDE.md) để nhập và xuất bản nội dung đầu tiên.
## Chức năng đã triển khai

- Nội dung trang chủ, trang tự do, lĩnh vực, thương hiệu, tin tức, việc làm, menu/footer và cài đặt dùng dịch vụ nội dung chung. Tạo/sửa, slug tiếng Việt, tìm kiếm/lọc/phân trang, bản nháp, xuất bản/ẩn, hẹn giờ, phiên bản và khôi phục. Xóa nội dung là lưu trữ để giữ lịch sử.
- Visual Page Builder toàn màn hình có thư viện thành phần/mẫu/cấu trúc/ảnh và ba tab Nội dung/Kiểu dáng/Nâng cao; tự lưu, undo/redo, khôi phục phiên bản, so sánh và áp dụng nháp. Section Builder cũ tiếp tục hỗ trợ nội dung chưa chuyển sang Studio.
- Trang công khai kết nối CMS; lọc thương hiệu theo lĩnh vực/địa điểm, lọc việc làm theo địa điểm/bộ phận/thương hiệu, tin tức tìm kiếm/danh mục/phân trang, nội dung liên quan, thư viện ảnh, bản đồ và liên kết ngoài.
- VI/EN có nội dung, menu, footer, SEO và section riêng; liên kết bản dịch theo TranslationKey; cảnh báo bản dịch thiếu trong CMS. Không fallback sang nội dung ngôn ngữ khác. Nhãn UI công khai hỗ trợ VI/EN.
- Thư viện ảnh nhiều tệp, kéo thả, thư mục dạng nhãn, tìm kiếm, thông tin ảnh, WebP/thumbnail, giữ bản gốc, cắt giữa ảnh thành bản mới, ngăn xóa ảnh được dùng cả trong lịch sử. JPEG/PNG/WebP tối đa 10MB, 40 megapixel, kiểm MIME thực tế và phần mở rộng.
- Form liên hệ và ứng tuyển: CSRF, honeypot, đồng ý xử lý thông tin, giới hạn 5 lượt/5 phút/IP; ứng tuyển kiểm vị trí đã xuất bản và hạn nhận hồ sơ. CV PDF tối đa 5MB, kiểm MIME/phần mở rộng/header; lưu riêng, tải có quyền và audit. Không có SMTP/ATS tự động.
- Identity: SuperAdmin/Admin/Editor, quyền view/create/edit/delete/publish theo module, Editor mặc định bị từ chối, bảo vệ SuperAdmin, tài khoản hoạt động, chống brute force và nhật ký. Tài khoản xóa bằng vô hiệu hóa; quản lý tài khoản luôn yêu cầu SuperAdmin.
- SEO meta/OG/canonical/hreflang, JSON-LD, sitemap, robots, 301, trang 404, lazy loading/srcset. Cache nội dung công khai 30 giây, xóa khi thay đổi nội dung và hết hạn tại lịch xuất bản. Analytics/Search Console chỉ nhận mã cấu hình, không nhận script tùy ý.

## Kiểm thử

```powershell
dotnet build NhatTanWebsite.slnx -c Debug
dotnet build NhatTanWebsite.slnx -c Release
dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release
python tests/browser_acceptance.py
dotnet publish src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj -c Release -r linux-x64 --self-contained false -o artifacts/publish-linux
```

Python cần Playwright và Microsoft Edge đã cài. Browser test tự mở host localhost ở cổng trống, dùng EF InMemory với environment **Testing**, tạo mật khẩu ngẫu nhiên chỉ trong tiến trình và tự dừng host sau kiểm thử. Không cấu hình Testing trên môi trường thật. Không gọi SQL Server. Ảnh kiểm thử đồng màu được ghi nhãn rõ ràng, không phải ảnh thương hiệu. Kết quả và ảnh tại `artifacts/browser/`; đầu ra test không được đưa vào Git. Không thay thế kiểm thử persistence/constraint/transaction trên SQL Server thật bằng kết quả InMemory.

## Tài liệu

Kiểm tra SQL Server local từ PowerShell của tài khoản Windows được cấp quyền (chạy tại thư mục dự án):

```powershell
dotnet run --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj --no-launch-profile -c Release -- --environment Development --database-status
```

Lệnh chỉ đọc trạng thái; lỗi kết nối trả exit code 1 và thông báo SQL, không tự migrate/seed. Nếu chạy dưới tài khoản sandbox, kết quả xác thực Windows không đại diện cho tài khoản đang đăng nhập SSMS. Không tắt mã hóa hoặc đổi cấu hình SQL Server để xử lý riêng lỗi của sandbox.

Sau khi xác nhận kết nối local, áp migration bằng lệnh EF riêng ở trên nếu còn pending. Chạy bộ nghiệm thu SQL thật trong **project test duy nhất**:

```powershell
dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release -- --sql-server
```

Bộ kiểm thử dùng cấu hình Development → user-secrets → biến môi trường, chỉ chấp nhận server local và WEBSITE_DB; không tự tạo database, migrate hoặc bootstrap tài khoản. Kiểm tra lưu bản nháp qua context/kết nối mới, xuất bản, concurrency giữa hai context, unique slug/bản dịch, khóa ngoại, rollback và snapshot hẹn giờ. Fixture có định danh ngẫu nhiên và được xóa trong `finally`, không xóa nội dung người dùng. Nếu tiến trình bị dừng cưỡng bức, fixture của lần chạy đó có thể còn lại. Chưa thay thế nghiệm thu web restart hoặc khởi tạo quản trị bằng tài khoản thật.

- [Quản trị CMS](docs/CMS_GUIDE.md)
- [Triển khai Ubuntu/Nginx](docs/UBUNTU_DEPLOYMENT.md)
- [Kiến trúc và lưu trữ](docs/ARCHITECTURE.md)
- [Báo cáo kiểm thử và phần còn chờ](docs/IMPLEMENTATION_STATUS.md)

### Nghiệm thu CMS và restart trên SQL local

Chạy tại thư mục website, bằng tài khoản Windows có quyền trên WEBSITE_DB:

```powershell
dotnet build tests/NhatTanWebsite.Tests.csproj -c Release --no-restore
dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release --no-build --no-restore -- --cms-local
```

Bộ nghiệm thu nằm trong `tests/CmsLocal/` thuộc project test duy nhất. Cần Python, Playwright, Microsoft Edge và chứng chỉ HTTPS Development đã có trên máy. Runner kiểm tra trình duyệt, guard local WEBSITE_DB, kết nối, migration và model trước khi ghi fixture; không migrate/seed hoặc gọi initialize. Runner tạo tài khoản ngẫu nhiên chỉ có quyền `pages`, truyền mật khẩu qua môi trường tiến trình và không lưu mật khẩu vào artifacts. Web chạy Development trên cổng HTTPS loopback ngẫu nhiên, dùng connection đã được guard xác nhận và DataRoot riêng trong artifacts; không dùng environment Testing.

Thao tác trình duyệt gồm đăng nhập, kiểm quyền, CSRF, thêm trang và section, đổi thứ tự, lưu nháp, xuất bản, hẹn giờ, lưu bản nháp mới, kiểm preview và URL công khai. Runner dừng host của chính nó rồi chạy tiến trình mới với cùng DataRoot để kiểm tra phiên đăng nhập, nội dung và lịch sử còn nguyên. Sau đó C# đọc SQL xác nhận ba snapshot/slug độc lập, lịch xuất bản, revision và audit. `finally` xóa đúng tài khoản, claim, trang, revision và audit của lần chạy; không chỉnh nội dung có sẵn. Nếu bị tắt cưỡng bức cả runner, việc dọn fixture không được bảo đảm.

Bằng chứng và ảnh trước/sau restart ở `artifacts/cms-local/<run-id>/`; mỗi lượt có `results.json` và, khi SQL/dọn fixture thành công, `sql-results.json`. Đây là nghiệm thu luồng trang nội dung với tài khoản tạm, không tạo tài khoản SuperAdmin vận hành, không thay thế kiểm tra toàn bộ module hoặc Ubuntu runtime. Playwright chỉ bỏ qua xác minh chứng chỉ HTTPS của host loopback trong bộ test; không thay đổi mã hóa SQL Server.
## Giới hạn hiện tại

WEBSITE_DB local đã xác nhận kết nối Windows Authentication, không còn migration chờ và đạt 13/13 kiểm tra SQL thật theo kết quả người dùng cung cấp. Đã nghiệm thu CMS trên WEBSITE_DB local: đăng nhập, lưu nháp, xuất bản, hẹn giờ và dữ liệu/phiên đăng nhập sau restart web (23 kiểm tra trình duyệt + 7 kiểm tra SQL/dọn fixture). Tài khoản kiểm thử tạm đã được xóa; tài khoản SuperAdmin local `hoang2103` đã tạo và xác nhận đăng nhập. Mật khẩu không lưu trong tài liệu hoặc tệp cấu hình. Chưa chạy ứng dụng trên Ubuntu; đã kiểm tra publish linux-x64 cục bộ. Tệp CV chỉ được kiểm định dạng cơ bản, chưa có bộ quét malware. Cắt ảnh hiện dùng vùng giữa theo kích thước/tỷ lệ, chưa có giao diện kéo vùng cắt. Thư mục ảnh là nhãn phẳng; chưa có cây thư mục lồng nhau. Danh mục, địa điểm và bộ phận nhập qua nội dung tương ứng, chưa có taxonomy riêng. Cache dành cho một web instance; triển khai nhiều instance cần bổ sung invalidation dùng chung. Chưa có kết nối HRM/Finance; không đọc dữ liệu từ hai hệ thống đó.
