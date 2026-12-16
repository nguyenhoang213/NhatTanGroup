# Báo cáo nghiệm thu xây dựng — 15/12/2026

## Kết luận hiện tại

Đã xây dựng repository độc lập, một project MVC net10.0 với backend, EF migrations, Identity, UI responsive và PWA. **Đã khởi tạo Accounting_DB trên SQL Server cục bộ, áp dụng migration và chạy đạt 40 kiểm thử SQL thật**, ngoài kiểm tra offline và trình duyệt demo. Lỗi SSPI trước đó do phiên chạy dưới codexsandboxoffline; phiên mới dùng Windows Authentication của hoang đã kết nối thành công. Chưa nghiệm thu tải, tranh chấp đồng thời hoặc triển khai Production.

Không sửa database ứng dụng hiện tại. Không publish, commit hoặc push. Thư mục `.git` mới chỉ được khởi tạo cục bộ, chưa có commit. Không triển khai thuế, hóa đơn điện tử hoặc báo cáo cơ quan nhà nước.

## Kết quả kiểm tra

| Kiểm tra | Kết quả / giới hạn |
| --- | --- |
| Restore các package đã khai báo | Đạt từ môi trường package hiện có. |
| Debug / Release | Build thành công, không cảnh báo / lỗi ở lần kiểm tra cuối; tóm tắt kết quả trong artifacts/verification.json. |
| Migration và snapshot | Có một InitialAccounting đầy đủ, đã áp dụng và không còn pending model changes. Ba migration cũ chưa áp dụng được thay bằng migration khởi tạo đúng sau khi xác nhận history rỗng. Đã sửa độ dài khóa Identity / RoleId và giới hạn chuỗi có index. SQL idempotent tại artifacts/Accounting_DB.sql. |
| Logic nghiệp vụ | 40 kiểm tra InMemory đã qua: số tiền, cân Nợ–Có, nháp không vào sổ, duyệt bắt buộc / tùy chọn, quyền công ty / cơ sở, tài khoản sai công ty, khóa kỳ, trùng số / ghi sổ, RowVersion, đảo, công nợ / vượt nợ / đảo thanh toán, tồn kho / giá bình quân, chuyển quỹ cùng TK, nguồn trùng, ghi tăng trước phân bổ, làm tròn cuối kỳ, Excel, ngân sách, kết chuyển và báo cáo tài sản từ sổ. |
| Browser có backend | 100 kiểm tra đã qua bằng Chromium desktop 1600px và mobile 390px: các màn hình / báo cáo trả 200, không tràn ngang trang, CRUD nháp, tạo nhanh danh mục, copy / xóa dòng, tổng tiền, duyệt / ghi sổ, CSRF, viewer scoped, chặn báo cáo toàn công ty / công ty khác, xuất trái quyền và giả lệnh bỏ ghi sổ. |
| PWA | Manifest và service worker, tài nguyên tự chứa, trang offline. Chưa nghiệm thu cài đặt trên iOS / Android thật. |
| SQL Server | 40 ca nghiệp vụ chạy đạt trên SQL Server, fixture rollback. Đã tạo schema / FK / index / rowversion và xác nhận luồng ghi sổ / khóa kỳ / báo cáo trên SQL thật. Chưa kiểm thử hai connection đồng thời. |
| Browser SQL thật | 25 kiểm tra đã qua: readiness, đăng nhập, không còn demo, 13 loại báo cáo và các màn hình nghiệp vụ; không tạo chứng từ thử vào dữ liệu vận hành. |
| Hiệu năng và đồng thời | Có giới hạn nhập / xuất, index và phân trang; chưa benchmark dữ liệu sản xuất, chưa test hai connection SQL tranh chấp. |
| Ubuntu / VPS / TLS thật | Có template systemd / nginx / environment và readiness endpoint; chưa triển khai thực tế. |

Lệnh offline: `dotnet run -c Release --no-build -- --self-test-memory`. Harness SQL dùng cùng ca kiểm tra bằng `--self-test`, fixture transaction rollback. Browser: đặt `ACCOUNTING_TEST_PASSWORD`, khởi động `Development --demo` riêng, cài Playwright hoặc trỏ `PLAYWRIGHT_PACKAGE` tới package Playwright đã cài; chạy `node tests/browser.cjs`. Browser script yêu cầu banner demo trước khi tạo dữ liệu. Các tệp screenshot / result ở `artifacts/browser`, không đưa vào Git.

## Phạm vi chức năng

