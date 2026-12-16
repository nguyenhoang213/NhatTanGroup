# Cập nhật được cho phép ngày 13/12/2026

Người quản trị đã cho phép cập nhật quyền của 8 nhóm nghiệp vụ đã tồn tại. Dùng `--update-existing` để đồng bộ bộ quyền của các nhóm trong RolePlan; SuperAdmin và các nhóm ngoài danh sách không thay đổi. Không đổi tên, metadata, thành viên, phạm vi tài khoản, override, quyền mặc định toàn hệ thống hoặc workflow.

Người quản trị đã xác nhận Kiểm soát nội bộ được sử dụng chức năng cá nhân và tạo/sửa công việc của mình/nhóm mình quản lý. Bộ quyền hiện có 49 grant cho nhóm này, gồm 46 quyền cá nhân/thao tác tài khoản bản thân và 3 quyền quản lý chỉ đọc. Thêm `--allow-personal-defaults` để chấp nhận kế thừa chức năng cá nhân từ DefaultPermissions. Không cấp quyền ghi dữ liệu quản lý công ty hoặc WorkTasks.Assign cho nhóm này. Việc tạo/sửa công việc dùng kiểm tra membership, owner/manager và cấu hình workspace hiện có; giao việc cho người khác vẫn cần WorkTasks.Assign cùng phạm vi phù hợp.

```bash
sudo bash ./run-on-vps.sh --check --update-existing --allow-personal-defaults
sudo bash ./run-on-vps.sh --apply --update-existing --allow-personal-defaults --backup-login SQL_BACKUP_LOGIN
```

Chế độ cập nhật thực hiện backup COPY_ONLY/CHECKSUM rồi RESTORE VERIFYONLY; không dùng COMPRESSION vì VPS dùng SQL Server Express. Transaction Serializable giữ application lock hiện hữu, áp dụng phần chênh lệch grant, tăng policy version và ghi audit. Trước commit, kiểm tra các tài khoản không mất quyền hiệu lực, các bảng tài khoản/phạm vi/default/workflow và các nhóm ngoài danh sách không đổi; đối chiếu grant bằng truy vấn màn hình quản lý vai trò. Khi bộ quyền đã khớp, chạy lại không ghi hoặc tạo thêm backup. Có thể dùng `--exclude-internal-control` để bỏ qua nhóm Kiểm soát nội bộ nếu chưa được phép dùng chức năng cá nhân.

Nếu operator root lấy credential backup từ môi trường container hiện hữu, có thể truyền `HRM_ROLE_BACKUP_SQL_PASSWORD` chỉ trong RAM cho tiến trình tool với `--backup-login`; không in, lưu tệp hay đặt mật khẩu vào tham số lệnh. Kết nối ghi grant vẫn dùng ConnectionStrings__DefaultConnection của Web.

Tài liệu khởi tạo ban đầu (không có `--update-existing`) mô tả chế độ giữ nguyên nhóm đã tồn tại. Quy tắc bảo toàn nhóm trong chế độ khởi tạo không áp dụng cho 8 nhóm khi operator chọn chế độ cập nhật đã được cho phép ở trên. Các hướng dẫn nén backup cũ được thay bằng COPY_ONLY/CHECKSUM không nén, để tương thích SQL Server Express.


# Khởi tạo nhóm nghiệp vụ Authorization V2 trên VPS nhattangroup

Đây là công cụ chạy riêng, không được gọi bởi startup. Chỉ sử dụng bảng và engine V2 hiện có. Không cập nhật Website/Worker, schema, permission catalog, DefaultPermissions, tài khoản, membership, user scope, override hoặc workflow. Không tạo database hay phục hồi database kiểm thử.

SSH từ phiên làm việc này tới `14.225.255.18` chưa xác thực được. Vì vậy chưa đọc dữ liệu Production, chưa tạo backup và chưa khởi tạo nhóm trên VPS. Các số dưới đây là **mẫu đề xuất cho nhóm chưa tồn tại**, không phải số đã ghi vào Production.

| Nhóm | Số quyền đề xuất | Scope khi gán tài khoản |
| --- | ---: | --- |
| SuperAdmin | Giữ nguyên cơ chế xác minh duy nhất | All |
| Ban giám đốc | 72 | All |
| Hành chính nhân sự | 125 | All |
| Kế toán | 72 | All |
| Quản lý cơ sở | 65 | OwnBranch |
| Trưởng bộ phận | 55 | OwnDepartment |
| Nhân viên | 46 | Self |
| Kỹ thuật IT | 63 | All |
| Kiểm soát nội bộ | 4 | All |

