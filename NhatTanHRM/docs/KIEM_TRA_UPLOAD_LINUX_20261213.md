# Kiểm tra upload trên Linux – 13/12/2026

Kiểm tra trực tiếp trên VPS 14.225.255.18 bằng tài khoản `hrm`, không tạo bản ghi nghiệp vụ trong HRM_DB và không gọi Worker hoặc thiết bị.

- Content root/working directory Web: `/opt/nhattangroup/hrm/web`.
- `PrivateUploads`, `App_Data`, `wwwroot/uploads` đều là liên kết tới `/var/lib/nhattangroup/hrm/data`.
- Các override Documents, WorkRequests attachments và AttendanceExplanation đều dùng đường dẫn Linux tuyệt đối.
- Kiểm tra tạo/ghi/đọc/xóa tệp tạm tại 15 vị trí lưu (hoặc thư mục cha nếu chức năng chưa từng tạo thư mục con): đạt dưới tài khoản `hrm`.
- systemd: ProtectSystem=full, ProtectHome=yes, UMask=0077. Không phát hiện chặn ghi kho dữ liệu bởi cấu hình dịch vụ.
- Nginx hiện tại có client_max_body_size 100M. Giới hạn từng loại tệp của ứng dụng vẫn được giữ.
- libSkiaSharp.so trong bản triển khai có đủ thư viện phụ thuộc; thử chuẩn hóa ảnh khuôn mặt thật thành JPEG đã đạt.

Bộ kiểm tra `LinuxUploadChecks` được thêm vào project kiểm tra hiện có, chạy chế độ `--linux-upload-checks <scratch-parent>` trên Linux. Dùng mã upload thực của EmployeeController, EmployeeContractController, CandidateApplicantsController, CompanyDocumentStorage, WorkRequestAttachmentService, FaceImageUpload, cộng bộ kiểm tra CompanyDocumentChecks hiện hữu. 74 kiểm tra đạt, gồm:

- Ảnh nhân viên PNG, hồ sơ PDF, hợp đồng, ảnh ứng viên, tài liệu công ty PDF/PNG/TXT, minh chứng đơn từ.
- Tên tiếng Việt, đuôi tệp viết hoa, tên tệp gửi từ trình duyệt Windows, đọc lại đúng nội dung và phân biệt chữ hoa/thường trên filesystem Linux.
- Chuẩn hóa ảnh bằng thư viện native; từ chối giả định dạng, tệp vượt giới hạn, Office hỏng và đường dẫn vượt kho.
- Phạm vi đọc/tải tài liệu, phiên bản, RowVersion và dọn tệp khi xử lý lỗi bằng dữ liệu InMemory.

Lượt chạy đầu đã đạt các phép thử nhưng dọn scratch lỗi vì tiến trình kiểm tra kế thừa cwd `/root` rồi hạ quyền xuống `hrm`. Đã xóa đúng scratch của lượt thử đó, chạy lại từ cwd thuộc kho dữ liệu: PROBE_EXIT=0, SCRATCH_REMOVED, RUNTIME_REMOVED, SCRATCH_REMAINING=0. Đây là lỗi cách khởi chạy công cụ kiểm tra, không phải lỗi upload của Web (Web dùng cwd đúng).

Đối chiếu metadata tệp Production (ảnh/hồ sơ/hợp đồng/bản tin/minh chứng/tài liệu công ty/ứng viên) bằng SELECT: hiện có 1 tệp bản tin trong các nhóm này, tìm thấy đúng trên VPS, không có dấu phân cách đường dẫn Windows. Không đọc hoặc in nội dung tệp nghiệp vụ.

Chưa đăng nhập qua trình duyệt và gửi form upload tạo hồ sơ thật trên Production; kết quả xác nhận các luồng lưu/đọc và thư viện trên Linux, quyền filesystem hiện hành và kiểm tra nghiệp vụ cô lập. Không thay đổi giới hạn upload, schema, cấu hình Worker hoặc dữ liệu người dùng.
