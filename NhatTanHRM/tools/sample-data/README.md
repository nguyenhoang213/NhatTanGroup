# Dữ liệu mẫu theo yêu cầu 13/12/2026

Tool thủ công dành cho HRM_DB Windows đang có, không tích hợp startup và không tạo database. Đợt này người dùng đã yêu cầu trực tiếp thêm dữ liệu test, giữ nguyên nhân viên/chi nhánh.

Từ gốc repo:

```powershell
dotnet build tools/sample-data/SourceSampleData.csproj -c Release --artifacts-path artifacts/sample-data/build
dotnet artifacts/sample-data/build/bin/SourceSampleData/release/SourceSampleData.dll --inspect
dotnet artifacts/sample-data/build/bin/SourceSampleData/release/SourceSampleData.dll --verify
```

`--apply` là thao tác thêm dữ liệu, đã chạy xong trong đợt được yêu cầu. Tool chỉ chấp nhận HRM_DB trên SQL Windows, chỉ cho migration tài liệu dự kiến nếu còn pending; dùng transaction, khóa ứng dụng, mã nhận diện cố định, audit và không cập nhật Employee/Branch. Không chạy lại khi chỉ cần xem dữ liệu; giữ báo cáo ID của lượt tạo đầu tiên.

`refresh_dev_web.py` cập nhật đúng web Development WSL hiện tại, giữ Worker; `check_live.py` chỉ kiểm GET và tải tệp bằng credential cục bộ, không in credential và không thực hiện POST nghiệp vụ. Thư mục tệp riêng nằm ngoài repo/publish.

Chi tiết số lượng và trạng thái: [Dữ liệu test](../../docs/DU_LIEU_TEST_20261213.md).
