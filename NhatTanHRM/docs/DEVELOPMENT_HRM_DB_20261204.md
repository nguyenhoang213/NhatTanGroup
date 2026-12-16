# Development sử dụng HRM_DB

Hướng dẫn hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md).

F5 dùng DefaultConnection/HRM_DB, localhost7190/5058 và cookie Development riêng. Không tạo database mới, không ký release hoặc kiểm hash package/schema, không bật readiness theo Phase. Startup chỉ kiểm kết nối và pending migrations bằng EF Core, không tự sửa database hoặc cấp quyền.

Các deployment/admission locks, release journal và cổng kích hoạt được mô tả trong phiên bản lịch sử của tài liệu này đã được loại khỏi mã nguồn theo yêu cầu tái cấu trúc05/12/2026. Không dùng lại CLI/script cũ. Worker ISUP và dữ liệu/audit lịch sử giữ nguyên. Xem [phương án chuyển đổi](ARCHITECTURE_SIMPLIFICATION.md) trước áp9 migration dùng chung với Production.
