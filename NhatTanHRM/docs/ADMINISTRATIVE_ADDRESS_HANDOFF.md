# Bàn giao địa chỉ hành chính JSON

Cập nhật 06/12/2026 trên NhatTanHRM.slnx / src/NhatTanHRM.Web/NhatTanHRM.csproj (HN Nhật Tân; yêu cầu gọi là HNNhattanV2).

**Đã cập nhật HRM_DB, Production và localhost ngày 06/12/2026 theo xác nhận tiếp theo của người dùng: “không cần, bạn cập nhật lên database cũ luôn”.** Migration áp bằng EF thông thường, dữ liệu được đối chiếu trước/sau trong RAM. Không commit/push, tạo/phục hồi database, sao lưu hoặc sửa ISUP Worker/HTTP Push. Còn giới hạn nghiệm thu Linux/PWA standalone nêu ở cuối tài liệu; không khẳng định mọi môi trường đã được kiểm.

## 1. Kiểm kê trước thay đổi

Danh sách ảnh hưởng được lập trước khi đổi model. Công cụ SQL chỉ đọc xuất danh mục công khai và số lượng tổng hợp, không xuất địa chỉ cá nhân.

| Thành phần | Trước | Sau |
|---|---|---|
| Models/Province.cs, Ward.cs | Entity danh mục, khóa ProvinceCode/WardCode | Bỏ khỏi runtime; migration lịch sử giữ nguyên |
| ApplicationDbContext | DbSet, Ward→Province, 4 FK hồ sơ, 2 FK ứng viên | Không còn danh mục/navigation/Include tỉnh xã |
| EmployeeProfile | Hai bộ mã tỉnh/xã và chi tiết, chưa lưu tên | Giữ mã/chi tiết; thêm hai snapshot JSON và AddressRowVersion |
| CandidateApplicant | ProvinceCode/WardCode/Address và FK | Giữ trường nghiệp vụ, thêm AddressSnapshot |
| Employee Create/Edit | Dropdown SQL, HTML lặp | Shared partial; backend kiểm mã, tạo tên và snapshot |
| MyProfile Index/RequestChange | Include danh mục; FieldKey mã/chi tiết | Hiển thị snapshot, lưu đề nghị trước/sau riêng |
| Final approval và FieldMap | Gán mã/chi tiết từ yêu cầu | Giữ FieldKey cũ; áp snapshot khi duyệt cuối trong transaction |
| Hai view chi tiết yêu cầu | Đọc JSON giá trị | Hiển thị thêm snapshot và địa chỉ gốc |
| Candidate form/details/Excel | Tra tên và kiểm tỉnh/xã bằng SQL | Cùng partial/service, snapshot và audit |
| Employee Excel | Chưa xuất địa chỉ | Thêm thường trú/tạm trú từ snapshot, giữ quyền/bộ lọc |
| WardLookup và employee-address.js | Helper SQL/script cũ | Đã bỏ |
| Employee/GetWards, CandidateApplicants/GetWards | API cũ | Giữ adapter value/text; cùng singleton JSON, form mới dùng API chung |
| Chi nhánh, nơi cấp giấy tờ, liên hệ khẩn cấp, hợp đồng | Chuỗi tự do, không FK hành chính | Không suy diễn mã, thêm trường/phân hệ hoặc sửa tài liệu lịch sử |

Không có model District hoặc FK ProvinceId/WardId trong mã hiện tại; FK thực tế là mã chuỗi. Không phát hiện chức năng nhập Excel địa chỉ hoặc seeder địa giới chạy ngoài migration lịch sử. Không tự tạo chức năng chưa có.

HRM_DB trước triển khai: 34 tỉnh, 3.321 xã; 7 FK (1 danh mục, 4 hồ sơ, 2 ứng viên); 6 EmployeeProfiles, 0 CandidateApplicants; không thấy mã mồ côi/quan hệ tỉnh–xã lệch trong lần kiểm kê. Không tìm thấy SQL module tham chiếu Provinces/Wards qua dependency metadata hoặc nội dung module.

Bằng chứng: artifacts/administrative-address/sql-inventory.json, sql-provinces.json, sql-wards.json, sql-module-dependencies.json. Chỉ danh mục công khai và số lượng tổng hợp; ngoài publish.