| Nhóm | Đã có | Cần phân biệt với phạm vi hoàn thiện sản phẩm |
| --- | --- | --- |
| Đa công ty / cơ sở | Pháp nhân, cơ sở, tài khoản / kỳ / chứng từ riêng; grant scoped; tổng hợp quản trị | Chưa có wizard sao chép toàn bộ cấu hình công ty; tạo công ty mới phải cấu hình tài khoản / kỳ / danh mục. |
| Chứng từ | Bảng nhập có dòng, Tab / Enter, copy / xóa, dán Excel, tổng đủ 4 chữ số lẻ, attachment private, workflow / quyền backend | Mọi nghiệp vụ dùng form sổ chung. Một số nghiệp vụ cần kế toán tự nhập dòng đối ứng. |
| Tiền / ngân hàng | Thu, chi, chuyển giữa quỹ / ngân hàng, sổ / số dư từng quỹ, import sao kê, đối soát đúng tiền / ngân hàng | Kiểm kê quỹ là chứng từ điều chỉnh + biên bản, chưa có bảng mệnh giá. Đối soát hiện 1 sao kê ↔ 1 chứng từ, chưa gộp / tách nhiều giao dịch. |
| Mua / bán | Chứng từ có đối tượng, phải thu / trả, chiết khấu / trả hàng qua dòng bút toán | Chưa là module đơn đặt hàng, báo giá, tính thuế / giá bán / chiết khấu tự động. |
| Công nợ / tạm ứng | Đối tượng, ID gốc, đối trừ, hạn / tuổi nợ, vượt nợ, đảo thanh toán | Bù trừ phức tạp cần nhiều dòng qua tài khoản trung gian; chưa có thư xác nhận công nợ tự động. |
| Kho | Lưu số lượng và giá trị cùng transaction, bình quân liên hoàn, chặn âm / lùi ngày và sai giá, sổ nhập xuất tồn | Chưa có FIFO, tính lại giá hồi tố, lô / serial, bảng kiểm đếm chuyên biệt hoặc wizard chuyển kho. |
| Lương | Nháp JSON nguồn HRM, đối tượng nhân viên, phân bổ theo cơ sở / phòng ban trong chứng từ, thanh toán | Chưa có kết nối HRM thật hoặc đồng bộ master data chuyên biệt. |
| Tài sản / công cụ | Hồ sơ, dòng kế toán gắn tài sản, ghi tăng / giảm qua chứng từ, lịch phân bổ / khấu hao, chống lặp tháng, làm tròn, chuyển hồ sơ, giá trị báo cáo từ Ledger | Điều chuyển hồ sơ và điều chuyển giá trị trên sổ là hai thao tác kế toán cần phối hợp; chưa tự sinh đầy đủ bút toán thanh lý / chuyển giá trị từ wizard. |
| Tổng hợp | Sổ nhật ký / sổ cái / chi tiết, đầu kỳ, nháp kết chuyển tự động 911 / 421, khóa / mở kỳ có lý do | Kế toán kiểm tra account mapping và chứng từ kết chuyển trước khi ghi sổ; không phải bộ kiểm tra tuân thủ chế độ kế toán pháp định. |
| Ngân sách | Kế hoạch, khoản mục, phạm vi / thời gian, thực tế từ chi phí, cảnh báo vượt trong báo cáo | Chưa có thông báo nền hoặc chặn chi vượt ngân sách. |
| Báo cáo | KPI, kỳ trước / cùng kỳ, bảng cân đối TK, KQKD, tình hình tài chính, dòng tiền thuần, nợ, quỹ / NH, kho, tài sản, ngân sách, loại trừ cặp nội bộ | Tổng hợp quản trị đơn giản, chưa hợp nhất pháp định, chưa đầy đủ phân loại dòng tiền kinh doanh / đầu tư / tài chính; một số chart hiện là bảng so sánh. |
| Tích hợp | Interface, config tắt, mapping, nguồn Reference unique, log, mẫu và API tiếp nhận session / CSRF, thử lại thủ công | Chưa adapter thật, token machine-to-machine, queue / retry nền, sync nhân viên / cơ sở chuyên biệt. |

## Việc còn chặn nghiệm thu cuối

1. Đã hoàn tất kết nối riêng Accounting_DB, migration và 40 ca SQL; bổ sung kiểm thử tải / giới hạn SQL khi có quy mô dữ liệu thực.
2. Kiểm tra đồng thời hai kết nối: cùng Post, Post so với LockPeriod, import nguồn trùng, xuất kho đồng thời. Rà SQL deadlock và cơ chế xử lý lỗi nếu có.
3. Kế toán xác nhận chart tài khoản, bút toán mẫu, loại trừ nội bộ, biểu mẫu in và phạm vi quy trình đặc thù nêu trên; hoàn thiện wizard khi cần vận hành đại trà.
4. Benchmark dữ liệu thực, kiểm thử phục hồi / quyền database tối thiểu, thiết bị PWA và triển khai Ubuntu trong phiên được cho phép.

Bản web cục bộ tại http://127.0.0.1:5279 hiện dùng SQL Server Accounting_DB, không còn chế độ demo; dữ liệu được giữ qua lần khởi động lại. Không đánh dấu toàn bộ yêu cầu là hoàn tất nghiệm thu khi các bước còn lại chưa thực hiện.

Kiểm thử màn hình SQL: đặt ACCOUNTING_TEST_PASSWORD rồi chạy node tests/sql-server-smoke.cjs; kết quả tại artifacts/sql-browser/result.json. Nhật ký 40 ca SQL tại artifacts/sql-tests.txt.
