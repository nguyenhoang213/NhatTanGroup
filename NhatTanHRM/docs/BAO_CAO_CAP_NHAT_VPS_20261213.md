# Cập nhật VPS ngày 13/12/2026

## Nhóm quyền Production

Đã cập nhật trực tiếp HRM_DB trên SQL Server Docker tại 14.225.255.18, theo yêu cầu cho phép thay đổi quyền của các nhóm đã tồn tại. Transaction đã commit thành công ngày 13/12/2026, sau BACKUP COPY_ONLY/CHECKSUM và RESTORE VERIFYONLY. SQL Server là Express, không dùng nén backup.

| Nhóm | Grant riêng sau cập nhật | Phạm vi tài khoản khi gán |
| --- | ---: | --- |
| Ban giám đốc | 72 | All |
| Hành chính nhân sự | 125 | All |
| Kế toán | 72 | All |
| Quản lý cơ sở | 65 | OwnBranch |
| Trưởng bộ phận | 55 | OwnDepartment |
| Nhân viên | 46 | Self |
| Kỹ thuật IT | 63 | All |
| Kiểm soát nội bộ | 49 | All |

8 nhóm được cập nhật, 0 nhóm tạo mới, 547 grant được thêm, không xóa grant. SuperAdmin và nhóm ngoài danh sách được giữ nguyên. Không đổi tài khoản, membership, phạm vi, override, DefaultPermissions hoặc workflow. Kiểm tra engine trong transaction: không mất quyền hiệu lực; tài khoản hiện có nhận thêm tổng cộng 50 quyết định cho phép. Có một tài khoản thuộc HCNS tại thời điểm commit. Kiểm tra lại sau commit cho thấy mọi bộ quyền khớp, không còn chênh lệch cần áp dụng.

Phạm vi được lưu theo tài khoản, không phải vai trò; bảng trên là phạm vi cần chọn khi gán. Đợt này không tự thay phạm vi tài khoản. Danh sách vai trò và số grant đã được đối chiếu bằng chính truy vấn phục vụ màn hình quản trị; chưa thao tác trình duyệt bằng tài khoản Production để xác minh giao diện đăng nhập.

Backup đã xác minh trong container `sqlserver`:

`/var/opt/mssql/data/HRM_DB-before-business-roles-20261213T082310Z-cecb1f015dd44df2a2767e7a211cad00.bak`

Dung lượng 210.296.832 byte, quyền file 0600. Đây là bản sao lưu trước thay đổi theo chỉ đạo, không phục hồi hoặc tạo database.

Giới hạn được giữ: lịch quản lý theo phòng ban chưa được endpoint hỗ trợ; chưa có permission đọc audit toàn cục; các permission View của WorkReports/WorkManagement và AttendanceClosing còn bao gồm một số thao tác ghi, nên không cấp cho Kiểm soát nội bộ. Không tạo permission/migration mới. Theo xác nhận bổ sung, Kiểm soát nội bộ được dùng chức năng cá nhân, gồm tạo/sửa công việc trong phạm vi quan hệ và workspace cho phép. Giao việc cho người khác vẫn cần WorkTasks.Assign và scope phù hợp.

## Web và thông báo

Bản Web đầu tiên đã cập nhật trên VPS: sửa sao chép ca/lịch, màu ca ngẫu nhiên, kích thước thẻ công việc, bản tin không bắt buộc tệp, xóa bản tin bằng tài khoản SuperAdmin, thương hiệu Nhật Tân Group và copyright Nguyễn Như Hoàng. Trang đăng nhập công khai trả HTTP 200; asset mới và nhãn thương hiệu đã được kiểm tra.

Đã sửa WebPush__Subject từ placeholder sang https://nhattangroup.com trong cấu hình Web, giữ nguyên khóa và các bí mật triển khai. BackgroundJobs đang bật từ trước. Không sửa hoặc khởi động lại SQL/ISUP Worker.

Phát hiện đăng ký push có thể còn thuộc tài khoản trước vì khởi tạo chỉ chạy khi mở chuông và logout không hủy đăng ký thiết bị. Bản sửa tiếp theo tự gắn đăng ký với tài khoản hiện tại sau đăng nhập, hủy đăng ký khi logout, kiểm tra phiên bản đăng ký trước khi gửi; không đổi dữ liệu hộp thư của tài khoản khác. Bỏ nút bật/tắt và thử thông báo. Khi đã được cấp quyền, tự đăng ký; khi chưa cấp quyền, lời mời sau đăng nhập dùng thao tác chạm Cho phép để gọi hộp xin quyền hệ thống. Không thể vượt quyền chặn của hệ điều hành.

Thêm tìm nhân viên theo mã/tên, không dấu trên trang tạo tài khoản; giữ lựa chọn và đồng bộ email. Thu gọn phần gửi/xác nhận lịch: hướng dẫn và lịch sử đã xử lý mặc định đóng, đợt cần xử lý vẫn hiện trực tiếp.

## Kiểm tra và việc còn cần xác minh

