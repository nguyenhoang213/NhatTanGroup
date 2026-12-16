# Rà soát nhóm quyền mặc định và lỗi sao chép ca — 13/12/2026

Chưa kết nối được VPS `14.225.255.18`: SSH BatchMode theo tài khoản Windows hiện hành bị từ chối xác thực. Không truy cập SQL VPS, không backup hay ghi dữ liệu Production trong phiên này. Theo phương án dự phòng đã được yêu cầu, đã tạo tool và hướng dẫn chạy trực tiếp trên VPS tại [tools/production-roles/README.md](../tools/production-roles/README.md).

## Authorization V2 hiện hành

- Engine dùng permission catalog hiện có, default deny, dependency bắt buộc, UserDeny ưu tiên UserAllow/Role/Default; kiểm tài khoản active/lockout, đúng một Identity role và scope hợp lệ.
- SuperAdmin phải khớp singleton AuthV2SuperAdmin với đúng một membership SUPERADMIN. Màn hình quản trị phân quyền giữ gate này, không có permission nghiệp vụ có thể thay thế.
- Scope nằm tại AuthV2UserScopes của tài khoản. OwnDepartment ràng buộc cả BranchID và DepartmentID; quyền Personal bị ép về Self. Không có scope mặc định trên role trong schema hiện có.
- AuthorizationConfigurationV2 thay đổi quyền dưới transaction Serializable và application lock AuthorizationV2.Configuration, tăng policy version và ghi audit. Tool triển khai dùng cùng bảng/lock và giữ nguyên trạng thái tài khoản/nhóm cũ.
- Quyền danh mục và endpoint được dùng lại. Không tạo permission/migration/startup seeder. Các preset liệt kê cụ thể từng code và endpoint liên quan, không dùng wildcard để tự mở rộng khi có permission mới.

Các giới hạn không thể giải quyết chỉ bằng khởi tạo grant:

1. Schedule resolver chỉ cho All/OwnBranch/CustomBranches; không thể cấp lịch quản lý OwnDepartment bằng cách ghi grant. Mẫu Trưởng bộ phận giữ OwnDepartment, không cấp lịch quản lý và không nâng scope.
2. DefaultPermissions cộng vào role. Để bảo đảm default deny và Kiểm soát nội bộ chỉ đọc, preflight dừng nếu nhóm mới sẽ kế thừa quyền ngoài preset. Không tự sửa global defaults hay user overrides.
3. AttendanceClosing.View còn cho người gửi/người duyệt phù hợp thu hồi kỳ công. WorkReports.View/WorkManagement.View cho lưu tùy chọn dashboard. Mẫu Kiểm soát nội bộ loại các quyền này; còn thiếu báo cáo công việc/chốt công và audit toàn hệ thống. Chưa có permission nghiệp vụ đọc audit tổng thể.
4. Employees.View hiện là cùng màn hình nhân sự, chưa có permission chi tiết chỉ cho một tập trường của Kế toán/IT. Scope và các quyền lương/sinh trắc riêng vẫn được giữ.
5. Schedules.Approve ở All còn cho xác nhận trực tiếp. Không đưa vào preset. Không đổi workflow hoặc tự thêm người duyệt. HCNS được cấp Approve/Reject đơn từ, nhưng vẫn phải đúng bước/người duyệt và trạng thái nghiệp vụ.

Danh sách và số quyền đề xuất: Ban giám đốc 72; HCNS 125; Kế toán 72; Quản lý cơ sở 65; Trưởng bộ phận 55; Nhân viên 46; IT 63; Kiểm soát nội bộ 4. Đây không phải số đã áp dụng Production. Nhóm đã tồn tại được giữ nguyên ngay cả khi chưa có grant; Employee được nhận diện là Nhân viên hiện hữu. Không đổi SuperAdmin/Admin/các nhóm cũ khác.

