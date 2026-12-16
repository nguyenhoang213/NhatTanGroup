# Kiến trúc NhatTanAccounting

## Bố trí

Một `NhatTanAccounting.csproj`, không lồng thư mục trùng tên, không chia project kiến trúc. `Controllers` nhận HTTP và kiểm tra quyền; `ViewModels` bind form có chọn trường; `Models` là entity; `Services` xử lý nghiệp vụ; `Data` cấu hình EF; `Integrations` là hợp đồng nguồn và bộ tiếp nhận; `Migrations` chứa lịch sử / snapshot; `Views`, `wwwroot` là UI riêng. `tests` có harness cùng assembly và kiểm thử browser, không có project test riêng.

Runtime dùng SQL Server và database `Accounting_DB`, được kiểm tra tên ngay lúc khởi động. Không dùng chung Identity, schema, bảng hoặc API nội bộ chưa công bố của các ứng dụng khác. Giá trị kết nối trong repository chỉ là Windows Authentication cục bộ; credential thật dùng user-secrets / environment. Dùng EF InMemory duy nhất khi chỉ định `--self-test-memory` hoặc `--demo`; demo yêu cầu Development.

## Dữ liệu và phạm vi

Company giữ pháp nhân, chế độ tài khoản và cấu hình duyệt; Branch thuộc duy nhất một Company. AccountingPeriod theo công ty, không chồng lấn qua service tạo kỳ. Account theo công ty, có ParentId, Category phục vụ báo cáo và RequiresParty. Chỉ tài khoản lá đang hoạt động được hạch toán. Không đổi thông tin tài khoản đã có chứng từ để bảo toàn phân loại lịch sử.

CatalogItem chứa các loại danh mục nhỏ: phòng ban, khách hàng, nhà cung cấp, nhân viên, thu chi, chi phí, hàng hóa, kho, ngân hàng, quỹ và đơn vị tính. BranchId rỗng là dùng chung công ty; muốn sửa danh mục dùng chung phải có quyền toàn công ty. Các mã có unique index trong công ty / loại.

Document chứa trạng thái, công ty, cơ sở chính, số, ngày, đối tượng, hạn thanh toán và tham chiếu nội bộ. DocumentLine là một cặp Nợ / Có cùng số tiền; mỗi chứng từ có 1–500 dòng. Dòng có chiều cơ sở, phòng ban, khoản mục, quỹ / ngân hàng mỗi bên, kho, hàng hóa, tài sản và chứng từ đối trừ. Cùng tài khoản Nợ / Có chỉ chấp nhận khi hai quỹ / ngân hàng khác nhau.

LedgerEntry lưu hai bút toán cho mỗi dòng, có IsDebit. Unique `(DocumentLineId, IsDebit)` ngăn lặp từng bên. Check constraint yêu cầu đúng một bên dương; tiền và số lượng dùng `decimal(20,4)`. Báo cáo dùng LedgerEntry của chứng từ Posted. Không lấy doanh thu / chi phí bằng cách cộng riêng bảng mua, bán hoặc tiền.

Attachment lưu nội dung trong SQL, giới hạn 5 tệp, tổng 10 MB mỗi lần lưu; chỉ tải qua controller đã kiểm tra toàn bộ phạm vi chứng từ, trả attachment download. Không public tệp trong wwwroot.

## Quy trình và transaction

Nháp → Chờ duyệt → Đã duyệt → Đã ghi sổ. Công ty tắt duyệt có thể ghi thẳng nháp nếu đủ quyền Post. Chỉ nháp được sửa / xóa. Recall trả chứng từ chưa ghi sổ về nháp. Bỏ ghi sổ chỉ trong kỳ mở, không khi còn tác động đối trừ, đối soát ngân hàng hoặc phát sinh kho kế tiếp. Có thể tạo nháp đảo ở kỳ mới đang mở, giữ tham chiếu gốc và liên kết công nợ; nội dung đảo được kiểm tra lại lúc ghi sổ.

Mỗi lệnh nghiệp vụ có transaction Serializable, dùng update lock / hold lock trên dòng Company để đồng bộ việc ghi sổ, tính giá kho và khóa kỳ. Lấy lock trước khi tải entity cần cập nhật, kiểm tra RowVersion và kỳ trong transaction. Khi ghi sổ: kiểm tra quyền từng cơ sở → validation danh mục / tài khoản → kiểm tra giá / tồn / công nợ → thêm Ledger và Stock → đổi trạng thái → audit → Save → kiểm tra tổng Nợ = Có → commit. Lỗi sẽ rollback. EF InMemory không kiểm chứng các bảo đảm SQL này.