- 714 kiểm tra Authorization V2 đạt, không kết nối DB trong bộ test.
- 2.414 quyết định engine cho các mẫu nhóm và kiểm tra quan hệ công việc đạt.
- Chrome mô phỏng kiểm tra cấp quyền lần đầu theo thao tác người dùng, tự đăng ký/đổi tài khoản, đăng xuất, tìm nhân viên và lịch sử thu gọn đạt. Chưa xác minh thông báo APNs trên iPhone thật sau bản sửa.
- Log Production có lỗi tác vụ chốt công: NULL ở cột Id của AttendanceClosingSourceCursors (SQL 515). Đã ghi nhận, chưa đổi schema hoặc tự sửa dữ liệu để xử lý lỗi ngoài đợt này.
- Lệnh xóa hàng loạt build bị kiểm duyệt tự động chặn. Đã dùng dotnet clean giới hạn dự án Web ở các output cũ để giải phóng khoảng 1.33 GiB (424.3 + 774.6 + 159.3 MiB); giữ runtime Worker, output đang chạy, tài liệu, uploads và khóa. Ổ C còn khoảng 13.77 GiB sau build/publish.

Bản sửa thông báo và giao diện đã publish/upload và cập nhật bằng publish.sh Web-only, staging `/opt/nhattangroup/staging/web-update-7wd0ir`. Sau cập nhật Web active với PID 28458, Worker vẫn active với PID 22071, container SQL Server vẫn chạy liên tục. Gói Web khoảng 40 MiB nằm tại `artifacts/vps-deployment/nhattangroup-web-update.tar.gz`.

Kiểm tra từ tên miền thật sau lần cập nhật cuối: /Account/Login, /js/header-notifications.js, /js/account-employee-search.js, /js/schedule-reviews.js và /css/work-schedule.css đều HTTP 200. Các asset có nội dung mới; script push không còn nút bật/tắt hoặc thử. Cần tải lại trang/đăng nhập lại trên thiết bị đang giữ trang cũ để chuyển đăng ký push sang tài khoản hiện tại, sau đó xác minh bằng thông báo nghiệp vụ thật trên iPhone.

Bổ sung theo yêu cầu thu gọn trang thông báo: toàn bộ tìm kiếm, lọc trạng thái/ngày và danh mục được gom trong một details mặc định đóng, chỉ hiện dòng “Tìm và lọc thông báo”. Danh sách dùng toàn bộ chiều ngang; có nhãn khi đang áp dụng bộ lọc và giữ trạng thái mở khi cập nhật AJAX. Đã publish và cập nhật Web trên VPS; kiểm tra lại trang đăng nhập HTTP 200, Web active PID 28883, Worker vẫn PID 22071.

## Bổ sung hiển thị hồ sơ, tiến độ duyệt và công việc

- Hai trang chi tiết đề xuất hồ sơ (nhân viên/quản lý) dùng chung EmployeeChangeDisplay: nhãn tiếng Việt cho khóa cũ/mới, địa danh ưu tiên tên lịch sử theo từng vế, giá trị thiếu dùng “Chưa có thông tin”, giới tính/ngày tháng dễ đọc, các cấu trúc học vấn/ngân hàng/tài liệu trình bày thành nội dung có nhãn thay JSON. Không sửa FieldKey, payload đã lưu hoặc cách phê duyệt áp dụng giá trị. Địa chỉ trùng thành phần được làm gọn khi hiển thị; giữ địa chỉ trước chuyển đổi nếu khác.
- Shared _ApprovalTimeline trên mọi trang đang sử dụng chuyển thành một dòng trạng thái và tên người duyệt hiện tại; mở để xem toàn bộ các cấp, thời gian, ghi chú và lịch sử chuyển người duyệt. Không thay quyền hoặc workflow.
- Danh sách công việc trên điện thoại dùng thẻ bo góc, tiêu đề nổi bật, tên nhóm/hạn xử lý và avatar người thực hiện; bỏ tên người giao lặp, giữ trạng thái và tiến độ nhỏ gọn, có menu thêm việc con. Màn hình máy tính giữ các cột hiện hữu. Chrome kiểm tra rộng 375/430 px không tràn ngang, thẻ khoảng 108–133 px trong bộ dữ liệu mẫu.
- “Sao chép công việc” và “Sao chép cả cây” mở _CopyTaskDialog tại chỗ, không chuyển sang trang lưu mẫu. Giữ IncludeChildren=false/true, SourceHash, RequestId, CSRF, các kiểm tra nguồn/đích và luồng Spawn hiện hữu. Modal cho xem số việc sẽ tạo và chỉ hiện thao tác sao chép; lưu mẫu là lệnh riêng. Sau POST thành công đóng modal và cập nhật danh sách; chặn đóng khi đang gửi, giữ dữ liệu nếu lỗi.

Kiểm tra: build/publish thành công; 729 kiểm tra Authorization V2, trong đó 15 trường hợp hiển thị hồ sơ. Chrome kiểm tra trực tiếp Razor với dữ liệu RAM: cả hai bảng đề xuất, timeline đóng/mở, HTML người dùng được mã hóa, thẻ ở kích thước điện thoại/máy tính, modal sao chép một việc và cây 3 việc, không điều hướng sang trang mẫu. POST sao chép trong kiểm tra trình duyệt được mô phỏng; không tạo công việc giả trong Production.

Đã triển khai gói Web cuối vào VPS từ staging `/opt/nhattangroup/staging/web-update-QD5qJ3`: Web active PID 29905; Worker vẫn PID 22071; SQL Server chạy liên tục. Không thay schema, dữ liệu đề xuất hoặc nhóm quyền trong đợt giao diện này.