Tool --apply chỉ chạy sau preflight đạt và BACKUP COPY_ONLY + RESTORE VERIFYONLY thành công, trước transaction thay đổi. Backup đặt tại thư mục data SQL Server Linux trong container, tên duy nhất, không ghi đè. Khi không còn nhóm cần tạo, không backup dư hoặc tăng version. Không stop/start/restart dịch vụ.

## Lỗi tạo bản sao một ca làm việc

Người dùng xác nhận lỗi xảy ra khi tạo ca mới từ một ca trên VPS. Rà soát tìm thấy hai vấn đề trong mã hiện hành:

- GET WorkShift/Edit?copy=true tạo mã mới nhưng giữ nguyên tên cấu hình. POST tạo mới kiểm trùng tên và từ chối lưu nếu người dùng giữ tên cũ.
- Resolver phân quyền GET dựa trên id nên yêu cầu Shifts.Edit, trong khi thao tác thực sự là đọc ca nguồn và tạo ca mới.

Đã sửa mã nguồn:

- Tự đề xuất `Tên ca (bản sao)`, `Tên ca (bản sao 2)`... với kiểm trùng không phân biệt hoa/thường, trim khoảng trắng và giới hạn 100 ký tự. Giữ nguyên giờ/ngày, khoảng nghỉ, quy định chấm công, số công và chi nhánh. Giữ kiểm tra tên trùng phía máy chủ khi lưu; không sửa ca nguồn.
- GET sao chép yêu cầu Shifts.View + Shifts.Create, vẫn giữ CompanyBoundary cho danh mục. Sửa ca thường vẫn yêu cầu Shifts.Edit, lưu bản sao vẫn yêu cầu Shifts.Create.

Bản sửa chưa được deploy lên VPS. Bộ tool tạo nhóm quyền không phải gói cập nhật Website; không chép binary của tool đè Web. Cần publish Web thông thường trong một đợt cập nhật riêng, vì lệnh publish vận hành có thể restart Website và yêu cầu hiện tại đang giữ dịch vụ chạy.

## Kiểm thử đã thực hiện

- Build Release thành công, không cảnh báo/lỗi cho tool và dự án test.
- 2.370 quyết định AuthorizationEngineV2/evaluator cho 8 preset: grant chính xác, default deny, dependency, explicit deny, tài khoản inactive/nhiều role, thiếu scope, ranh giới Branch/Department/Self, chặn system administration và guard workflow.
- 9 kiểm thử riêng cho sao chép ca: tên/mã mới, giữ cấu hình/chi nhánh, không đổi ca nguồn, tên bản sao tiếp theo, giới hạn độ dài/hoa thường, quyền mở bản sao/sửa/lưu.
- Toàn bộ suite Authorization V2: 686 checks đạt, không mở kết nối database.
- Kiểm cú pháp Bash wrapper và git diff --check cho thay đổi liên quan.
- Đối chiếu catalog/endpoint của tool với Web trong gói Linux hiện hữu: khớp, không truy cập DB.

## AccessDenied ở modal Sao chép lịch

Sau đó người dùng báo thêm lỗi tải danh sách nguồn/người nhận ở modal Sao chép lịch trên VPS, phản hồi AccessDenied và tài khoản đăng nhập là admin.

Đã chẩn đoán **chỉ đọc HRM_DB hiện tại trên Windows** bằng cấu hình ProductionHost hiện hữu, không hiển thị chuỗi kết nối/mật khẩu và không thay dữ liệu:

- admin có đúng một role SuperAdmin, đang hoạt động, khớp AuthV2SuperAdmin singleton, VerifiedSuperAdmin=true.
- Scope All hợp lệ; Schedules.View và Schedules.Plan đều Allow từ SuperAdmin.
- Endpoint WorkSchedule/CopyPeople:GET qua chính resolver/runtime policy/evaluator trả AuthorizationPredicatesPassed.
- Đúng truy vấn controller CopyPeople trả 134 lựa chọn, không lỗi SQL; chỉ đọc, không in danh sách nhân sự.