Số chứng từ unique theo công ty. ReversesId unique khi có giá trị. RowVersion là SQL Server rowversion; harness offline sinh token trong RAM để kiểm tra luồng phiên bản. Tham khảo [transaction của EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions) và [quản lý migration](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/managing).

## Quyền và bảo mật

Identity lưu người dùng / vai trò; AccessGrant nối Role với Company, Branch tùy chọn, Module và Action. Quyền ở mức công ty bao gồm cơ sở; quyền cơ sở không được nâng thành công ty. `*` chỉ áp dụng tên phân hệ, không gộp quyền hành động. SystemAdmin là quản trị toàn hệ thống; các vai trò seed khác chưa có grant.

Controller và service kiểm tra quyền backend. Chứng từ có nhiều cơ sở yêu cầu quyền trên mọi dòng khi mở / thay đổi trạng thái. Báo cáo tập đoàn yêu cầu quyền Reports toàn công ty cho các công ty tham gia. Các endpoint POST đều chống CSRF, kể cả API tiếp nhận dùng session. Không có API key giả hoặc kết nối thật giả lập.

Cookie HttpOnly, SameSite Lax; Identity khóa tạm sau 5 lần sai, kiểm tra security stamp mỗi request, tài khoản bị vô hiệu hóa bị đăng xuất. Có CSP không cho script inline, nosniff, DENY frame và chống cache trang dữ liệu. PWA chỉ cache tài nguyên tĩnh và trang offline, không cache chứng từ hoặc response có xác thực. Data Protection dùng key ring riêng `NhatTanAccounting`, thư mục được cấu hình bên ngoài bản triển khai trên Ubuntu; bảo vệ key ring bằng quyền OS.

Audit cùng transaction lưu người dùng, thời gian UTC, công ty / cơ sở, hành động, định danh và thông tin nghiệp vụ. Chưa có UI sửa / xóa audit. Các lệnh seed, grant, khóa kỳ, xuất dữ liệu, chuyển trạng thái, nhập Excel và đối soát đều ghi audit.

## Báo cáo và tính giá

Tồn kho dùng StockMovement được tạo cùng transaction với Ledger. Phiếu xuất phải khớp bình quân gia quyền liên hoàn tại thời điểm ghi; không cho âm kho hoặc ghi lùi trước phát sinh kho đã có. Hiện chưa có FIFO, nhiều ngoại tệ, tính lại giá kho hồi tố hoặc tồn theo lô / serial.

Doanh thu / chi phí không cộng bút toán Opening và Closing vào KPI / kết quả hoạt động để kết chuyển không làm biến mất doanh thu kỳ. Trial balance vẫn bao gồm mọi bút toán. Tình hình tài chính thêm dòng kết quả chưa kết chuyển từ số dư các tài khoản doanh thu / chi phí. Dòng tiền là biến động tiền mặt + tiền gửi theo tháng, chưa là báo cáo lưu chuyển tiền tệ theo mẫu pháp định.

Công nợ phân bổ thanh toán bằng SettlesDocumentId; lúc Post chặn sai đối tượng / cơ sở / chiều và vượt số còn lại. Trường hợp nợ trả trước có số dư âm vẫn được trình bày. Tuổi nợ tính ngày quá hạn. Tạm ứng dùng cùng nguồn, nhóm Advance. Hồ sơ tài sản giữ kế hoạch; số trên báo cáo tài sản lấy từ các dòng Ledger gắn AssetId. Lập chứng từ ghi tăng đủ nguyên giá trước khi tạo phân bổ, tháng cuối xử lý chênh lệch làm tròn.

Loại trừ nội bộ chỉ trong báo cáo tập đoàn và chỉ với cặp reciprocal Company / CounterpartyCompany có cùng mã, ngày và tổng tiền, một chứng từ mỗi bên. Cặp thiếu, trùng hoặc không khớp được giữ lại. Đây là tổng hợp quản trị đơn giản; chưa xử lý lợi ích cổ đông, tỷ lệ sở hữu, lợi nhuận nội bộ tồn kho hoặc hợp nhất pháp định.

## Hiệu năng

Có index theo công ty / cơ sở / ngày / tài khoản, trạng thái chứng từ, mã danh mục, mã nguồn tích hợp. Danh sách chứng từ / danh mục phân trang 30, audit 100. Sổ chi tiết giới hạn 2.000 bút toán / lần, xuất chứng từ giới hạn 10.000 dòng, sao kê hiển thị 500 gần nhất. Tệp Excel tối đa 5 MB nén và 30 MB giải nén; nhập chứng từ 500 dòng, danh mục / sao kê 2.000 dòng. Chưa đo tải dữ liệu sản xuất; cần benchmark SQL, paging sao kê và tối ưu aggregate ngân sách nếu quy mô lớn.