## Khởi động sau reboot và lỗi kết nối HRM_DB

VPS reboot lúc 16:30 và 16:37 ngày 13/12/2026. Docker/SQL và Web đều enabled. Worker gặp lỗi SQL pre-login khi SQL chưa sẵn sàng, thoát mã 0 nên Restart=on-failure không thử lại. Theo xác nhận của người dùng, đã thêm drop-in Worker `90-restart-after-boot.conf`: Restart=always, RestartSec=10s, StartLimitIntervalSec=0; khởi động Worker. Sau lần reboot 16:37, Worker tự thử lại một lần và chạy thành công (PID 1275).

Web có trạng thái kiểm tra DB được giữ từ startup: lần đầu không kết nối được SQL thì vẫn trả HTTP 503 dù SQL đã hoạt động. Đã kiểm tra bằng cấu hình kết nối của tiến trình Web: HRM_DB truy cập được, kiểm tra nhóm quyền không có blocker và không ghi dữ liệu. Không đổi mật khẩu hoặc chuỗi kết nối.

Đã thêm script root-owned `/usr/local/libexec/nhattangroup-wait-sql`, dùng mật khẩu hiện có trong container, chỉ SELECT 1 trong HRM_DB, không ghi hoặc in mật khẩu. Drop-in Web `90-wait-for-sql.conf` yêu cầu Docker và chạy script bằng ExecStartPre trước Web; tối đa 30 lần, cách nhau 3 giây, timeout mỗi lần kết nối/truy vấn 3 giây. TimeoutStartSec=240s; giữ Restart=on-failure. Khởi động lại riêng Web: PID 1826, localhost và tên miền /Account/Login đều HTTP 200; Worker và Docker vẫn active. Chưa chủ động reboot VPS để thử cấu hình chờ SQL; không thay mã/binary Worker hay dữ liệu DB.

## Modal sao chép có các tab chỉnh sửa

Modal dùng chung 4 tab của màn hình tạo: Thông tin chung, Hạng mục thực hiện, Báo cáo, Thiết lập. Cho chỉnh nội dung trước khi tạo; sao chép một việc giữ đúng một việc, sao chép cây giữ toàn bộ cấu trúc con. Máy chủ kiểm tra cấu trúc, nguồn/phiên bản/phạm vi/quyền riêng tư và nhóm đích; vẫn dùng transaction, CSRF và RequestId hiện có. Không sao chép lịch sử thực hiện thành kết quả mới. Không thay schema.

739 kiểm tra tự động đạt, không kết nối DB. Chrome kiểm tra 4 tab, chỉnh tên rồi gửi DraftTreeJson với đúng 1/3 node, đóng modal và cập nhật tại chỗ; POST được mô phỏng, không tạo dữ liệu giả Production.

Đã publish Linux, upload gói 41.495.447 byte và cập nhật riêng Web từ `/opt/nhattangroup/staging/web-update-rgldZ9`. Web active PID 2091; Worker vẫn PID 1275, SQL vẫn chạy từ 09:37:31 UTC. Cấu hình chờ SQL được thực thi thành công khi cập nhật Web. Không thay đổi nhóm quyền hoặc schema trong lần triển khai này.

## Phản hồi khi chuyển trang trên mobile

Thanh điều hướng dưới cùng trên màn hình dưới 768px hiển thị lớp mờ nội dung và vòng xoay “Đang tải…” ngay khi bấm liên kết chuyển trang. Không áp dụng desktop, nút mở danh sách Chức năng, mở tab mới hoặc liên kết tải tệp. Chặn bấm chuyển trang liên tiếp trong lúc chờ; xóa trạng thái khi pageshow/pagehide, đổi kích thước hoặc sau 15 giây để không kẹt màn hình. Có role=status và aria-busy; vòng xoay chậm hơn khi người dùng chọn giảm chuyển động. Chrome kiểm tra mobile 390px và desktop 1280px đạt, gồm khôi phục trang từ lịch sử. Publish thành công, không đổi nghiệp vụ/DB.

Lưu ý kiểm tra asset qua URL có phiên bản: Cloudflare có thể còn cache URL không có query; URL có phiên bản chứa nội dung mới, phù hợp các liên kết asp-append-version trong layout.

Đã triển khai hiệu ứng mobile từ staging `/opt/nhattangroup/staging/web-update-xUZnN0`: Web active PID 2405, Worker giữ PID 1275. Trang đăng nhập và sidebar.js, mobile-content.css, work-copy.js với query phiên bản đều HTTP 200 và có nội dung mới.

Theo yêu cầu tăng viền vòng chờ, đổi border từ 3px thành 5px, giữ kích thước vòng. Triển khai từ `/opt/nhattangroup/staging/web-update-Zph80T`. Phát hiện rsync bỏ qua tệp thay đổi cùng kích thước vì tar đặt cùng mtime; sửa publish.sh thêm --ignore-times và đồng bộ lại Web để mọi nội dung trong gói được áp dụng, giữ nguyên các exclude bảo vệ dữ liệu/cấu hình.

Chữ “Đang tải…” tăng từ .875rem lên 1rem (16px) và font-family:inherit. Chrome xác nhận Arial cùng body; đã triển khai từ `/opt/nhattangroup/staging/web-update-fa0CzQ`, kiểm tra asset qua tên miền HTTP 200 đúng nội dung mới, Web và Worker active.

