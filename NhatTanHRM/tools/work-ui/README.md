# Kiểm tra giao diện công việc

`preview` là host Razor chỉ dành cho kiểm thử ở `http://localhost:5076`. Host biên dịch các view được liên kết trực tiếp từ ứng dụng, dùng dữ liệu trong bộ nhớ; không khởi động ứng dụng HRM, không đăng ký DbContext/Identity/Worker và không ghi HRM_DB. Các POST trong host là mô phỏng giao diện, không phải kiểm thử transaction SQL.

Từ thư mục gốc kho mã:

```powershell
# Chỉ cần nếu chưa có bộ icon của fixture. Đây là phiên bản đã dùng trên giao diện chính.
New-Item -ItemType Directory -Force artifacts/work-ui/icons/fonts | Out-Null
Invoke-WebRequest https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.css -OutFile artifacts/work-ui/icons/bootstrap-icons.css
Invoke-WebRequest https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff2 -OutFile artifacts/work-ui/icons/fonts/bootstrap-icons.woff2

dotnet run --project tools/work-ui/preview -c Release
```

Ở terminal khác, dùng Playwright và Node đã cài sẵn:

```powershell
$env:PYTHONPATH=(Resolve-Path artifacts/tools/python-playwright).Path
$env:PYTHONIOENCODING='utf-8'
python tools/work-ui/browser_redesign.py
```

Mỗi lần chạy toàn suite, khởi động lại host xem trước để trả dữ liệu trong bộ nhớ về ban đầu. Dừng host bằng Ctrl+C sau kiểm tra. Không cần dừng phiên F5 ở cổng 7190.

`browser_workspace_ajax.py` kiểm luồng tạo, lưu trữ và khôi phục không gian tại MyWork với Razor/JavaScript thật, dữ liệu không gian chỉ nằm trong RAM của host. Kiểm tab và nút thao tác cập nhật không tải lại trang, CSRF/RequestId vẫn gửi, lỗi tạo giữ dữ liệu, gửi trùng chỉ có một POST thành công, lỗi 409 không thay giao diện và kéo sắp xếp tab tiếp tục hoạt động sau khi DOM được cập nhật. Fixture mô phỏng POST, không thay thế kiểm tra phân quyền/transaction SQL của ứng dụng thật.

`browser_people_recurring.py` kiểm bộ chọn người một/nhiều, tìm không dấu, giữ lựa chọn và validation, phần chọn thứ với preview theo policy lịch thật, ô trạng thái desktop/mobile và tiêu đề bảng công việc con. Endpoint `RecurringUi` chỉ tồn tại trong host RAM để cung cấp Razor cho kiểm tra. Không đăng ký route này vào ứng dụng Production.

```powershell
$env:PYTHONPATH=(Resolve-Path artifacts/tools/python-playwright).Path
python tools/work-ui/browser_workspace_ajax.py
```

Ảnh, bounding box và kết quả nằm trong `artifacts/work-ui/`. Các quy tắc phân quyền thật được kiểm bằng các suite .NET hiện có; fixture chỉ mô phỏng trạng thái UI hạn chế quyền và không được dùng để xác nhận đăng nhập/CSRF/SQL transaction trên ứng dụng thật.

`browser_notification_mobile.py` kiểm component chuông thật bằng host RAM `tests/NhatTanHRM.Tests/AuthorizationV2 --serve-schedule-modal-ui`; lưu dòng `SYNTHETIC_SCHEDULE_UI=...` vào `artifacts/notification-mobile-preview.txt` trước khi chạy. Script kiểm màn hình nhỏ/thấp, cuộn danh sách độc lập, tránh thanh điều hướng, nút đóng/focus, lọc, lỗi/rỗng và desktop; phản hồi thông báo mô phỏng, không dùng SQL thật. `browser_schedule_copy_search.py` dùng cùng kiểu host nhưng đọc địa chỉ từ `artifacts/schedule-copy-search-preview.txt` để kiểm tìm người sao chép lịch và nhãn duyệt.
