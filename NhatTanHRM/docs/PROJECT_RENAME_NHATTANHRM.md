# Đổi tên dự án thành NhatTanHRM

Solution hiện tại là `NhatTanHRM.slnx`. Project Web là `src/NhatTanHRM.Web/NhatTanHRM.csproj`, Worker là `src/NhatTanHRM.ISUP.Worker/NhatTanHRM.ISUP.Worker.csproj`. Các project kiểm thử có tiền tố `NhatTanHRM.`. Namespace, tên assembly, tài nguyên nhúng và tham chiếu Razor dùng `NhatTanHRM`.

Mở solution mới trong Visual Studio, chọn project Web làm startup và F5 như trước. UserSecretsId, địa chỉ localhost và database `HRM_DB` được giữ nguyên. Đổi tên không cần migration mới; ID migration và nội dung Up/Down không đổi. Namespace CLR và tên entity trong migration metadata/snapshot được cập nhật theo mã nguồn mới.

Các tên `QuanLyNhanSu` còn lại trong mã chạy là định danh tương thích đã dùng cho Data Protection, khôi phục mật khẩu, định dạng nhập Excel, cookie, khóa SQL, named pipe, semaphore và thư mục dữ liệu ISUP. Giữ nguyên các tên này để tiếp tục đọc dữ liệu cũ và giao tiếp với Worker đã triển khai. Browser Push cũng giữ khả năng đọc discriminator của thư mục project cũ.

Không thay tên tài khoản dịch vụ Linux, volume SQL, thư mục dữ liệu Production hoặc đơn vị systemd hiện hành. Các script build/publish trong kho dùng tên DLL mới; không triển khai DLL mới bằng một lệnh ExecStart còn trỏ DLL cũ. Lần đổi tên này chỉ cập nhật kho mã, không tự publish hoặc restart Web/Worker Production.

Thư mục checkout được đổi thành `C:\Users\hoang\source\repos\NhatTanHRM` theo yêu cầu, solution nằm ở `C:\Users\hoang\source\repos\NhatTanHRM\NhatTanHRM.slnx`. URL repository GitHub được giữ nguyên. Không sửa nội dung tệp upload hoặc cấu hình bí mật khi đổi tên.

## Ket qua kiem tra

- Build Release cua NhatTanHRM.slnx tai thu muc moi: 0 loi, 0 canh bao.
- Dat 7 bo offline: F5Startup, WorkRequestNotification, Scheduling, Payroll, Workspace (1926), Attendance va Authorization V2 (822). Khong ket noi HRM_DB, khong chay Worker Production.
- Ca 34 ProjectReference hop le; 92 migration giu nguyen Up/Down. Model EF khop snapshot; khong tao/ap migration.
- Build mo rong 34 project: 33 bien dich duoc. Cong cu cu tools/SuperAdminRecovery, ngoai solution chinh, con loi da ton tai ve AddUserSecrets va PermissionAuditLogs/PermissionAuditLog; khong sua hoac chay cong cu nay.
- Thu muc cu QuanLyNhanSu chi con mot so cache .vs dang bi Visual Studio giu khoa. Ma nguon, du lieu cuc bo, artifacts va .git da chuyen sang NhatTanHRM.
- Da xoa dau ra build tam artifacts/project-rename/build sau khi kiem tra. Khong commit/push hoac publish thay doi doi ten.