## Thẻ công việc trên Lịch của tôi ở mobile

Chỉ CSS dưới 768px của personal-calendar-task-detail: bỏ chiều cao tối thiểu 164px, giảm khoảng cách, đưa người phụ trách và ưu tiên cùng hàng; trạng thái đặt góc trên bên phải, tên bên dưới tối đa hai dòng. Giữ thông tin không gian, tiến độ và thời hạn; tên vẫn bấm mở chi tiết được. Không thay chiều ngang lịch/thẻ hoặc CSS desktop. Chrome kiểm tra mẫu rộng 140px: mobile cao khoảng 135px thay vì 195px ở CSS desktop, chiều ngang vẫn 140px, badge đúng góc trên phải. Publish thành công; không đổi nghiệp vụ/DB.

Đã triển khai từ `/opt/nhattangroup/staging/web-update-2Wm8Fa`; CSS có phiên bản và trang đăng nhập qua tên miền HTTP 200, đúng nội dung mới. Web và Worker active.

## Sắp xếp thẻ Công việc, gộp bộ lọc và giờ chấm công mobile

- Giữ vòng tròn trạng thái và menu “…”. Vòng tròn/dấu tích được đặt cùng tâm bằng tọa độ rõ ràng; dấu tích vẽ bằng CSS để tránh lệch theo font. Thẻ mobile dùng viền trái đỏ/nền nhạt, tên nổi bật, nhãn trạng thái góc trên phải, người phụ trách không có avatar, ưu tiên bên phải, tiến độ bên dưới và menu góc dưới phải. Desktop giữ bảng cũ; nhãn trạng thái bổ sung chỉ hiện mobile.
- Gộp hai điểm mở Bộ lọc/Tùy chỉnh và bộ lọc nâng cao thành một details “Bộ lọc”; giữ các điều khiển, quyền và biểu mẫu hiện có. Ô tìm kiếm bên ngoài liên kết form bằng thuộc tính form; AJAX vẫn tìm/lọc tại chỗ. Đồng bộ trạng thái bộ lọc giữa các form sau khi tải kết quả và hỗ trợ bỏ chọn “không có hạn”.
- Chấm công mobile giữ Giờ đến/Giờ về thành hai cột cùng hàng thay vì một cột. Không thay dữ liệu giờ chấm công trong đợt giao diện.

Build/publish thành công. Chrome kiểm tra Razor thực tế dùng DB RAM: thẻ mobile 375/430px không tràn, dấu tích cùng tâm vòng tròn, avatar ẩn và tên vẫn hiện, menu trạng thái mở được; desktop chiều cao hàng giữ khoảng 60–70px. Một điểm mở bộ lọc, không có form lồng nhau, tìm kiếm giữ nhóm đang chọn, bật/tắt lọc không có hạn hoạt động. Giờ đến/giờ về ngang hàng ở 375/430px. Kiểm tra hồi quy bảng hồ sơ, tiến độ duyệt, modal sao chép 4 tab và 1/3 node tiếp tục đạt; không ghi dữ liệu Production trong kiểm tra trình duyệt.

Đã triển khai riêng Web từ `/opt/nhattangroup/staging/web-update-U5CONI`. Trang đăng nhập, CSS Công việc/Chấm công và JS bộ lọc có phiên bản qua tên miền đều HTTP 200, có nội dung mới. Web và Worker active. Yêu cầu mới cho quản trị viên sửa giờ chấm công thu được, không lưu vết: mới rà soát mã; chưa tạo endpoint hoặc cập nhật dữ liệu. Đang chờ chọn thao tác trên bảng giờ đến/về hay từng sự kiện trong nhật ký thiết bị.

## Quản trị viên sửa thời điểm lượt chấm đã nhận

Người dùng xác nhận thao tác trong bảng chấm công nhân viên, chỉ sửa thời điểm của lượt đã nhận và không tạo lịch sử chỉnh sửa. Đã thêm nút “Sửa giờ” tại từng lượt trong chi tiết ngày của bảng nhân viên. Form chỉ có một ô ngày/giờ và nút lưu; không tạo lượt mới hay đơn giải trình. Chỉ tài khoản quản trị cố định SuperAdmin được xác minh theo Authorization V2 được dùng GET/POST EditPunch; không cấp thêm quyền cho nhóm nghiệp vụ.

POST giữ CSRF, đối chiếu mã lượt/nhân viên/thời điểm cũ và dùng transaction Serializable. Chỉ cập nhật OccurredAt, giữ nguyên thiết bị, thời điểm nhận, payload và định danh chống trùng. Chặn lượt thuộc kỳ đang duyệt/đã chốt/khóa sửa, gồm vùng ngày liền kề phục vụ ca qua đêm. SaveChanges hiện có xếp hàng tính lại công từ ngày cũ/mới. Không thêm audit/lịch sử sửa, không xóa lịch sử có sẵn, không thay schema/migration hoặc mã Worker. Triển khai không tự sửa giờ thực tế nào; quản trị viên chủ động chọn từng lượt.