Ma trận đầy đủ và endpoint sử dụng mỗi permission nằm trong `role-plan.json`. Một số quyền được kiểm tiếp trong controller/service (loại đơn, đăng ký sinh trắc, thành phần thu nhập/khấu trừ...), vì thế không chỉ dựa vào tên thao tác của registry.

## Các giới hạn đã xác định

- Scope thuộc **từng tài khoản**, không thuộc RoleMetadata. Bảng trên là phạm vi phải chọn khi SuperAdmin chủ động gán tài khoản qua `/AuthorizationV2/Account?id=...`. Công cụ không tự gán người dùng hoặc thay đổi scope hiện có. OwnBranch dùng chi nhánh của nhân viên liên kết; OwnDepartment phải khớp cả chi nhánh lẫn phòng ban. Self chỉ dùng dữ liệu chính nhân viên. Các chức năng Personal vẫn Self kể cả tài khoản có All.
- Endpoint Schedule chỉ chấp nhận All, OwnBranch, CustomBranches. Không gán Schedules.* cho Trưởng bộ phận để tránh giả định OwnDepartment sử dụng được lịch quản lý. PersonalSchedule.View vẫn xem lịch cá nhân. Không nâng scope lên All để vượt giới hạn này.
- Chưa có permission V2 đọc audit toàn hệ thống cho vai trò nghiệp vụ. Không cấp màn hình AuthorizationV2/Admin thay thế.
- `AttendanceClosing.View` cho phép thu hồi theo quan hệ người gửi/người duyệt cũ, vì thế không cấp nó cho Kiểm soát nội bộ và mẫu Ban giám đốc. Một số cảnh báo kỳ công trong Executive Dashboard sẽ thiếu quyền nguồn tương ứng.
- `WorkReports.View` và `WorkManagement.View` cũng cho phép lưu bố cục dashboard. Để đáp ứng nghiêm ngặt yêu cầu không ghi dữ liệu, mẫu Kiểm soát nội bộ chỉ gồm PersonalDashboard.View, ManagedAttendance.View, Schedules.View, Schedules.History; chưa có báo cáo công việc/chốt công và audit tổng thể. Không tạo permission mới để che các khoảng thiếu này.
- Employees.View hiện dùng chung màn hình nhân sự; chưa có permission chỉ đọc một vài trường cho Kế toán/IT. Quyền xem lương dùng SalarySettings/Payroll riêng; không cấp cho quản lý cơ sở/bộ phận, IT hay Kiểm soát nội bộ. Phiếu lương cá nhân của các nhóm thông thường vẫn giới hạn Self.
- Không tự cấp Employees.Export, xóa hồ sơ/tài liệu, xóa sinh trắc, Payroll.Approve/Release/Payments hoặc quản trị tài khoản/phân quyền. Sinh trắc View/Register/Sync/History chỉ có trong mẫu IT; Biometrics.Delete để trống. Kế toán có quyền xuất báo cáo công/lương, không có quyền xuất toàn bộ hồ sơ nhân sự.
- Schedules.Approve còn cho phép xác nhận trực tiếp ở scope All; mẫu không cấp quyền này. Các quyền Approve/Reject đơn từ của HCNS vẫn cần đúng người được phân công theo workflow hiện tại, không thay cấu hình workflow.
- Quyền mặc định toàn cục được cộng vào quyền vai trò. Nếu chúng cấp thêm quyền ngoài mẫu, công cụ báo Blockers và dừng trước backup/ghi dữ liệu. Đặc biệt, không thể bảo đảm nhóm Kiểm soát nội bộ chỉ đọc nếu DefaultPermissions đang cấp quyền ghi. Không tự xóa quyền mặc định hoặc tạo Deny cho tài khoản để xử lý xung đột.

## Upload và kiểm tra

Trên Windows, thay SSH_USER bằng tài khoản quản trị VPS đang dùng:

```powershell
scp .\artifacts\production-roles\nhattangroup-business-roles.tar.gz SSH_USER@14.225.255.18:~/
ssh SSH_USER@14.225.255.18
```

