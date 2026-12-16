# Giao diện nhân sự và công việc định kỳ

Đã thống nhất ô phụ trách, nghiệm thu, phối hợp và theo dõi trong tạo công việc; đồng thời áp dụng cho các ô nhân sự gốc/con của công việc định kỳ. Mỗi ô có biểu tượng, tên người đã chọn, danh sách tìm không dấu, radio chọn một hoặc checkbox chọn nhiều; không cần giữ Ctrl. Giữ select gốc và tên trường để model binding, FormData, DraftTreeJson và validation tiếp tục hoạt động. Nạp thêm kết quả tìm nhân viên không làm mất lựa chọn. Chuyển giữa việc chính/con cập nhật đúng nhãn và lựa chọn độc lập.

Form định kỳ cho thấy nút thứ ngay khi chu kỳ đang là hằng ngày/hằng tuần, có chọn nhanh T2–T6 và Cả tuần. Chọn thứ cụ thể chuyển sang chu kỳ Weekly sẵn có, khoảng cách một tuần; có thể đổi số tuần. Chu kỳ tháng/quý/năm giữ quy tắc ngày riêng. Đã sửa giá trị UI của các thứ về quy ước của mask lịch hiện hành: Thứ Hai=0 đến Chủ nhật=6, thay vì gửi thứ theo DayOfWeek của .NET. Không đổi bộ sinh lịch hoặc sửa dữ liệu lịch đã lưu. Preview kiểm đúng T2/T6 cách hai tuần: 14/12, 18/12, 28/12/2026.

Trên desktop, bỏ ô trạng thái thừa ở đầu dòng bằng cách loại phần tử văn bản mobile khỏi ánh xạ cột; giữ đúng một ô trạng thái nhỏ ở gần cuối dòng. Giao diện trạng thái mobile được giữ nguyên. Bảng việc con desktop tăng cột thao tác lên 72px và giữ tiêu đề một dòng; mobile giữ bố cục responsive.

Build thành công, 0 lỗi/0 cảnh báo. 41 kiểm tra trình duyệt trên 1366/390px đạt bằng Razor và JavaScript thật, dữ liệu RAM; preview dùng WorkRecurrencePolicy hiện có, không kết nối HRM_DB. Kiểm riêng composer xác nhận bốn bộ chọn đồng nhất và lựa chọn theo dõi riêng cho việc chính/con được khôi phục, ghi đúng DraftTreeJson. Các kiểm tra AJAX không gian cũng chạy lại sau thay đổi giao diện.

Tệp kiểm tra chính: `tools/work-ui/browser_people_recurring.py`. Ảnh: `artifacts/work-people/people-1366.png`, `people-390.png`, `weekdays-1366.png`, `weekdays-390.png`. Không thay quyền, schema, migration, dữ liệu hoặc ISUP Worker.

## Đã triển khai VPS

Theo yêu cầu cập nhật ngày 14/12/2026, đã publish Web Linux Release thành công và cập nhật bằng publish.sh Web-only từ `/opt/nhattangroup/staging/web-update-o0tvEv`. Bao gồm các sửa AJAX không gian và thanh cuộn 3px. Web active PID 36738; Worker giữ PID 1275, SQL giữ thời điểm khởi động 2026-12-13T09:37:31.410777441Z. Không cập nhật hoặc restart Worker/SQL, không chạy migration.

Đã kiểm tệp chức năng mới qua tên miền, gồm bộ chọn người JS/CSS, lịch định kỳ, workspaces, work-management và workspace-customization; xác nhận assembly Web có tham chiếu script bộ chọn mới. Trang Login sau khởi động lại HTTP 200. Kiểm CSS có phiên bản mà trang thực sự tham chiếu xác nhận thanh cuộn 3px và màu #D3332E. Cloudflare còn cache URL CSS không có query ở bản 6px; URL có phiên bản mới do asp-append-version tạo trả đúng bản 3px, không cần đổi cache hoặc cấu hình CDN. Journal mức err trong thời gian kiểm tra không có bản ghi. Không tạo lịch/công việc thử trên Production; các thao tác đã được kiểm bằng fixture RAM trước publish.

## Đợt tiếp theo — đã triển khai VPS ngày 14/12/2026

Tên việc sinh định kỳ hỗ trợ ngày/tuần/tháng/quý/năm, kỳ trước/hiện tại/kỳ sau hoặc độ lệch tự nhập (-120 đến 120). Chọn định dạng có sẵn hoặc tùy chỉnh; xem trước tên và kỳ thực tế. Token gồm `{dd}`, `{MM}`, `{yyyy}`, `{dd/MM/yyyy}`, `{start:dd/MM/yyyy}`, `{end:dd/MM/yyyy}`, `{ww}`, `{weekYear}`, `{Q}`. Ví dụ ngày sinh 14/12/2026, ngày trước và `{dd/MM/yyyy}` tạo tên `Báo cáo · 13/12/2026`; tuần trước có thể hiển thị khoảng đầu/cuối tuần, tháng sau hiển thị 01/2027.

Căn cứ là ngày dự kiến của mỗi lần chạy trong múi giờ lịch, kể cả chạy bù; tuần tính thứ Hai đến Chủ nhật. Cấu hình lưu trong BlueprintJson hiện có, không thêm migration cho tên định kỳ. Lịch cũ không có cấu hình giữ nguyên tên; chỉ tên gốc của công việc mới sinh được bổ sung kỳ, không đổi công việc đã sinh hoặc tên việc con. Preview trên trình duyệt được đối chiếu với bộ định dạng máy chủ, không dùng giờ thiết bị làm căn cứ phát sinh chính thức. Giới hạn tên 250 ký tự và báo lỗi định dạng trước khi lưu.

Gộp hai ô tìm nhân sự thành một ô tìm trong danh sách mở. Ô này vừa lọc nhanh vừa tìm máy chủ có phạm vi không gian, giữ người đã chọn và giữ dữ liệu khi lỗi mạng. Giữ nguyên tên trường và CSRF/validation của form.

46 kiểm tra giao diện bổ sung tại `tools/work-ui/browser_recurring_title.py` đã đạt (desktop/mobile), cùng các kiểm tra thuần máy chủ trong WorkspaceTests. Thay đổi này và [trang phân công SuperAdmin / sửa lịch quá khứ](SYSTEM_WORK_AND_PAST_SCHEDULE_20261214.md) đã được publish lần tiếp theo từ staging `web-update-0fDxwe/web`, Web PID 38839. Xem ghi chú triển khai và kiểm trên tên miền thật tại tài liệu liên kết.