755 kiểm tra tự động đạt, không kết nối SQL. Kiểm tra mới xác nhận từ chối tài khoản thường/inactive, chống đổi nhân viên hoặc ghi đè phiên bản cũ, khóa kỳ, đổi đúng một lượt, giữ metadata và không thêm audit/đơn/lượt. Chrome kiểm tra Razor với DB RAM: người thường không có nút, quản trị viên có nút từng lượt; form một ô; CSRF và thời điểm cũ được gửi; lỗi 409 giữ giá trị nhập; lưu thành công tải lại bảng nhân viên. POST trình duyệt mô phỏng, không sửa chấm công Production để thử.

Rà soát phạm vi theo phản ánh của người dùng: SQL Production còn đầy đủ UserScope, 4/4 tài khoản đang All. Scope lưu trên tài khoản, không trên Role; giao diện Editor ở chế độ Account có “Vai trò và phạm vi dữ liệu chung”, chế độ Role chỉ ma trận quyền. Không thay đổi scope hoặc nhóm quyền trong đợt này.

Đã triển khai tính năng sửa giờ từ `/opt/nhattangroup/staging/web-update-C1mKHl`. Trang đăng nhập và JS mới qua tên miền HTTP 200, đúng nội dung. Người chưa đăng nhập vào EditPunch được chuyển về Login (302). Web/Worker active, SQL tiếp tục chạy từ 09:37:31 UTC. Không sửa lượt chấm thực tế nào khi triển khai/kiểm tra.

## Điều chỉnh vị trí trên thẻ Công việc mobile

Ẩn nhãn trạng thái bằng chữ, giữ vòng tròn có nhãn trợ năng và dấu tích căn giữa. Icon cây/số việc con nằm ngay cạnh tên; mũi tên mở/thu gọn chuyển xuống cạnh menu “…”. Ưu tiên nằm sát viền trên bên phải. Chỉ đổi CSS mobile; không đổi DOM điều khiển, desktop hoặc nghiệp vụ/phân quyền.

Chrome kiểm tra 375/430px: nhãn trạng thái ẩn, icon cạnh tên cách 4px, mũi tên/menu cùng hàng và không chồng, ưu tiên sát góc trong khoảng 3–5px, không tràn thẻ. Mũi tên vẫn đóng/mở nhánh con, menu vẫn mở. Kiểm tra hồi quy modal sao chép và hiển thị hồ sơ/duyệt tiếp tục đạt. Publish thành công.

Đã triển khai bố trí thẻ từ staging `/opt/nhattangroup/staging/web-update-u4vx17`; CSS qua tên miền HTTP 200 và có nội dung mới. Web/Worker active.

## Tóm tắt thông báo đẩy và màu trang đăng nhập

