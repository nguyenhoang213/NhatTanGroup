# Xem thử sidebar

Cập nhật cuối: theo yêu cầu mới nhất đã khôi phục giao diện và nhóm chức năng sidebar trước đợt thiết kế thử. Chỉ giữ chữ nhỏ (mục chính khoảng 13px, mục con khoảng 12.6px) và thanh cuộn mảnh màu đỏ nhẹ trên toàn trang. Các mô tả thiết kế gộp nhóm bên dưới là lịch sử thử nghiệm, không còn là giao diện hiện hành. Ảnh hiện tại: `artifacts/sidebar-work/sidebar-restored.png`.

Chạy từ gốc repo:

```powershell
dotnet build tools/sidebar-preview/SidebarPreview.csproj -c Release --artifacts-path artifacts/sidebar-preview/build
dotnet artifacts/sidebar-preview/build/bin/SidebarPreview/release/SidebarPreview.dll
```

Mở http://localhost:5088/ManagedAttendance/Index để xem đủ khu vực, hoặc http://localhost:5088/MyWork/Index?role=employee để xem menu cá nhân. Đây là bản Razor xem thử từ chính `_SidebarV2`, CSS, JavaScript và cách sắp nhóm của ứng dụng. Chỉ chạy localhost, không đăng ký DbContext/Identity hoặc tác vụ nghiệp vụ, không kết nối HRM_DB; các liên kết chỉ điều hướng trong bản xem thử. Mẫu đầy đủ không đại diện cho quyền của một tài khoản Production cụ thể. Không triển khai VPS.

Bản cuối theo yêu cầu giữ bố cục cũ, không dùng tab khu vực: hiển thị liên tục Cá nhân / Quản lý / Hệ thống, chỉ hiện phần được phép. Giảm chữ chính xuống khoảng 13px, mục con khoảng 12.6px; giảm khoảng cách desktop, giữ vùng chạm mobile từ 44px. Gộp lịch/chấm công, tổ chức/tài khoản, phân quyền/hệ thống; phần cá nhân gộp lịch/công/đơn từ. Mục đơn mở trực tiếp; giữ tìm không dấu và thu nhỏ thành biểu tượng.

Xem đúng menu Hoang2103 tại http://localhost:5088/ManagedAttendance/Index?account=hoang2103 sau khi chạy host. Dữ liệu quyền đã đọc từ VPS và lưu tại `artifacts/sidebar-work/hoang2103-sidebar.json` (không có mật khẩu, hash hoặc cookie). Hoang2103 thuộc Hành chính nhân sự, All, đang hoạt động, không phải SuperAdmin; có 166 quyền chức năng được engine cho phép và 40 mục menu thực tế. Preview không đăng nhập thay người dùng, không thực hiện nghiệp vụ và không thay đổi quyền. Snapshot là dữ liệu tại thời điểm đọc, không tự cập nhật khi quyền Production thay đổi.

Ảnh cuối: `artifacts/sidebar-work/sidebar-hoang2103-classic.png` và `sidebar-hoang2103-mobile.png`. 19 kiểm tra trình duyệt đạt cho bản cuối; build 0 lỗi/0 cảnh báo. 803 kiểm tra Authorization V2 đã đạt trong đợt chỉnh sidebar; không mở kết nối HRM_DB trong bộ test. Chỉ đọc quyền trên VPS, không publish/restart Web, SQL hoặc Worker; Web PID 18713 và Worker PID 1275 được giữ nguyên.
