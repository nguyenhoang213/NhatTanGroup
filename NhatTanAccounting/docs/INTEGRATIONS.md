# Tích hợp hệ sinh thái

Hiện có `IAccountingSource`, `UnconfiguredSource`, cấu hình HRM / Revenue / Goods / PMS / Bank, bảng ánh xạ, SyncReceipt chống trùng và SyncLog. Chưa có adapter kết nối hệ thống thật. `Enabled` luôn false khi lưu cấu hình, không gọi URL hoặc lưu secret thực trong bảng; SecretKeyName chỉ là tên biến môi trường dành cho adapter tương lai. `Integrations:Enabled` hiện là cờ dự phòng, không bật kết nối.

Nguồn mới triển khai `ReadApprovedAsync` theo contract. Adapter tương lai phải xác thực nguồn, kiểm tra dữ liệu được duyệt, phân trang, timeout, retry có giới hạn và ánh xạ mã; không đọc trực tiếp database ứng dụng nguồn. Nhận nhân viên / cơ sở hiện thông qua danh mục và ánh xạ cấu hình, chưa có endpoint đồng bộ master data chuyên biệt.

## Bộ tiếp nhận

`POST /api/integrations/{provider}/drafts?companyId=...` nhận JSON sau. Hiện API dùng Identity session và CSRF `X-CSRF-TOKEN`, yêu cầu Integrations/Create toàn công ty cùng quyền Create phân hệ / cơ sở được ánh xạ. Đây là contract tiếp nhận để thử và xây adapter, chưa là API machine-to-machine cho đối tác; không có bearer token mặc định hoặc bỏ qua quyền. UI Tích hợp có bộ nhận JSON mẫu / thử lại cùng service.

```json
{
  "reference": "PAYROLL-SAMPLE-001",
  "branchCode": "VP",
  "partyCode": "NV01",
  "date": "2026-12-15",
  "description": "DỮ LIỆU MẪU: bảng lương đã duyệt",
  "lines": [
    { "debitCode": "642", "creditCode": "334", "amount": 15000000,
      "description": "Chi phí lương mẫu", "costCode": "VP" }
  ]
}
```

Tạo mapping riêng cho provider: Branch `VP` → ID cơ sở, Party `NV01` → ID nhân viên, Account `642` / `334` → ID tài khoản của công ty, CostItem `VP` → ID khoản mục chi phí. Các ID được kiểm tra cùng công ty, tài khoản phải hoạt động, cơ sở / đối tượng phải hợp lệ. Cấu hình tài khoản quỹ / ngân hàng cần chuẩn bị theo nghiệp vụ; contract mẫu hiện chưa mang đầy đủ hàng / kho / fund / department, phải mở rộng DTO và adapter khi có API thật.

Một Reference duy nhất trong Company + Provider tạo một chứng từ **Draft**. Mã chứng từ SYNC độc lập với mã tham chiếu nguồn. Gửi lại Reference trả DocumentId đã có, không tạo lần hai, không cập nhật đè chứng từ. Trường hợp cùng Reference nhưng payload thay đổi cần quy trình điều chỉnh / mã phiên bản nguồn mới; chưa đối chiếu hash nội dung.

Nháp, receipt và log thành công lưu trong một transaction. Kênh thử mẫu ghi log lỗi khi thiếu mapping hoặc JSON sai; sửa cấu hình / dữ liệu rồi gửi lại cùng Reference. API trả lỗi HTTP khi validation thất bại, chưa có hàng đợi retry nền hoặc dead-letter queue. Không ghi nhận “đã kết nối hệ thống thật” từ thành công tiếp nhận mẫu.

Payroll mẫu tạo PayrollAccrual, Revenue / PMS tạo Sale, Goods tạo StockIn (bút toán mẫu; muốn cập nhật số lượng kho cần dữ liệu hàng / kho mở rộng), Bank tạo BankReceipt. Tất cả cần kế toán kiểm tra và hoàn thiện trước khi gửi duyệt / ghi sổ. Không có cơ chế tự ghi sổ dữ liệu nguồn.