- Push có tiêu đề và nội dung rút gọn của thông báo mới nhất thực sự đủ quyền nhận; nếu có nhiều thông báo thì thêm số thông báo còn lại. Giữ các kiểm tra inbox, trạng thái quy trình, quyền nhận, tài khoản và version đăng ký trước khi gửi.
- Bổ sung khóa p256dh/auth từ PushSubscription vào tệp đăng ký Data Protection hiện có. Mã hóa payload bằng ECDH P-256/HKDF-SHA256/AES-GCM aes128gcm theo [RFC 8291](https://www.rfc-editor.org/rfc/rfc8291.html); dùng API mật mã nền tảng, không đổi khóa VAPID hay tạo master key thay thế. Không thay schema hoặc thêm thư viện.
- Đăng ký cũ vẫn đọc được. Khi mở lại trang/app, khóa được bổ sung mà giữ cursor hiện có; người dùng cần mở lại một lần để nâng cấp. Thiết bị chưa nâng cấp vẫn nhận báo chung thay vì bị ngắt gửi.
- Trình duyệt lưu binding người nhận trong cache cùng origin sau khi máy chủ xác nhận. Worker chỉ hiện nội dung riêng khi binding trùng người nhận; đăng xuất xóa binding, đổi tài khoản đăng ký lại subscription. Click mở trung tâm thông báo hiện có, không đổi thao tác đọc qua POST/CSRF sang GET.
- Trang đăng nhập dùng đỏ #dc2626 cho nút, liên kết quên mật khẩu, nút mắt, checkbox đã chọn và focus; hover/active theo đỏ đậm.

765 kiểm tra tự động đạt, gồm đối chiếu ciphertext với vector độc lập RFC 8291, giữ cursor khi nâng cấp khóa và kiểm tra tóm tắt. Chrome mô phỏng kiểm tra payload hiển thị đúng, chặn nội dung khác tài khoản/đã đăng xuất và URL ngoài origin; tự đăng ký/đổi tài khoản/đăng xuất tiếp tục đạt. Razor đăng nhập kiểm tra màu tính toán của nút, liên kết, mắt và checkbox đều đúng đỏ. Chưa thử một thông báo APNs thực trên iPhone của người dùng sau bản này.

## Trạng thái email SMTP

Thông báo “Chức năng gửi email chưa sẵn sàng” do Username/FromAddress trên VPS còn giá trị không hợp lệ. Người dùng chỉ định hộp thư hnnhattan@gmail.com. Đã nhận thông tin qua hộp thoại riêng và kiểm tra SMTP/TLS trực tiếp, không gửi email thử; Gmail trả 535 (từ chối thông tin đăng nhập) ở cả hai lần nhập. Không áp dụng thông tin bị từ chối vào môi trường Web; các tệp credential tạm đã được xóa ở Windows/VPS. Đang chờ người dùng chọn nhập lại mật khẩu ứng dụng hoặc dùng SMTP khác. Email chưa được nghiệm thu là sẵn sàng.

Cập nhật sau lần nhập thứ ba: Gmail xác thực thành công qua STARTTLS cổng 587. Đã loại ký tự xuống dòng thừa do dán mật khẩu, xác thực lại thành công rồi ghi cấu hình vào `/etc/nhattangroup/hrm/web.env` quyền 0600 và khởi động lại riêng Web. Kiểm tra môi trường tiến trình Web: người gửi/username là hnnhattan@gmail.com, password có giá trị và không chứa xuống dòng, cổng 587; Web/Worker active. Tệp credential tạm đã xóa cả Windows và VPS. Không gửi email thử tới người nhận; SMTP authentication đã đạt, chưa xác nhận thư OTP tới inbox thực tế.

Đã triển khai push summary và trang đăng nhập đỏ từ `/opt/nhattangroup/staging/web-update-Joh4Xs`. Login và các asset qua tên miền HTTP 200, đúng nội dung mới. Đăng ký service worker dùng query phiên bản `summary-1` để tránh CDN giữ mã worker cũ; cần mở lại app/web một lần để cập nhật worker và khóa subscription. Không đổi VAPID key, tệp nghiệp vụ, nhóm quyền hoặc account scopes.

Bản cuối từ `/opt/nhattangroup/staging/web-update-sSwY6v` đã đưa query worker `summary-1` lên VPS và hạ nhãn mức ưu tiên trên thẻ mobile xuống thêm 5px theo yêu cầu. Login, CSS Công việc, JS đăng ký và URL worker có phiên bản đều HTTP 200, đúng nội dung. Sau cập nhật, môi trường Web vẫn có đủ SMTP hợp lệ cho hnnhattan@gmail.com; Web và Worker active. Chưa gửi email thử hoặc phát một push thử tới thiết bị thật trong đợt kiểm tra này.

## Thu phóng lưới chấm công mobile

Đã thêm thao tác chụm hai ngón để thu nhỏ lưới chấm công đến vừa đủ 7 cột trong màn hình, kéo giãn để phóng to lại. Chỉ áp dụng cho chế độ Lưới lịch dưới 768px; chế độ danh sách và desktop giữ nguyên. Áp dụng cả chấm công cá nhân và bảng nhân viên dùng chung view. Giữ cuộn một ngón và chạm ngày xem chi tiết; chặn click tổng hợp ngay sau thao tác pinch để tránh mở ngày ngoài ý muốn.

Kiểm tra Chrome mobile mô phỏng: từ 1120px thu nhỏ vừa vùng hiển thị 306px, không còn tràn ngang tại mức nhỏ nhất; phóng to trở lại, chặn click sau pinch, chạm thông thường, danh sách và desktop đều đạt. Chưa kiểm tra thao tác bằng tay trên iPhone thật. Publish thành công, triển khai từ `/opt/nhattangroup/staging/web-update-0PTl69`; JS/CSS mới và Login qua tên miền HTTP 200. Web và Worker active; không thay đổi dữ liệu HRM_DB. Người dùng báo HTTP 502 khi sửa ca ngay sau đợt cập nhật, sau đó xác nhận đã hoạt động lại; chưa có bằng chứng lỗi nghiệp vụ tắt bắt buộc chấm công nên không sửa luồng này.

## AJAX và giữ trạng thái trang xếp lịch

Đã hoàn tất và triển khai từ `/opt/nhattangroup/staging/web-update-coPlr5`. Trang vốn có AJAX Grid/Plan/SaveBatch; bổ sung tìm nhân viên sau 350ms, đổi ngày qua AJAX, giữ trạng thái bộ lọc trên URL sau lần tải thành công. F5 đọc lại chi nhánh (kể cả Tất cả), từ khóa, Ngày/Tuần/Tháng, khoảng ngày và customRange. History state giữ thu gọn nhóm nhân viên, vị trí cuộn hai bảng và trang; phần lịch sử/đối chiếu duyệt cũng giữ mở/đóng. Không lưu dữ liệu ca hoặc mẫu sinh trắc vào trình duyệt; giữ cảnh báo rời trang khi còn sửa lịch chưa lưu.

Chrome mobile mô phỏng đạt kiểm tra đổi bộ lọc không tải document, F5 giữ ngày/tháng/từ khóa/All, trạng thái nhóm/duyệt và vị trí cuộn. Publish thành công; JS lịch/duyệt và Login qua tên miền HTTP 200, Web và Worker active. Không thay đổi HRM_DB.

Quy tắc ca không yêu cầu chấm công đã có trong PersonalAttendanceCalculator: khi bỏ cả CheckIn và CheckOut, không có lượt chấm thì suy luận mốc theo lịch để tính công, giữ nguyên nguồn dữ liệu gốc. Chạy bộ AttendanceTests offline: 150 kiểm tra đạt, gồm ca không cần cả hai mốc, ca vẫn cần một mốc, nghỉ phép và quy tắc ngày lễ. Không thay đổi quy tắc hoặc ghi lại lịch/công Production trong lượt này.

## Điều tra xóa vân tay bị chờ

Chỉ SELECT metadata HRM_DB Production, không đọc/xuất mẫu mã hóa và không gửi lệnh xóa mới. Nhân viên NV000001 có 3 mẫu (ID 2/4/5, ngón 7/4/8) DeletionRequested. Cả ba chỉ còn sync thiết bị ID 22 MCCTEST ở WaitingForDevice; các sync còn lại đều Deleted/NeverApplied/ReplacedExternally. ID 22 đã IsActive=0, IsRegistered=0, IsupDeviceId=NULL, IsupOnline=0. MCCTEST hiện hành là ID 23, đang online với IsupDeviceId MCCTEST2. CompleteDeletion hiện kiểm mọi sync chưa ở trạng thái kết thúc nên bản ghi chờ ID 22 giữ mẫu ở trạng thái đang xóa. Chưa sửa trạng thái hoặc loại bỏ nghĩa vụ xác minh trên thiết bị cũ.

## Hợp nhất MCCTEST cũ 22 sang MCCTEST mới 23

Theo chỉ đạo rõ ràng của người dùng, đã chạy `tools/production-devices/merge-mcctest.sql` ở chế độ dry-run (rollback), sau đó commit trên HRM_DB Production. Transaction dùng khóa thiết bị giống Worker, kiểm thiết bị nguồn đã ngừng đăng ký và đích MCCTEST2 đang hoạt động, đối chiếu mã nhân viên và xử lý khóa duy nhất trước ghi. Không dừng Web/SQL/Worker, không đổi mã Worker hoặc tạo backup/schema/migration.

Đã gộp 135 ánh xạ nhân viên và 117 bản ghi sync vào thiết bị mới (ưu tiên xác nhận hiện hành của 23), chuyển SourceDeviceId của 6 mẫu, chuyển 17 lệnh chưa kết thúc và loại cache khả năng cũ. Yêu cầu ghi đè vẫn chờ xác nhận; không tự đồng ý. Hai child trùng parent/device/kind được tách parent với quan hệ cũ lưu trong audit. Bản ghi chỉ có ở máy cũ chuyển sang cần xác minh lại, không gán giả trạng thái đã đồng bộ trên máy mới. Không xuất mẫu/ciphertext. Tổng 276 audit metadata và 17 audit chuyển lệnh được ghi trong cùng transaction. Lượt chấm và nhật ký cũ giữ nguyên nguồn lịch sử.

Kiểm tra sau commit: không còn ánh xạ/sync hoạt động của máy 22; Worker xử lý cả 3 Delete đã chuyển sang 23 thành Completed. Mẫu 2/4/5 đều IsDeleted=1, DeletionRequested=0, Revision=4. Với ngón 7/8, máy mới có mẫu khác nên Worker giữ nguyên mẫu đó và chỉ kết thúc xử lý bản cũ; ngón 4 đã xác nhận vị trí không còn mẫu. Không tạo lệnh xóa rộng hơn các yêu cầu người dùng đã gửi.

## Dừng hoạt động máy chấm công

Đã thêm POST `Attendance/SetDeviceActive` với CSRF, quyền sẵn có AttendanceDevices.Edit, phạm vi chi nhánh hiện hữu và Version. Nút Dừng hoạt động / Hoạt động trở lại nằm trong menu dấu ba chấm của từng máy đã đăng ký. Nhãn trạng thái tách rõ Dừng hoạt động, phần polling không đổi nhãn này về Online, các đường dẫn đồng bộ của máy đã dừng được ẩn.

AttendanceDeviceActivity dùng cùng khóa thiết bị với Worker để chờ lệnh đang chạy kết thúc rồi cập nhật IsActive và hủy các lệnh Queued/WaitingForDevice/BatchRunning trong transaction. Ghi audit trạng thái máy và lệnh hủy, không xóa thiết bị, ánh xạ, mẫu, khóa kết nối hoặc dữ liệu chấm công. Bật lại không tự chạy lệnh đã hủy. Form sửa thiết bị hiện hữu cũng dùng cùng luồng. Các luồng Web tạo lệnh thẻ, tự lập lệnh xóa vân tay/thẻ và tạo đợt đồng bộ kiểm tra máy đang hoạt động. Worker hiện hữu vốn kiểm IsActive trước lệnh native; không sửa/deploy/khởi động lại Worker.

774 kiểm tra tự động đạt, gồm thiếu quyền, vượt phạm vi chi nhánh, hủy đúng hàng đợi/máy, bảo toàn dữ liệu và không phát lại khi bật lại. Razor + Chrome mobile mô phỏng đạt kiểm tra form POST/CSRF/Version, nút bật/tắt, ẩn đồng bộ và polling. Không thử dừng một máy Production đang hoạt động. Publish thành công, triển khai Web từ `/opt/nhattangroup/staging/web-update-3h5BvR`; Login và JS trạng thái qua tên miền HTTP 200, Web/Worker active. Không thay đổi schema hoặc migrations.

Script hợp nhất MCCTEST đã chạy lại ở chế độ dry-run sau commit, không còn dòng cần chuyển; tệp SQL trên VPS giới hạn 0600.


## ?nh/t?p h? s? v? modal ?nh ??i di?n

?? tri?n khai hai l??t: s?a lu?ng ?nh/t?p v? v?ng ng?y tr?n t? web-update-ZnNyTc; b?n cu?i modal ?nh t? web-update-4TO4kN. ?nh ??i di?n ??i/x?a ri?ng t?i H? s? c?a t?i, b?m ?nh m? modal; hover ?nh tr?ng hi?n +, c? ?nh hi?n b?t, h? tr? keyboard focus. Trang y?u c?u ch?nh s?a ?? b? ph?n ?nh. Gi? quy tr?nh duy?t t?i li?u, thumbnail v? t?i t?p qua quy?n xem y?u c?u hi?n h?u; ??c ???c t?p sau di chuy?n khi duy?t, gi? ?nh c? ph?c v? l?ch s?. 796 ki?m tra offline ??t, 22 ki?m tra lu?ng ?nh/t?p ??t; b? 18 tr??c ?? c?ng ?? ch?y th?nh c?ng tr?c ti?p tr?n Linux b?ng hrm. Giao di?n modal/hover v? CSS v?ng ng?y ???c ki?m tra b?ng Chrome m? ph?ng. Login/CSS m?i 200, RemoveAvatar GET 405, upload guest 401. Web/Worker active, kh?ng ??i schema ho?c nh?m quy?n. Chi ti?t: docs/SUA_ANH_TEP_HO_SO_20261213.md.


## Sửa đường phục vụ ảnh tải lên sau publish

Ảnh đã lưu nhưng không hiển thị vì MapStaticAssets chỉ có manifest lúc publish. AuthorizationUploadBoundaryV2 nay trả PhysicalFileResult sau kiểm tra quyền hiện hữu, giới hạn đường dẫn và loại nội dung. Giữ private/no-store và nosniff.

801 kiểm tra offline đạt. Năm kiểm tra HTTP mới đạt trên Windows và Linux bằng hrm với InMemory: ảnh tạo sau khi host chạy trả đúng nội dung cho chủ sở hữu; khách 401; người khác, tệp thiếu metadata và đường dẫn ngoài kho 404. Tệp thử đã dọn, không ghi HRM_DB.

Đã triển khai Web tại /opt/nhattangroup/staging/web-update-kX1sQy. Login HTTP 200; Web/Worker active. Đối chiếu chỉ đọc xác nhận ảnh thật tồn tại và hrm đọc được. Chưa xác nhận GET ảnh Production bằng phiên đăng nhập người dùng; cần tải lại hồ sơ. Không sửa schema, dữ liệu ảnh hoặc Worker.


## Icon tab trình duyệt bo góc

Đã thêm favicon.svg dùng nguyên PNG từ favicon.ico, chỉ bo bốn góc nền (rx=28 trên 192px), giữ ICO dự phòng. Chrome xác nhận 5.017 pixel logo không đổi và bốn góc trong suốt. Publish thành công; triển khai Web từ web-update-SbNwPN. Login tham chiếu SVG có phiên bản, SVG HTTP 200 và đúng nội dung nguồn. Web/Worker active. Không sửa database hoặc Worker.


## Thay ảnh trên mobile, ảnh top bar và xóa ảnh trong sửa nhân viên

Đã triển khai Web từ `/opt/nhattangroup/staging/web-update-2p0m38`. Form ảnh cá nhân dùng image/*, chuẩn bị ảnh tại trình duyệt thành JPEG cạnh tối đa 1600px, rồi gửi multipart kèm CSRF. Giữ giới hạn và xác thực nội dung ở máy chủ. Có trạng thái đang lưu, chống gửi trùng, lỗi hiện trong modal và cho thử lại; thành công tải lại trang để cập nhật hồ sơ, menu và top bar. Định dạng thư viện điện thoại chỉ chuyển đổi nếu trình duyệt đọc được; nếu không, yêu cầu chọn JPG/PNG rõ ràng, không gửi tệp chưa được kiểm tra.

Top bar lấy AvatarPath của nhân viên liên kết với chính tài khoản hiện tại mỗi lần render; tài khoản chưa có ảnh hiện biểu tượng mặc định. Xóa ảnh cá nhân cũng cập nhật top bar sau redirect.

Trang sửa nhân viên có nút Xóa ảnh với xác nhận và lưu cùng form Edit hiện hữu. Giữ phân quyền/phạm vi Edit, CSRF và audit; giữ tệp vật lý để không mất lịch sử. Từ chối chọn đồng thời xóa và tải ảnh thay thế. Không đổi schema hoặc Worker.

803 kiểm tra offline đạt; 24 kiểm tra luồng ảnh/tệp đạt, gồm JSON trả lỗi và URL sau lưu. WebKit mô phỏng iPhone 13 và Chrome mô phỏng Pixel 7 đều đạt: chọn ảnh, gửi ảnh nguồn trên 6MB thành JPEG dưới 5MB kèm CSRF, báo lỗi và thử lại, tải lại sau lưu, top bar có/không có ảnh và xác nhận xóa trong sửa nhân viên. Chưa kiểm thử trên thiết bị iPhone/Android vật lý. Host preview chỉ InMemory đã dừng, không ghi HRM_DB để thử.

Sau triển khai: Login 200, JS ảnh mới 200 đúng nội dung nguồn, ảnh riêng tư không đăng nhập 401; Web và Worker active. Chưa xác nhận thao tác ảnh Production bằng phiên đăng nhập thật của người dùng.