Trên VPS:

```bash
sudo install -d -m 0755 /opt/nhattangroup/tools
sudo tar -xzf ~/nhattangroup-business-roles.tar.gz -C /opt/nhattangroup/tools
cd /opt/nhattangroup/tools/production-roles
sudo bash ./run-on-vps.sh --check
```

Cần .NET 10 runtime đã cài trên VPS; không cần SDK. Không chạy bằng cách shell-source common.env. Wrapper dùng systemd để đọc các EnvironmentFile hiện hữu của Web; không in chuỗi kết nối hay mật khẩu. Phải có cấu hình kết nối thật tới HRM_DB và tài khoản SQL ứng dụng có quyền đọc các bảng V2/Identity/workflow.

`--check` không ghi dữ liệu. Nó kiểm catalog/endpoint của Web đã triển khai so với tool, pending migrations, SuperAdmin duy nhất đang hoạt động, mỗi tài khoản đúng một role, permission active/dependency, nhóm đã tồn tại và quyền mặc định kế thừa. Nếu có Blockers thì dừng; không chạy --apply và không tự sửa các tài khoản/quyền hiện có. Exit code 2 nghĩa là báo cáo có Blockers; 1 là lỗi thực thi.

Nếu tên nhóm đã tồn tại (NormalizedName), hoặc metadata Code đã tồn tại, giữ nguyên cả quyền/metadata/trạng thái nhóm, kể cả nhóm chưa có quyền. Tên `Employee` được nhận diện là nhóm Nhân viên hiện hữu, không đổi tên hay tạo bản trùng. Nếu đồng thời có Employee và Nhân viên, báo ánh xạ mơ hồ để đối chiếu, không gộp tự động. Admin và các vai trò cũ khác được giữ nguyên, không mặc định ánh xạ Admin thành HCNS.

## Backup và áp dụng

Chỉ sau khi `--check` không có Blockers:

```bash
sudo bash ./run-on-vps.sh --apply --backup-login SQL_BACKUP_LOGIN
```

SQL_BACKUP_LOGIN là login quản trị SQL hiện có, đủ quyền BACKUP DATABASE và RESTORE VERIFYONLY. Nhập mật khẩu trực tiếp khi tool hỏi; không đặt mật khẩu trên dòng lệnh. Tool dùng host/cổng từ cấu hình hiện hữu, chỉ đổi login cho kết nối backup. Kết nối ghi nghiệp vụ vẫn dùng tài khoản ứng dụng đã cấu hình. Nếu login hiện hữu của ứng dụng đã đủ quyền backup/verify, có thể bỏ `--backup-login`.

Trước khi ghi, tool chạy BACKUP DATABASE HRM_DB WITH COPY_ONLY, CHECKSUM, COMPRESSION, sau đó RESTORE VERIFYONLY WITH CHECKSUM. Đây là xác minh file backup, **không restore database**. Đường dẫn .bak duy nhất được tạo trong thư mục data mặc định SQL Server Linux và được in sau khi xác minh thành công; đường dẫn này nằm **trong container SQL**, thường thuộc volume dữ liệu hiện tại. Không dùng INIT/FORMAT/ghi đè backup cũ. Nếu backup/verify lỗi, không chạy transaction thay đổi quyền. Khi không có nhóm mới, tool không tạo backup dư và không tăng policy version.

Tiếp theo, một transaction Serializable lấy cùng application lock `AuthorizationV2.Configuration` mà màn hình V2 đang dùng, đọc lại điều kiện và chỉ INSERT nhóm/grant mới. Tool ghi AuthV2AuditLogs và tăng AuthV2PolicyState theo cơ chế hiện có. Không sửa grant của nhóm đã tồn tại. Có thể có khóa dữ liệu ngắn trong transaction; không stop/restart Website, Worker hay SQL. Khi kiểm tra lỗi, toàn bộ transaction rollback.

Giữ file backup đã xác minh. Có thể sao chép nó ra thư mục quản trị riêng bằng docker cp với tên container và đường dẫn thực từ kết quả; đặt thư mục 0700/file 0600. Không upload backup hoặc đưa vào Git. Không cấp thêm quyền SQL cho hrm_app chỉ để backup.

## Nghiệm thu

Tool kiểm trước commit:

1. Quyền và scope hiệu lực của **mọi tài khoản hiện hữu**, theo chính AuthorizationEngineV2, giữ nguyên trước/sau (bỏ qua policy version vì chỉ số này phải tăng khi có nhóm mới).
2. Giữ nguyên nội dung các bảng tài khoản/membership/scope/default/override/catalog/SuperAdmin/workflow và toàn bộ role/metadata/grant cũ. Dữ liệu so sánh chỉ nằm trong RAM, không in hash mật khẩu hay dữ liệu cá nhân.
3. Role list sử dụng chính AuthorizationAdministrationV2.ListAsync: nhóm mới active, đúng tên/số grant, chưa có thành viên; ma trận grant khớp mẫu.
4. Không tự gán tài khoản, không thay phạm vi. Kết quả in RolesCreated, số grant của từng nhóm mới, nhóm cũ được giữ và đường dẫn backup.

Sau đó chạy lại `--check`: tất cả nhóm phải PreserveExisting, không tạo trùng. Chạy lại `--apply` khi không còn nhóm mới sẽ không ghi gì và không backup lần nữa.

Đăng nhập Website bằng SuperAdmin để kiểm `/AuthorizationV2/Roles`, ma trận từng nhóm và Preview từng tài khoản. Đây là bước kiểm giao diện trên VPS chưa thể thực hiện từ phiên làm việc này vì chưa có SSH/phiên đăng nhập VPS. Tool chỉ kiểm cùng truy vấn/model, không giả nhận đã kiểm giao diện trình duyệt. Không thử tạo/sửa dữ liệu nhân sự thật để nghiệm thu. Không đổi role/scope người dùng khi chưa có chỉ định.

## Chẩn đoán AccessDenied khi sao chép lịch

Người dùng xác nhận tài khoản đăng nhập `admin` bị AccessDenied khi modal Sao chép lịch gọi CopyPeople. Chưa có quyền truy cập để đọc trạng thái thực của tài khoản trên VPS; tên đăng nhập admin không đồng nghĩa với SuperAdmin.

Đã chạy chẩn đoán chỉ đọc trên HRM_DB hiện tại của Windows: admin được xác minh SuperAdmin, scope All, View/Plan đều Allow, endpoint được phép và truy vấn trả 134 lựa chọn. Không cần thêm admin vào cấu hình workflow chi nhánh cho bước tải danh sách này. Kết quả trên VPS cần được đối chiếu bằng lệnh dưới.

Sau khi giải nén tool, chạy lệnh chỉ đọc:

```bash
sudo bash ./run-on-vps.sh --diagnose-copy admin
```

Lệnh báo role thật, trạng thái tài khoản/role, singleton SuperAdmin, scope hợp lệ, Schedules.View/Schedules.Plan và lý do bị từ chối. Nếu được cấp quyền, kiểm đúng truy vấn CopyPeople với scope hiện tại và chỉ báo số lựa chọn; không in danh sách nhân sự. Chỉ báo loại/mã lỗi SQL khi có lỗi, không in chuỗi kết nối. Không ghi dữ liệu hay tạo backup cho chẩn đoán.

CopyPeople cần Schedules.View + Schedules.Plan; endpoint hiện chấp nhận All, OwnBranch, CustomBranches. Nếu scope là OwnDepartment/Self hoặc thiếu grant, không tự nâng lên All hay gán role mới để làm hết lỗi. Chỉ điều chỉnh đúng tài khoản/quyền/phạm vi sau khi kết quả được đối chiếu và có chỉ định cụ thể; đợt khởi tạo nhóm vẫn giữ nguyên tài khoản hiện hữu.

## Build lại từ repo

```powershell
dotnet build tools/production-roles/ProductionRoles.csproj -c Release --artifacts-path artifacts/production-roles-build
dotnet artifacts/production-roles-build/bin/ProductionRoles/release/ProductionRoles.dll --self-test
dotnet publish tools/production-roles/ProductionRoles.csproj -c Release -r linux-x64 --self-contained false --artifacts-path artifacts/production-roles-build -o artifacts/production-roles-publish
python tools/production-roles/package.py
```

Package chỉ chứa tool/runtime dependency, README và ma trận quyền; không chứa appsettings, .env, upload, khóa hay dữ liệu nghiệp vụ. Không chép các binary tool này đè lên thư mục Web/Worker. Không chạy lại các tool activation/backfill/cleanup cũ.