Vì vậy, **trên bản hiện tại**, không phải thiếu cấu hình phân quyền chi nhánh. Cấu hình workflow chi nhánh dùng cho gửi/duyệt lịch, không phải điều kiện tải danh sách sao chép cho SuperAdmin. Chưa kết luận trạng thái DB/phiên đăng nhập/runtime thực trên VPS giống kết quả này vì chưa truy cập VPS được.

Tool có lệnh `--diagnose-copy admin` để thực hiện cùng kiểm tra trên VPS qua EnvironmentFile hiện hữu; không cần backup vì lệnh không ghi. Xem README. Nếu kết quả VPS vẫn Allow nhưng trình duyệt bị AccessDenied, cần kiểm URL request, phiên đăng nhập và runtime đang phục vụ, không tự thêm grant hoặc mở rộng scope.

JavaScript lịch đã được sửa để phân biệt AccessDenied (kể cả redirect tới /Account/AccessDenied), hết phiên, HTTP lỗi máy chủ và phản hồi sai định dạng. Đây là cải thiện thông báo, không giả coi nguyên nhân AccessDenied trên VPS đã được sửa.

## Xác định và sửa đúng lỗi modal sau khi tái hiện bằng Chrome

Kiểm tra gọi thẳng controller và kiểm tra GET CopyPeople ban đầu chưa đi qua đầy đủ bước dựng HTML và xem trước kế hoạch. Sau khi người dùng cung cấp ảnh localhost, đã tái hiện đúng hai lỗi trong Chrome trên fixture MVC/RAM:

1. GET tạo bản sao có Model.Id=null nhưng ModelState vẫn giữ `id` từ route. Razor ưu tiên ModelState, nên hidden Id vẫn là ID ca gốc; POST nhận ID cũ và mã mới, trả BadRequest 400. Đã xóa entry Id trong ModelState khi tạo bản sao. Kiểm thử HTTP đọc chính hidden Id từ HTML và gửi lại như trình duyệt.
2. Dropdown sao chép cho Tất cả nhân viên gửi BranchId=0 hợp lệ theo planner, nhưng resolver xem đó là ID chi nhánh không hợp lệ, chặn POST WorkSchedule/Plan với AccessDenied. Vì thế CopyPeople GET thành công không chứng minh bước xem trước thành công. Đã chấp nhận sentinel 0 chỉ với copy all/person, giữ cấm ID âm/branch=0 thật; copy all yêu cầu scope All. Bổ sung kiểm tài nguyên nhân viên nguồn/người nhận để ngăn đọc/chép vượt phạm vi.

Sau sửa, Chrome thực hiện: hidden ID bản sao rỗng, lưu bản sao trả 200/success; xem trước copy all trả 200 tại /WorkSchedule/Plan, không redirect AccessDenied. Các thao tác ghi này chỉ chạy trên fixture RAM, không HRM_DB. Các kiểm tra sao chép trong/ngoài chi nhánh, nguồn ngoài phạm vi và OwnDepartment đều giữ ranh giới.

Toàn bộ suite cập nhật đạt 696 checks; kiểm thử MVC HTTP/modal và Chrome đều đạt. Không thay vai trò, scope hay quyền của admin để xử lý lỗi.

Thẻ công việc trong lịch cá nhân đã sửa để kéo hết chiều rộng ô ngày và dùng chung chiều cao tối thiểu 164px; ngày hạn/hoàn thành nằm ở cuối thẻ. Chrome đo hai thẻ mẫu có cùng kích thước 214.8125 × 164px. Nội dung dài vẫn được phép mở rộng để không bị mất thông tin.

Chưa nghiệm thu SQL và trình duyệt VPS do thiếu kết nối. Tool kiểm chính role-list model/query và ma trận grant trước commit, cùng so sánh quyền hiệu lực mọi tài khoản trước/sau; bước kiểm màn hình trực tiếp bằng SuperAdmin vẫn cần thực hiện trên VPS theo README.