## 2. Nguồn, giấy phép, phiên bản

Nguồn chính: [bảng chuyển đổi tải trực tiếp từ Cục Thống kê](https://danhmuchanhchinh.nso.gov.vn/TAPTIN/BangChuyendoi%C4%90VHCmoi_cu_final.xlsx), sheet Tổng hợp_không merge, 10.571 dòng. Công cụ đọc XML giá trị workbook, giữ mã 0 đầu; không chạy macro/script repository.

[Quyết định 19/2025/QĐ-TTg](https://congbao.chinhphu.vn/tai-ve-van-ban-so-19-2025-qd-ttg-45430-57438?format=pdf) là mốc 01/07/2025. Bảng chuyển đổi công khai là nguồn quan hệ mã; chưa khẳng định thẩm tra độc lập từng điều của tất cả nghị quyết sắp xếp.

Danh mục hiện tại đối chiếu [Cục Thống kê](https://danhmuchanhchinh.nso.gov.vn/Doi_Chieu_Moi.aspx), SQL và các bộ cộng đồng:

- [zindont/vietnam-address-kit](https://github.com/zindont/vietnam-address-kit), commit f584592cbd8233647affad82e005caece4f6d485, MIT: danh mục hiện tại và thay đổi loại hình 2026. Không cài/chạy thuật toán suy đoán của thư viện. LICENSE-address-kit.txt được đóng gói.
- [ThangLeQuoc/vietnamese-provinces-database](https://github.com/ThangLeQuoc/vietnamese-provinces-database), commit 8b78ba5118715e1fa81769286724db79346abf52, MIT: đối chiếu độc lập 34 tỉnh, 3.321 mã xã/quan hệ; không thiếu mã hoặc lệch cha giữa hai bộ hiện tại.
- Đã xem license VietMap tùy chỉnh và CC BY 4.0/NOTICE của Địa Chỉ Việt, không chọn làm dữ liệu runtime. Không sử dụng Dorabot/Underthesea khi chưa xác minh.
- Nguồn nhà nước ghi là dữ liệu công bố công khai; trang nguồn không có tệp giấy phép phần mềm riêng. Không gán nhầm MIT/CC cho văn bản nhà nước.

Phiên bản **vn-2025-conversion-current-2026-09-25.2**. Ánh xạ có mốc 01/07/2025; danh mục mới gồm thay đổi ghi nhận đến 25/09/2026. metadata.json phân biệt baselineEffectiveDate/currentAsOf. Không áp tên 2026 ngược vào hồ sơ lịch sử.

| JSON | Bản ghi |
|---|---:|
| old-provinces | 63 |
| old-districts | 696 mã duy nhất |
| old-wards | 10.035 |
| new-provinces | 34 |
| new-wards | 3.321 |
| address-mapping | 10.565 cạnh có mã xã cũ |

MappingType: FullMerger 9.459; Split 965 cạnh; PartialMerger 1; Unchanged 126; Renamed 4; Incomplete 10. Có 441 xã cũ nhiều đích. 9.589 xã cũ đủ điều kiện duy nhất/đầy đủ; 446 xã phải xác minh, trong đó 2 xã thiếu cạnh an toàn. Không cam kết bao phủ mọi địa danh lịch sử trước mốc này.

### Ngoại lệ không tự chuyển đổi

- Xã cũ 27691: nguồn ghi huyện 794 Tân An nhưng tỉnh 82 Tiền Giang.
- Xã cũ 30781: nguồn ghi huyện 900 Hà Tiên nhưng tỉnh 89 An Giang.
- Hai huyện bị lặp trong bộ cộng đồng (698 dòng, 696 mã). Quan hệ huyện–tỉnh đối chiếu [454/QĐ-BTNMT](https://ceid.gov.vn/wp-content/uploads/2023/05/454-qd-btnmt_Signed.pdf): 794 thuộc Long An 80; 900 thuộc Kiên Giang 91. Hai cạnh vẫn **Incomplete**, không tự coi an toàn theo đa số dòng.
- Nguồn ghi huyện Cồn Cỏ 471 vào tỉnh cũ 44, trong khi [danh mục Cục Thống kê](https://portal.thongke.gov.vn/khontnn/DanhMucHC.aspx?H=471&T=45) xác nhận tỉnh cũ Quảng Trị 45. Sửa quan hệ danh mục theo nguồn đã đối chiếu; không tạo mã xã cho huyện không có xã.
- Ba mã xã mang nhiều tên trong bảng nguồn: 00553 (Cổ Bi/Đặng Xá), 01615 (Hồng Quang/Mỹ Hưng), 02485 (Công Đa/Phú Thịnh). Tên danh mục xác nhận là Cổ Bi, Hồng Quang, Công Đa theo [Cục Thống kê](https://portal.thongke.gov.vn/khontnn/DanhMucHC.aspx?H=018&T=01) và danh mục 454/QĐ-BTNMT; **toàn bộ 8 cạnh liên quan Incomplete**, không tự sửa mã cạnh theo tên.
- 01651 Mỹ Hưng (04/049), 02482 Phú Thịnh (08/075) có trong danh mục chính thức nhưng thiếu mã đúng trong bảng chuyển đổi. Bổ sung vào danh mục cũ theo 454/QĐ-BTNMT, **không dựng ánh xạ**; chọn địa chỉ mới thủ công. Vì vậy danh mục có 10.035 xã, bảng chuyển đổi chỉ có 10.033 mã xã cũ.
- Xã cũ 00556 chỉ một kết quả nhưng nhập một phần diện tích: vẫn xác minh.
- Mọi chia tách/một phần, kể cả toàn bộ dân số chuyển một đích, không tự xác nhận.
- Sáu dòng không mã xã cũ: Bạch Long Vĩ 11948; bãi bồi vào Kim Đông 14698; Cồn Cỏ 19742; Hoàng Sa 20333; Lý Sơn 21548; Côn Đảo 26732. Không dựng mã giả; chọn địa chỉ mới thủ công.
- Ngoài mốc cũ, địa danh không mã/không ánh xạ: xác minh/chọn thủ công. Không AI/fuzzy matching để quyết định.

SQL→JSON hiện tại không thiếu mã/lệch cha. Có **16 khác biệt tên xã** sau NFC/khoảng trắng (chính tả/dấu nháy/cách đặt dấu), lưu trong data-comparison.json. Migration sao chép **đúng tên SQL**, không tự đổi theo JSON; chuẩn hóa tên cần người có quyền xác nhận.

Đã đối chiếu toàn bộ mã/quan hệ 63 tỉnh, 696 huyện, 10.035 xã cũ với ThangLeQuoc v2.4.1, commit fc33b7411ec4e3697817fab8118718a8d39ef090 (MIT), sau khi xử lý các ngoại lệ nêu trên: không thiếu mã/lệch cha. LICENSE-thang-legacy.txt được đóng gói. Hai workbook trực tiếp từ Cục Thống kê và bản ghim trong address-kit giống nhau từng byte; không coi bản sao cộng đồng là nguồn độc lập cho ánh xạ.

## 3. Kiến trúc runtime và lưu trữ

AdministrativeAddressService là singleton, không DbContext. Mỗi file đọc/deserialize một lần bằng stream; FrozenDictionary, danh sách chỉ đọc, chỉ mục cha dùng chung đối tượng. Lookup/validation/convert trong RAM; không đọc lại file hoặc gọi dịch vụ ngoài mỗi request.

AdministrativeAddress/Units và /Convert dùng chính sách Geo với các quyền biểu mẫu hiện có, kiểm tài khoản đang hoạt động. API không đọc nhân viên. Xã tải theo tỉnh/huyện, không gửi toàn quốc lúc mở trang. Service hỗ trợ lookup mã, tìm có/không dấu, quan hệ, mọi ứng viên chuyển đổi, định dạng và version.

Một _AdministrativeAddress partial và administrative-address.js dùng ở các form có FK hành chính. _AdministrativeAddressScripts nạp jQuery trước validation, sửa lỗi jQuery is not defined phát hiện khi kiểm browser các form này. Giữ Bootstrap/HN Nhật Tân, icon SVG nội tuyến #dc2626.

AdministrativeAddressPersistence chỉ nhận mã, chi tiết, chế độ và xác nhận. Backend tạo tên, FullAddress, version; không nhận snapshot/tên tự đặt từ client. Chi tiết không trim/đổi nhà/đường. Địa chỉ cũ phải hợp lệ và xác nhận đích mới; đa đích không chọn sẵn kết quả đầu.

SQL lưu đối tượng nghiệp vụ:

- Giữ mã và chi tiết thường trú/tạm trú, Candidate ProvinceCode/WardCode/Address.
- PermanentAddressSnapshot, TemporaryAddressSnapshot, Candidate AddressSnapshot là JSON mã/tên/chi tiết/FullAddress/AddressDataVersion/OriginalAddress có cấu trúc khi có. Không thêm bảng địa chỉ trung gian.
- AddressRowVersion bảo vệ chuẩn hóa đồng thời.
- Hiển thị từ snapshot SQL, không tái dựng tên lịch sử từ JSON. Không đổi địa chỉ thì giữ snapshot cũ kể cả khi JSON lỗi.
- Đề nghị thay đổi giữ snapshot trước/sau; chỉ áp khi duyệt cuối theo luồng hiện có. FieldKey cũ còn tương thích. Không sửa yêu cầu/tài liệu lịch sử đã phát hành.

Nếu bộ cũ/ánh xạ lỗi, tắt chuyển đổi và log, không tắt danh mục mới hợp lệ. Nếu danh mục mới lỗi, chặn lưu địa chỉ mới chưa xác minh, vẫn hiển thị snapshot. Không dữ liệu thay thế/không làm toàn host ngừng vì lỗi danh mục.

## 4. Chuẩn hóa hàng loạt

Nút Chuẩn hóa địa chỉ ở Quản lý nhân viên, dùng giao phạm vi Employees.View và Employees.Edit tại backend. Lọc chi nhánh/trạng thái, phân trang 25 hồ sơ, xem trước/chọn/xác nhận; dòng cần xác minh dẫn về chỉnh sửa.

Không diễn giải mã SQL hiện tại thành mã xã cũ: mã có thể được tái sử dụng, SQL đang dùng danh mục mới. Nếu có nguồn cũ có cấu trúc, chỉ đề xuất tự động khi duy nhất/đầy đủ, không đổi đích đã xác nhận thủ công.

POST kiểm CSRF, View/Edit từng nhân viên, version danh mục xem trước, RowVersion và tối đa 25 hồ sơ. Transaction/SaveChanges giữ audit EmployeeProfile; ứng viên ghi audit địa chỉ trong transaction hiện có. Không đưa toàn bộ nhân viên vào RAM, không N+1 danh mục.

## 5. Migration và trạng thái triển khai

Migration mới **20261206121915_MoveAdministrativeAddressesToJson**; migration lịch sử giữ nguyên.

Up: thêm snapshot/rowversion → kiểm dependency SQL/FK và mã/quan hệ → chép đúng tên/mã/chi tiết SQL → kiểm snapshot/số lượng → bỏ sáu FK nghiệp vụ/bốn index FK hồ sơ → bỏ Wards rồi Provinces. Giữ cột mã nghiệp vụ; không có ID cũ cần xóa. Index mã ứng viên trên cột nghiệp vụ được giữ, không còn liên kết danh mục.

Không chuẩn hóa lịch sử. Mã không khớp chính xác, quan hệ sai, SQL module chưa chuyển, số lượng đổi hoặc snapshot sai đều THROW/rollback trước khi bỏ danh mục. Down từ chối tự bỏ snapshot/tạo catalog rỗng; hạ phiên bản cần migration tiến được rà soát riêng.

**Trạng thái HRM_DB sau triển khai được người dùng cho phép:** 0 pending migrations, 0 bảng Provinces/Wards; 6 hồ sơ trước/sau, 0 ứng viên trước/sau; mã, tên, địa chỉ chi tiết được so khớp chính xác trong RAM. Grants/overrides hiện có giữ nguyên; không xuất giá trị địa chỉ cá nhân ra file. Bằng chứng: live-migration-comparison.json.

Đã dừng đúng website cũ và hai phiên Development, áp migration bằng dotnet ef database update, publish website thông thường vào thư mục Production hiện có, khởi động lại bằng tools/Start-Website.ps1. Giữ appsettings.Production.json, host-environment, certificate, thư mục nghiệp vụ và các lựa chọn ApprovalWorkflow.Enabled hiện có. Production HTTPS 7190, Development localhost HTTPS 7191/HTTP 5058. ISUP Worker PID 1420 không bị dừng/khởi động lại. Không chạy website cũ sau khi bỏ bảng nó vẫn truy vấn.

## 6. Kiểm thử và giới hạn xác nhận

Bằng chứng trong artifacts/administrative-address; không chứa địa chỉ nhân viên Production:

- service-tests.json: **20.095 kiểm tra** toàn bộ quan hệ/mã/đích; single/multiple/partial/incomplete/missing; tên nguồn mâu thuẫn, hai mã thiếu ánh xạ, tỉnh cũ Cồn Cỏ; dấu/không dấu; giữ gốc/chi tiết; xác nhận; file thiếu/JSON lỗi/trùng mã/thiếu version/đích không tồn tại; không đọc lại file; degraded mode và 10.000 lookup đồng thời.
- migration-tests.json: chạy SQL từ **UpOperations EF** trên database **có sẵn** HRM_AuthorizationV2Test_20261205_396bb67d; 2 hồ sơ trước/sau bằng nhau, giữ tên/mã/chi tiết/null, chặn quan hệ sai và rollback, còn 0 bảng danh mục.
- migration-dependency-test.json và migration-final-data-test.json: chặn procedure phụ thuộc; chạy lại toàn bộ SQL copy/đối chiếu cuối trong transaction rollback trên fixture hiện có; chặn mã không chính xác/khoảng trắng. Không thay đổi Production.
- Hai fixture có sẵn đều từ EnsureCreated, **không có chuỗi EF history chuẩn**. Kiểm chính SQL sinh từ migration, không bịa history/replay migration đầu lên bảng đã có. Người dùng sau đó không yêu cầu bước kiểm history trên database tách biệt và cho phép cập nhật database cũ. **Lệnh EF update trên HRM_DB có history thật đã chạy thành công**, sau các kiểm SQL fixture, với so khớp dữ liệu trước/sau và 0 pending.
- http-tests.json: **43 kiểm tra HTTP/SQL thật**, Employee Create/Edit, Candidate Create/Edit/Excel, MyProfile đề nghị/duyệt cuối, Employee Excel, lookup cho Employee, ngoài phạm vi, CSRF, snapshot backend/audit, chuẩn hóa, xung đột RowVersion/version; từ chối tự đánh dấu địa chỉ chỉ có văn bản thiếu mã là đã chuẩn hóa. Các luồng chạy khi fixture không còn bảng danh mục.
- browser-tests.json: **28 kiểm tra Edge headless**, 1366/390 px: cũ/mới, unique auto-fill, split để trống, tìm không dấu, giữ chi tiết, đổi dữ liệu phải xác nhận lại, lazy load đúng cha, dropdown không bị response cũ ghi đè, lỗi mạng tiếng Việt, không lỗi JS/tràn ngang. Đã xem address-editor-1366.png và address-editor-390.png.
- AttendanceTests offline đạt: Chốt công, thứ tự chi nhánh, bỏ cấp 1, model/snapshot và hồi quy chấm công. Không chạy Worker Production.
- Debug và Release build/publish ra artifact riêng; kiểm đủ 7 JSON + license, không dưới wwwroot.
- Sau cho phép triển khai: Debug build tại output Development và Release publish thẳng Production thành công. live-browser-tests.json xác nhận trên **cả 7191 và 7190**: đăng nhập tài khoản hiện có, editor cũ/mới, địa chỉ có một kết quả, trường hợp thiếu/mâu thuẫn phải chọn thủ công, trang chuẩn hóa, Excel, trang Chốt công và bản chụp gốc hồ sơ; **0 POST nghiệp vụ**, không đưa dữ liệu giả vào HRM_DB. tools/Check-Website.py đạt kiểm đăng nhập/đăng xuất/CSRF và các trang quản trị, hợp đồng, quyền, duyệt đơn; giữ ranh giới tài khoản chưa liên kết nhân viên.
- Chưa chạy Linux thực tế hoặc cài/kiểm PWA standalone thực tế. Đã kiểm mobile; runtime dùng Path.Combine, đường dẫn tương đối và tên file thống nhất hoa thường.
- Hợp đồng/địa chỉ chi nhánh/chuỗi tự do không có dependency Province/Ward và không đổi nghiệp vụ. Chưa nghiệm thu thủ công mọi phân hệ trên Production; không tuyên bố toàn hệ thống Production đã được kiểm.

### Hiệu năng

Đo máy phát triển, không phải tải Production:

| Phép đo | Kết quả tham khảo |
|---|---|
| SQL đọc catalog ban đầu | Khoảng 3.152 ms, gồm mở kết nối/khởi tạo |
| SQL lấy xã theo tỉnh, 20 mẫu | Trung bình 6,07 ms |
| JSON init bằng stream | Khoảng 0,31–0,67 giây, tùy tải/JIT |
| Managed giữ lại sau GC | Khoảng 12 MB |
| Cấp phát trong init | Khoảng 29,3 MB |
| Lookup mã, 100.000 lần | Khoảng 0,05 microsecond/lần |
| Lookup đồng thời | 10.000 đạt |

Working set delta có JIT/runtime được ghi riêng trong service-tests.json. SQL lấy danh sách và RAM lookup mã không cùng công việc: không suy hệ số tăng tốc trang từ hai số đó. Chưa load test Production/nhiều browser đồng thời.

## 7. File tạo/sửa

Tạo: Data/AdministrativeAddress/7 JSON + 2 license; Models/AdministrativeAddressSnapshot.cs; ViewModels/AddressEditorModel.cs, AddressNormalizationViewModel.cs; Services/AdministrativeAddressService.cs, AdministrativeAddressPersistence.cs; Controllers/AdministrativeAddressController.cs, EmployeeAddressController.cs; Views/Shared/_AdministrativeAddress.cshtml, _AdministrativeAddressScripts.cshtml; Views/EmployeeAddress/Index.cshtml; wwwroot/js/administrative-address.js; migration/Designer; tests/NhatTanHRM.Tests/AdministrativeAddress/; tools/administrative-address/{download_sources.py,build_data.py,browser_address.py,browser_live_readonly.py,inventory/}; tài liệu này.

Sửa: Program.cs/csproj; ApplicationDbContext, ApplicationDbContext.AuthorizationScopeV2, model snapshot; EmployeeProfile/CandidateApplicant; EmployeeEditViewModel/EmployeeChangeRequestViewModel/CandidateApplicantForm; Employee/MyProfile/Candidate controllers; EmployeeChangeFieldMap/EmployeeChangeRequestFinalApprovalService; endpoint registry/manifest; Employee Create/Edit/Index, MyProfile Index/RequestChange/RequestDetails, EmployeeChangeRequests Details, Candidate Create/Edit/_Form/Details; BusinessHost và lời gọi EmployeeController trong WorkspaceTests.

Bỏ: Models/Province.cs, Models/Ward.cs, Services/WardLookup.cs, wwwroot/js/employee-address.js. Không xóa migration lịch sử.

## 8. Cập nhật và sử dụng

Chỉ bảo trì chủ động; không background tải dữ liệu. Download tool chỉ nhận URL nguồn công khai, không SQL/địa chỉ cá nhân.

1. Xác minh nguồn chính thức/nghị quyết/license, chọn mốc và commit, ghi phạm vi.
2. python tools/administrative-address/download_sources.py tải bộ nguồn đã ghim. Khi cập nhật mới phải sửa mốc/nguồn có chủ ý, không branch latest trong runtime.
3. Nếu còn catalog SQL, công cụ inventory xuất **chỉ đọc** để đối chiếu. Sau khi bỏ bảng, tham chiếu bản kiểm kê công khai, không dựng lại catalog SQL runtime.
4. python tools/administrative-address/build_data.py; cập nhật version, update date, currentAsOf, số lượng kỳ vọng khi đổi nguồn. Assert không khớp phải điều tra, không xóa kiểm tra để ép qua.
5. Rà sourceConflicts/missingOldWardCodeRows/đa đích/note một phần; cập nhật metadata/license; không tự nâng trường hợp thiếu căn cứ thành đầy đủ.
6. dotnet run --project tests/NhatTanHRM.Tests kiểm offline. Cờ SQL/HTTP chỉ dùng database tách biệt có sẵn theo guard, không HRM_DB; không tạo/phục hồi database. -- --suite address
7. Build Debug/Release/publish theo quy trình hiện có. JSON/license tự copy, không wwwroot. Kiểm package trước triển khai. Đổi JSON không tự đổi địa chỉ SQL; chuẩn hóa cần người có quyền xác nhận.

Người dùng: mặc định chọn tỉnh/xã mới + chi tiết. Địa chỉ cũ chọn đủ tỉnh–huyện–xã, xem gốc/kết quả, tự chọn/xác minh khi nhiều đích/chưa đầy đủ rồi tích xác nhận. Chi tiết giữ nguyên. Hồ sơ cá nhân gửi yêu cầu và chờ duyệt, không áp ngay.

## 9. Việc còn lại trước nghiệm thu toàn bộ

1. Nghiệm thu PWA standalone trên thiết bị sử dụng thực tế; kiểm Linux thực tế nếu thuộc đích vận hành (máy hiện tại không cài WSL). Đã kiểm responsive mobile, không coi đó là kiểm app PWA đã cài.
2. Thao tác thay đổi địa chỉ bằng tài khoản nhân viên thật cần phiên nghiệm thu nghiệp vụ phù hợp; đã kiểm đầy đủ luồng tạo/đề nghị/duyệt trên fixture và kiểm đọc bằng tài khoản hiện có trên hai website, không tự tạo hồ sơ hoặc đơn giả trên HRM_DB.
3. Địa danh ngoài phạm vi/ngoại lệ tiếp tục xác minh thủ công, không báo ánh xạ hoàn chỉnh mọi lịch sử. Không tự chuẩn hóa 6 hồ sơ sau migration; người có quyền phải xem trước/xác nhận theo yêu cầu.

Trạng thái: **đã triển khai database/website thật và kiểm đối chiếu dữ liệu, còn các giới hạn nghiệm thu môi trường/thiết bị và ngoại lệ dữ liệu nêu trên**.

### UI follow-up: searchable selects (2026-12-06)

Removed separate address search fields. All old/new administrative selects and conversion candidates now support typing directly in the selection control, accent-insensitive filtering, mouse and keyboard selection, and lazy dependent options. Named selects remain the MVC binding source; unmatched typed text cannot become an administrative code. Published to the existing website and rebuilt/restarted Development. Debug/Release builds succeeded; actual browser checks on ports 7190 and 7191 covered search, mouse/keyboard, old mode, dependent options and mobile overflow without business writes.

The dataset contains no verified village/hamlet-to-successor mapping. See the subsequent village review below for the new structured manual inputs; existing address detail remains unchanged.

### Bổ sung thôn và đối chiếu nguồn chính thức — 06/12/2026

Đã bổ sung nhập/chọn thôn cũ/mới dùng chung, lưu trong snapshot SQL hiện có, giữ thôn gốc, bảo toàn luồng đề nghị–duyệt/audit và chuẩn hóa hàng loạt. Mặc định giữ nguyên tên thôn như nội dung thủ công khi chọn xã mới; không dùng tên giống nhau để suy đoán xã chia tách. Đã tải lại bảng chuyển đổi Cục Thống kê và xác nhận giống nguồn đang triển khai. Chưa tìm được bộ danh mục/ánh xạ thôn có quyền sử dụng và độ đầy đủ đạt yêu cầu: **thôn cũ 0, thôn mới 0, ánh xạ thôn 0 trong runtime; bao phủ xã có thôn 0%**. Chưa nghiệm thu toàn bộ dữ liệu thôn.

Kiểm thử: 20.123 service/data (gồm 28 thôn), 56 HTTP/SQL fixture, 21 trình duyệt thôn và 28 hồi quy địa chỉ đạt; không cần migration. Localhost 7191 có bản sửa giữ thôn mới nhất. Cổng 7190 đã có nhập/lưu thôn, nhưng lần cập nhật JavaScript cuối bị kiểm tra tự động từ chối (`blocked by policy`, không có lý do chi tiết), nên chưa có hành vi giữ tên thôn cuối cùng đó. Hai website vẫn chạy. Chi tiết nguồn, giấy phép, số lượng, schema JSON, giới hạn và tình trạng triển khai tại [ADMINISTRATIVE_VILLAGES_REVIEW.md](ADMINISTRATIVE_VILLAGES_REVIEW.md).
