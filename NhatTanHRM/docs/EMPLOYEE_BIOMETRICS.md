# Sinh trắc học nhân viên

## Chọn thay bằng mẫu server trên giao diện — 08/12/2026

Đã thêm nút **Thay bằng mẫu trên server** tại từng dòng “Máy có mẫu khác” trong chi tiết BulkSync sau khi đợt kết thúc. Người dùng xác nhận đúng nhân viên/máy/ID/ngón/revision trước khi thay. Endpoint mới giữ quyền Sync toàn công ty, CSRF, actor/ownership, ID hiện tại và revision; chỉ job được chọn nhận ConfirmOverwrite, các job khác giữ nguyên. Đợt xác nhận lưu bền vững và chống replay trùng. Retry thông thường không kế thừa xác nhận ghi đè. Mẫu trên server không bị thay trong thao tác này.

Web localhost7191 đang chạy `artifacts/biometric-overwrite-ui` (PID11928 lúc kiểm), Worker vẫn `artifacts/biometric-cross-model` (PID14600). Build không lỗi/cảnh báo; 230 kiểm tra biometric, 427 Authorization V2 và 9 kiểm tra trình duyệt thay mẫu qua. Đã kiểm read-only trên Web thật; không tạo xung đột giả trong HRM_DB hoặc thiết bị.

Ngón7 của Hoàng/ID6 trên Red River đã thay bằng mẫu server revision3 theo xác nhận trực tiếp, Completed/Synced sau readback. Bản tổng hợp Red River cuối có 251 mục Completed, không còn lỗi trong đợt đó. Hồ sơ này hiện có 6 mẫu vân tay ở các vị trí 1,2,3,6,7,8; “ngón7” là vị trí, không phải số lượng mẫu.

Chưa có kiểm tra sinh trắc 1:N để phát hiện cùng một ngón đăng ký ở vị trí hoặc người khác. Kiểm mẫu/readback giống hệt không thay thế matcher sinh trắc; không hiển thị hoặc tuyên bố đã kiểm trùng đầy đủ.

Đã dọn khoảng 48 GiB build cũ theo yêu cầu ổC đầy, giữ source, log, checkpoint và runtime đang chạy. Các binary lịch sử bên dưới phần lớn đã xóa; khi cần dùng tool phải build lại, không khôi phục hoặc sao lưu tùy ý.

## Bỏ giới hạn cùng model cho vân tay — chỉ đạo tiếp ngày 08/12/2026

Theo yêu cầu trực tiếp của người dùng, `BiometricCompatibility` không còn so model hoặc firmware khi đồng bộ **vân tay**. Vẫn yêu cầu định dạng Fingerprint, máy có EnrollmentSupported và vị trí ngón thuộc khoảng hỗ trợ. Worker vẫn xác minh đúng chủ ID, revision/quyền hiện tại, kiểm mẫu trước khi ghi, yêu cầu xác nhận riêng nếu máy có mẫu khác và đọc lại để xác nhận. Quy tắc FaceModel/JPEG không đổi.

Các dòng vân tay SkippedIncompatible trong batch đang chạy được xét lại bằng khả năng hiện tại. Với batch đã kết thúc, status chỉ báo số mục có thể thử lại, giữ lịch sử cũ; nút **Đồng bộ các mục còn lại** tạo lượt thử lại các mục chưa hoàn tất, giữ nguyên các dòng Completed. Mẫu đã đổi revision không được tự thay bằng dữ liệu mới trong lệnh cũ. Không sửa hàng loạt trạng thái lịch sử hoặc tự cấp ConfirmOverwrite.

Build `artifacts/biometric-cross-model` đạt 0 lỗi/0 cảnh báo; 217 kiểm tra sinh trắc học, 427 Authorization V2 và 11 kiểm tra trình duyệt bulk RAM qua. Kiểm tra mới bao gồm ghi mẫu thiếu sang model khác rồi đọc lại, không ghi lại mẫu đã giống, kiểm capability/slot/format, xét lại dòng từng bị chặn model và giữ giới hạn FaceModel.

Đã nạp Web localhost7191 và Worker CMS7660/Alarm7661 từ `artifacts/biometric-cross-model` (PID30432/14600 lúc kiểm). Batch Red River đang chạy tiếp; sáu ngón của Hoàng từng bị bỏ qua do khác model đã được xếp Queued qua coordinator, không cần gửi lại 140 hồ sơ. Chưa báo các mẫu này Completed trước khi Worker trả kết quả thật. Kiểm giao diện thật qua `tools/biometric-bulk/check_cross_model.py` đạt, không gửi thêm POST đồng bộ.

## Đồng bộ hàng loạt và trạng thái mới nhất — 08/12/2026

Đã đưa nút **Đồng bộ nhân viên xuống máy** lên Web thử https://localhost:7191, cùng nút theo từng dòng thiết bị. Trang `/EmployeeBiometrics/BulkSync` cho chọn một/tất cả máy, vân tay/khuôn mặt/thẻ, theo dõi từng nhân viên, tải lại tiến độ và thử lại các mục lỗi. Chỉ người có quyền Sync toàn công ty được dùng; giữ CSRF, actor/scope, revision, reservation/ownership và xác nhận ghi đè riêng. Batch chỉ lưu metadata vào ResultJson, không cần migration mới; SDK tiếp tục ở Worker. Checkpoint được lưu trước khi nhả khóa thiết bị và thông báo IPC; khởi động lại Web tìm lại child theo RequestId.

Đã tiếp nhận lịch sử MCCTEST mà không gửi lại cả 140 hồ sơ, thử lại thật và tăng kết quả từ 132 lên **140/140 hồ sơ thành công**. Hai hồ sơ trùng tên đã hoàn tất sau bản sửa bỏ qua ID thuộc binding UserVerified của người khác; ID đó vẫn được giữ cho chủ cũ. Tên trùng chưa xác minh vẫn bị chặn.

Người dùng xác nhận lấy mẫu MCCTEST thay server đúng Employee1014/ID6/ngón1 và Employee1039/ID141/ngón6,7. Hai Pull đã Completed sau khi máy online lại, nâng revision lần lượt thành 4 và 2/2. `BiometricPullForm.Slots` cho giới hạn chính xác vị trí; không truyền vẫn tương thích client cũ. Ba lệnh Sync đối chiếu revision mới đều Completed/NativeMutationStarted=false, không ghi xuống máy. Kết quả cuối **140 hồ sơ + 10 mẫu tương thích Completed**, 176 mẫu không tương thích được bỏ qua, batch `43126187-c6fc-4c76-ae43-a3adca90c421`. Không tự đẩy sang máy khác sau khi lấy lên. Hai bàn tay chọn ngón đã được lật ngang theo yêu cầu, hai ngón cái hướng vào giữa và vẫn giữ đúng số slot/vùng bấm.

Runtime mới: Web `artifacts/biometric-hands`, Worker `artifacts/bulk-sync-final`. Kiểm chứng: 211 kiểm tra sinh trắc học tổng hợp, 427 Authorization V2, 11 kiểm tra trình duyệt bulk RAM, kiểm HTTP và desktop/mobile thật. Model không lệch snapshot. Build không có lỗi biên dịch; NU1900 do nguồn dữ liệu vulnerability NuGet không truy cập được. EHome vẫn chập chờn, máy Test chưa được xác nhận ổn định, chưa đẩy toàn bộ sang các chi nhánh.

Chi tiết ID đợt/lệnh, PID, kết quả và bước tiếp theo tại [bàn giao, mục 11](BAN_GIAO_CHAM_CONG_2026-12-08.md#11-tiếp-tục-triển-khai-ngày-08122026-khoảng-1330). Các mục sau đây là lịch sử, không thay thế trạng thái runtime trong bàn giao.

## Lấy dữ liệu từ máy — 08/12/2026

Web localhost7191 và Worker CMS7660/Alarm7661 đang dùng bản build `artifacts/biometric-import`. Đây là chạy thử cục bộ bằng các launcher hiện có, không publish hoặc push Git. Giữ nguyên connection HRM_DB và kho khóa Windows hiện có. Migration `20261208022033_AddBiometricImportMetadata` đã áp: chỉ thêm `BiometricOperations.ResultJson` nullable để lưu danh sách/progress **metadata**, không chứa ảnh hoặc template. HRM_DB hiện có 88 migration history, không còn thay đổi model pending; 127 nhân viên và 44 quyền mặc định được giữ nguyên.

Nút **Đồng bộ từ máy** có ở từng thiết bị trong Quản lý máy chấm công và trong tab Sinh trắc học của nhân viên. Trang `/EmployeeBiometrics/Import` có hai phạm vi:

- **Nhân viên đang chọn:** chọn máy, vân tay/khuôn mặt, rồi Đọc từ máy. Worker chỉ dùng người dùng/ID đã có trên máy, xác minh đúng chủ sở hữu và đọc lại đúng mẫu. Không cấp ID máy mới, tạo người dùng trên máy, đổi thông tin nhân sự hoặc đẩy mẫu sang thiết bị khác. Mẫu thiếu trên máy không xóa mẫu trung tâm; mẫu khác ở trung tâm cần checkbox thay thế riêng.
- **Danh sách nhân viên trên máy:** đọc danh sách trước, đối chiếu ID theo thiết bị, ID chung và tên đã bỏ dấu; tái sử dụng alias đã được người dùng xác nhận. Tên trùng/viết gọn hoặc liên kết khác cần xác nhận rõ. Chọn hồ sơ có sẵn hoặc tạo hồ sơ mới sau khi xem lại họ tên; tối đa 500 dòng/lượt. Nhân viên mới chỉ có tên, mã NV tăng dần 6 chữ số và chi nhánh của máy; không tạo tài khoản, vai trò hoặc suy đoán các trường hồ sơ còn thiếu. Thử lại dùng liên kết thiết bị/ID để tránh tạo trùng.

Nhập toàn máy đòi Register và Sync ở phạm vi toàn công ty, thêm Employees.Create cùng phạm vi khi tạo hồ sơ. Nhập từng người vẫn kiểm phạm vi nhân viên/thiết bị ở Web và Worker; inventory/result chỉ trả cho đúng actor và phạm vi được phép, mọi POST giữ CSRF. Tất cả thao tác máy của luồng lấy lên đều chỉ đọc. Template được mã hóa vào bảng sinh trắc học; trình duyệt, IPC, metadata JSON và audit không nhận bytes/ciphertext. FaceModel giữ ràng buộc model/firmware khi người dùng chọn đồng bộ xuống sau này.

Mỗi vị trí lưu riêng cùng kết quả đối chiếu và phiên bản đã chụp lúc gửi yêu cầu. Khóa mẫu theo nhân viên/vị trí, RowVersion, UNIQUE và kiểm revision của cả bản đã xóa bảo vệ nhập đồng thời; một yêu cầu đang chờ không được khôi phục mẫu đã bị xóa sau đó. Replay cùng yêu cầu hoặc cùng inventory/nhân viên không tạo thêm hồ sơ, tác vụ hay revision. Dữ liệu đã nhập được giữ khi mất phiên; tác vụ chờ kết nối lại và không tự ghi đè phiên bản mới.

Kiểm chứng máy thật bằng MVC/Identity/CSRF tại 7191: máy VEC trả **121 người dùng**, **108 dòng khớp**, **13 dòng cần đối chiếu**; chưa áp nhập toàn bộ hoặc tự tạo nhân viên thật. Đã lấy và đọc đối chiếu **5 vân tay** (vị trí 2,3,6,7,8; 512 byte/mẫu) từ VEC và **1 FaceModel 272 byte** từ máy Nhà Hàng vào hồ sơ Nguyễn Như Hoàng. Hai tác vụ Pull đều Completed, NativeMutationStarted=false; không tạo tác vụ Sync xuống máy. Đây là bằng chứng xuất/nhập mẫu, chưa thay thế nghiệm thu nhận dạng khuôn mặt giữa các model khác nhau.

Build Web/Worker/test không lỗi/cảnh báo; 151 kiểm tra sinh trắc học và 427 kiểm tra phân quyền đạt. Có 19 kiểm tra MVC/Razor/Edge cho giao diện lấy lên bằng RAM, gồm preview, xác nhận tạo mới, replay khi mất phản hồi, thử lại inventory lỗi, khuôn mặt, máy offline và màn hình 390px; 32 kiểm tra trình duyệt cũ cũng đạt. GET thật trên 7191 đã xác nhận cả hai chế độ, nút ở thiết bị/hồ sơ, thông báo inline và script mới. Log và ảnh tại `artifacts/biometric-import/`.

MCCTEST có phiên thu `25fd547a-2a73-4ae9-8e04-78e195cc95cb`, vị trí9, StopUnconfirmed, không có mẫu chờ lưu. Đã giữ nguyên lease khi cập nhật Worker, không gửi lại lệnh thu hoặc tự xác nhận cảm biến đã dừng. Các máy khác dùng luồng lấy lên bình thường; MCCTEST cần người vận hành thoát chế độ thu rồi chọn **Xác nhận đã kết thúc tại máy** trước khi dùng tiếp.

Trong lượt trước đó đã sửa luồng xóa: máy chưa từng nhận mẫu được bỏ qua, không gửi truy vấn/xóa vân tay tới camera không có bản quản lý; mẫu thay thế ngoài hệ thống được giữ và ghi ReplacedExternally. Xóa có thể tiếp tục khi capability đã cũ/offline; central chỉ xóa khi các bản quản lý đã kết thúc xử lý. Đã hoàn tất bảy yêu cầu xóa người dùng đã gửi trước khi kiểm tra lấy lên. Khung alert đỏ đã được thay bằng thông báo inline; xác nhận hành động xóa vẫn được giữ.

Các mục bên dưới ghi lịch sử các đợt trước, không phải đường dẫn runtime hiện tại.

## Kiểm tra phần cứng ngày 08/12/2026

- Worker người dùng khởi động bằng `dotnet run` chưa bật `Isup:BiometricsEnabled`, nên máy online nhưng lệnh Probe chờ IPC. Đã chạy Worker với sinh trắc học bật trên cùng CMS7660/Alarm7661, dùng launcher và kho khóa cũ; không chạy Worker song song, không publish/push. Web localhost7191 bị treo đã được thay bằng bản build thử; Web7191 đang dùng `artifacts/hardware-acceptance/fixed`, Worker7660 đang dùng `artifacts/hardware-acceptance/verified`. Các thay đổi Probe trong bản sau chỉ chạy ở Worker, không đổi hợp đồng Web/IPC.
- Bắt được timeout SQL khi đồng bộ nhiều máy: transaction Serializable đọc các ID trong AttendanceEvents giữ khóa phạm vi trên dữ liệu đang được nhận. Đã đổi transaction giữ ID sang ReadCommitted; vẫn giữ khóa cục bộ, `sp_getapplock` độc quyền theo thiết bị, UNIQUE theo thiết bị/ID và thiết bị/nhân viên, kiểm thiết bị thật và commit reservation trước tác động native. Sáu máy chưa có reservation đã hoàn tất đồng thời sau sửa; không timeout và không cấp trùng ID trong lượt này.
- Đã xác minh thông tin Nguyễn Như Hoàng trên 11 máy đang có phiên, đều giữ ID6. MCCTEST lưu tên viết gọn **Hoang**, không phải chỉ khác dấu. Người dùng xác nhận trực tiếp ID6 là hồ sơ của mình: đã lưu `AcceptedLegacyName=Hoang` **riêng** binding Employee1014/Device22/ID6, kèm AuditLog `ConfirmIdentity`. Không đổi tên/user/quyền/mẫu trên máy, không coi mọi tên viết gọn là khớp. Worker đã đọc lại và xác minh binding thành công.
- Đồng bộ lại ngón7 trên MCCTEST đã Completed sau đối chiếu đúng bytes/ID/vị trí. Trên VEC và Sapa, ngón7 đã có mẫu khác: OverwriteConfirmationRequired, không ghi đè. Đây chưa phải bằng chứng đã ghi mới hoặc nhận dạng thành công tại máy đích. Thăng Long chưa có phiên sống: tác vụ WaitingForDevice, không đổi ID để thử lại.
- Sau các thao tác trên vẫn có 127 nhân viên, bốn mẫu gốc 512 byte/revision1, 107 ánh xạ chung; đã thêm 11 reservation theo máy, không có cặp DeviceId/NumericId trùng. Luồng nhận dữ liệu thật tiếp tục hoạt động; không chạy kiểm thử nghiệp vụ chấm công, không sửa/xóa lịch sử để nghiệm thu.
- Phát hiện SDK8 sau khi MCCTEST mất phiên: callback `ENUM_DEV_OFF` thực tế có outLen0 bị bộ đọc RegistrationInfo bỏ qua. Đã sửa xử lý callback không có payload bằng SDK userId, kiểm duy nhất và generation, phát trạng thái offline ngay; callback session cũ/không rõ không được làm offline phiên mới hoặc máy khác. Bản sửa đã được đưa vào Worker. Không tự gửi lại capture/ghi có kết quả chưa rõ và không tự bỏ lease StopUnconfirmed.
- Probe mới hiển thị tên máy ở thông báo tác vụ theo đúng nhân viên; không đặt tên đó vào capability dùng chung giữa hồ sơ. Thông báo xung đột nêu tên trên máy để người vận hành đối chiếu. Build Web/Worker/test không lỗi/cảnh báo; 120 kiểm tra sinh trắc học tổng hợp đạt, gồm ba kiểm tra callback offline không payload, bảo vệ phiên reconnect, alias viết gọn có phạm vi và riêng tư thông báo Probe. Log nghiệm thu tại `artifacts/hardware-acceptance/`.
- Chưa nghiệm thu đăng ký ngón6 mới và nhận dạng trực tiếp: người dùng tự thao tác trên giao diện; MCCTEST có ngắt kết nối SDK8 sau lần xác minh thành công. Khuôn mặt/JPEG cần ảnh thật do người dùng chọn và thiết bị hỗ trợ: Nhà Hàng đã xác nhận hỗ trợ khuôn mặt, MCCTEST không hỗ trợ. Không dùng ảnh giả hoặc ghi đè khuôn mặt hiện có để đánh dấu hoàn tất.

Các mục bên dưới mô tả các đợt trước và trạng thái tại thời điểm đó.

## Cập nhật ID theo thiết bị và ảnh khuôn mặt — 07–08/12/2026

Đợt này chỉ sửa mã, build, kiểm thử RAM và áp migration bổ sung. Không publish/push, không thay tiến trình Web/Worker đang chạy và không gửi lệnh đến máy thật. Bản build mới nằm tại `artifacts/biometric-device-identity`; cần chạy **cả Web và Worker của bản này** khi nghiệm thu, tránh ghép Web mới với Worker cũ.

### ID và quyền sở hữu

- Migration `20261207163941_AddDeviceEmployeeIdentity` đã áp HRM_DB; giữ nguyên 86 migration đã áp trước đó, hiện có 87 migration history. Chỉ thêm `AttendanceDeviceEmployeeMappings` và cột thông báo cho `BiometricDeviceSyncs`. Không sao chép, xóa hoặc đổi ID trong 106 ánh xạ chung hiện có. Bảng mới chưa có reservation thật vì chưa chạy Worker mới.
- `UNIQUE(DeviceId,EmployeeId)` và `UNIQUE(DeviceId,NumericId)` bảo vệ mỗi nhân viên/ID trên từng máy. CHECK buộc mã là số dương và khớp NumericId, nên `7` và `0007` không thể được cấp cho hai người trên cùng máy. RowVersion bảo vệ cập nhật đồng thời.
- Worker khóa lệnh theo thiết bị trong tiến trình và bằng SQL session `sp_getapplock`; cấp ID dùng thêm transaction Serializable và khóa theo thiết bị. Sau khi giữ ID, commit reservation **trước** khi ghi máy. Mất kết nối, từ chối ghi hoặc restart không giải phóng/đổi ID đó.
- Khi chưa có reservation: đọc đầy đủ danh sách người dùng trên phiên ISUP hiện tại, kiểm database và ID trong lịch sử thiết bị, rồi kiểm điểm ID lần nữa. Giữ ID cũ hợp lệ; có thể nhận diện một ID đang có trên máy khi tên xác định duy nhất. Khi không có ID, chọn số dương chưa dùng. Danh sách thiếu, tên trùng, ID thuộc người khác hoặc chủ sở hữu không xác minh được đều dừng; không suy đoán hoặc dùng xác nhận thay mẫu để vượt kiểm tra chủ sở hữu.
- Đối chiếu tên bỏ dấu tiếng Việt, Đ/đ, hoa/thường, khoảng trắng và dấu phân cách; không ghép gần đúng hai tên khác nhau. Các alias tên đã được người dùng xác nhận trong audit nhập `cct11.xlsx` vẫn được đọc đúng phạm vi nhân viên/ID. Tên gửi xuống máy chỉ gồm họ tên có dấu, không kèm mã nhân viên; giới hạn 32 byte UTF-8, không cắt dở ký tự. Tên trùng hoặc trùng sau rút gọn không được tự dùng làm bằng chứng sở hữu; cần ID đã liên kết hoặc xác nhận rõ. Tiếp tục nhận diện tên có tiền tố mã từ các bản trước.
- Bản ghi máy chưa có nhân viên được coi là chưa có mẫu, không gọi truy vấn mẫu của firmware vốn từ chối mã người dùng chưa tồn tại. Chỉ dùng API tạo mới `UserInfo/Record`, đọc lại danh tính rồi mới ghi mẫu. Không dùng `UserInfo/SetUp` để ghi đè một người dùng đã có.
- Đồng bộ thông tin nhân viên có thể thực hiện khi chưa có vân tay/khuôn mặt. Mỗi máy hiển thị ID, tình trạng xác minh, trạng thái tác vụ, nguyên nhân và nút thử lại. Máy offline nhận tác vụ bền vững để chờ kết nối.

### Camera và đồng bộ mẫu

- Khuôn mặt có thêm **Chụp / tải ảnh khuôn mặt**: camera máy tính/điện thoại, xem trước, chụp lại, hoặc JPEG/PNG trực tiếp. Camera chỉ bật khi người dùng yêu cầu; dừng track khi chụp, đóng, ẩn trang hoặc tháo modal AJAX. Cần HTTPS/localhost để mở camera; chọn tệp vẫn dùng được nếu camera bị từ chối.
- Server giới hạn upload 5 MB, xác minh định dạng bằng decoder SkiaSharp, giới hạn kích thước/pixel, xử lý hướng EXIF, bỏ metadata/GPS và chuẩn hóa JPEG tối đa 1 MB. Ảnh chỉ được lưu dạng mã hóa theo employee/slot, không đặt dưới wwwroot hoặc trả mẫu gốc về DTO.
- Giữ revision ban đầu và ClientRequestId khi mất phản hồi: thử lại cùng yêu cầu trả về kết quả cũ thay vì tạo thêm revision. Thay ảnh trung tâm cần xác nhận; xác nhận này **không** cho phép ghi đè mẫu khác trên bất kỳ máy đích nào.
- JPEG gửi theo đường tạo `FaceDataRecord` hoặc thay `FDSetUp` phù hợp với trạng thái đã đọc, kèm tên người dùng đã xác minh. Phản hồi được kiểm trạng thái và đọc lại; vẫn báo `VerificationRequired` nếu chưa đối chiếu đúng mẫu. Firmware có thể chuẩn hóa lại JPEG: không suy từ việc gửi thành công rằng đã nhận dạng được người; cần kiểm máy thật.
- Vân tay cho phép đồng bộ trong cùng model qua các bản vá firmware, luôn kiểm ghi/đọc lại đúng bytes; khác model vẫn báo chưa xác nhận tương thích. FaceModel nhị phân giữ ràng buộc model/firmware, JPEG chỉ yêu cầu máy thực sự hỗ trợ ghi khuôn mặt. Không bỏ kiểm khả năng hỗ trợ vì máy đang online.
- Luồng nhận dữ liệu chỉ được chỉnh tối thiểu để ưu tiên ID đã xác minh theo thiết bị và tránh fallback về ID chung của cùng nhân viên sau khi đã có ID riêng khác. Không cập nhật lại lịch sử hoặc sửa cách tính công. Theo yêu cầu người dùng, không chạy bộ kiểm thử chấm công/lịch sử/chốt công trong đợt hồi quy này.

### Kiểm chứng và nghiệm thu máy thật

- Build Release Web/Worker và các test: không lỗi/cảnh báo. Bộ sinh trắc học gồm 27 kiểm tra transport/session, 55 workflow và 33 kiểm tra ID/concurrency/ảnh; bao gồm 40 nhân viên cấp ID đồng thời, sáu lần giao cùng lệnh chỉ thu một lần, ID có số 0 đầu, khoảng ID thưa, ID bị chiếm sau reservation, mất phản hồi sau tạo người dùng và tách consent trung tâm/máy đích.
- 57 kiểm tra trình duyệt dùng Razor/MVC/service thật với RAM, thiết bị và camera giả: 32 luồng vân tay/khuôn mặt cũ và 25 camera/upload/ID theo máy; gồm batch online/offline, CSRF, ảnh giả, chụp lại, từ chối camera, dừng camera khi tháo AJAX, mất phản hồi upload rồi thử lại, giao diện 390/768/1440. Ảnh kiểm tra là dữ liệu tổng hợp; không mở camera thật.
- Hồi quy offline đã đạt: phân quyền 427 kiểm tra; Workspace 1.875; tính lương, lịch sử/schema/PDF/Excel lương; thông báo; địa chỉ hành chính; startup; người thân. Không chạy các fixture SQL/HTTP có ghi nghiệp vụ HRM_DB hoặc yêu cầu database thử riêng. Các con số này không thay thế kiểm tương tác ghi dữ liệu trên SQL thật hay nghiệm thu phần cứng.
- Sau áp migration vẫn giữ 127 nhân viên, 4 mẫu sinh trắc học, 56.366 sự kiện và 106 ánh xạ chung; không cấp thêm quyền và không đổi 44 quyền mặc định.

Khi có máy để nghiệm thu:

1. Chạy Web mới bằng F5 hoặc launcher hiện có trỏ `-ArtifactsRoot artifacts/biometric-device-identity`. Với Worker, chỉ chuyển tiến trình sau khi kiểm đúng bản đang chạy, cổng 7660/7661 và không còn phiên thu chưa kết thúc. Launcher hiện có nhận `-ArtifactsRoot artifacts/biometric-device-identity`; không khởi động song song Worker hoặc thay khóa mã hóa. Chưa thực hiện bước chuyển này trong đợt offline.
2. Chọn nhân viên đã có ID, probe máy và đồng bộ thông tin trước; kiểm ID không đổi, tên có/không dấu khớp đúng người. Chọn nhân viên chưa có ID để kiểm reservation, user mới và đọc lại trên máy.
3. Đồng bộ một ngón sang một máy cùng model trước, đối chiếu mẫu và thử nhận dạng trên máy; sau đó mới batch sang các máy được phép. Với khác model, giữ trạng thái chưa tương thích nếu chưa có bằng chứng hỗ trợ.
4. Chụp/tải ảnh một người, lưu, theo dõi từng máy và thử nhận dạng trực tiếp; kiểm trường hợp ảnh thiếu sáng/nhiều khuôn mặt. Không coi gửi JPEG hoặc có bản ghi FPID là đủ chứng minh nhận dạng.
5. Kiểm máy offline, mất kết nối giữa tạo user/ghi mẫu, thử lại và xác nhận ID không thay; tạo xung đột có kiểm soát trên nhân viên/máy thử để xác nhận dừng mà không ghi đè người khác. Chỉ dùng bản ghi thử được người vận hành chỉ định, không xóa hay thay mẫu đang dùng của người khác.

Tham chiếu giao thức: [Hikvision UserInfo/Search, Record và FaceDataRecord](https://open.hikvision.com/hardware/v2/08%E5%8D%8F%E8%AE%AE%E9%80%8F%E4%BC%A0/%E6%98%8E%E7%9C%B8%E9%97%A8%E7%A6%81.html), [Hikvision luồng cấu hình khuôn mặt](https://open.hikvision.com/hardware/v2/%E6%8E%A5%E5%8F%A3%E5%AE%9A%E4%B9%89/NET_DVR_SendWithRecvRemoteConfig%28ACS_USERFACE%29.html). Các mục lịch sử bên dưới mô tả bản trước đợt ID theo thiết bị này.

Nhánh triển khai: `test/isup-biometric`. Không merge `main`, không publish website Production7190. Migration `20261207123215_AddEmployeeBiometrics` **đã áp dụng HRM_DB ngày 07/12/2026 theo xác nhận trực tiếp của người dùng**; kiểm lại lịch sử không còn migration pending trong nhánh này. Người dùng đã cho phép sửa Worker và sau đó yêu cầu dùng Worker7660/Web7191, thay cho hướng dẫn chung không sửa Worker.

Theo chỉ đạo tiếp theo của người dùng, Web thật đang thử tại `https://localhost:7191`, dùng HRM_DB và đăng nhập hiện có. Worker mới dùng chung CMS7660/Alarm7661, bật đầy đủ nhận chấm công/lịch sử và sinh trắc học; giữ cấu hình kết nối và kho khóa ban đầu. Đã xác nhận 12 máy kết nối lại và HistoryWorker tiếp tục đọc lịch sử. Web Production7190 giữ nguyên tiến trình. Worker cách ly17660 đã dừng, Web5086 đã dừng; không cần đổi cấu hình các máy đang dùng7660. Bản Worker gốc đã sao lưu riêng theo yêu cầu ban đầu vẫn được giữ để khôi phục.

Tab chỉ hiện khi có `Biometrics.View`; migration không tự cấp quyền cho vai trò/tài khoản hiện có. Máy online chưa có capabilities được chọn để bấm Kiểm tra; nút thu vẫn khóa cho đến khi Worker xác nhận hỗ trợ. Máy offline hoặc đã xác nhận không hỗ trợ vẫn bị khóa. Đã kiểm thật MCCTEST: probe, truy vấn nhân viên/mẫu, thu và lưu hai vị trí ngón tay rồi đọc lại đúng mẫu. Máy Nhà Hàng đã đăng ký trong HRM_DB là MCC001; chưa có DeviceID MCCNH, cần người dùng xác nhận đúng máy camera trước khi gửi lệnh tới camera đó. `http://localhost:5084` vẫn chỉ là RAM mô phỏng.

## Chức năng

- Tab Sinh trắc học trong chi tiết nhân viên, chuyển Vân tay/Khuôn mặt bằng AJAX. Tối đa 10 ngón tay và một khuôn mặt. Modal SVG hai bàn tay có bàn phím; modal khuôn mặt hướng dẫn đứng trước camera máy chấm công, không giả lập video.
- Chỉ chọn máy online đã kiểm khả năng hỗ trợ. Capabilities gắn với phiên kết nối hiện tại, model và firmware. Không suy ra hỗ trợ khuôn mặt chỉ từ nhãn model.
- Thu mẫu → xem metadata chất lượng/kích thước → xác nhận lưu hoặc loại bỏ/thu lại. Mẫu chờ được mã hóa, hết hạn sau 10 phút. Không truyền mẫu hoặc ảnh về trình duyệt.
- Khi lưu, phiên bản trung tâm và các yêu cầu đồng bộ được ghi trong cùng transaction SQL. **Tự tạo yêu cầu cho mọi thiết bị đang hoạt động, đã đăng ký ISUP và thuộc phạm vi quyền của người lưu**, kể cả máy nguồn và máy offline. Máy nguồn đã xác nhận không bị ghi lại dư thừa. Máy không tương thích báo riêng, không ghi mẫu.
- Máy offline chờ và được xét lại sau 30 giây. Khi mất phiên ISUP giữa chừng, tác vụ tự động chờ kết nối lại, đọc đối chiếu trước khi tiếp tục. Lỗi ghi không rõ kết quả trong phiên còn sống chuyển sang cần đối chiếu, không tự gửi lại mù quáng. Phiên bản cũ bị thay thế không được gửi sau khi đã có phiên bản mới.
- Mẫu khác ở máy đích yêu cầu xác nhận ghi đè **riêng từng máy**; xác nhận đăng ký lại trên máy nguồn không cấp phép ghi đè các máy khác. Modal đồng bộ hiển thị kết quả từng máy và thử lại.
- Chỉ tạo người dùng trên máy nếu chưa tồn tại. Thao tác SyncUser có thể cập nhật riêng họ tên của ID đã xác minh qua UserInfo/Modify, giữ loại người dùng/hiệu lực đã có và kiểm tra lại các trường quyền; không sửa mật khẩu hoặc quyền truy cập. Ghi mẫu đúng mã chấm công đang được ánh xạ và đúng vị trí.
- Chỉ báo đăng ký thành công khi đọc lại đúng mẫu, mã người dùng và vị trí. Xóa chỉ tác động mẫu đã quản lý và đối chiếu được; không xóa người dùng hoặc toàn bộ thư viện. Xóa toàn bộ giữ mẫu trung tâm trong trạng thái chờ xóa cho đến khi mọi bản sao đã gửi được xác nhận xóa. Các yêu cầu chưa từng ghi bị hủy.
- Mỗi máy có tối đa một phiên thu chưa giải phóng. Timeout không đồng nghĩa cảm biến đã dừng. Khi chưa có xác nhận thiết bị kết thúc, giữ `StopUnconfirmed`; người vận hành có thể xác nhận đã trực tiếp thoát trên máy bằng thao tác audit riêng `StoppedByOperator`.

## Quyền và dữ liệu

Năm quyền mới: `Biometrics.View`, `Register`, `Delete`, `Sync`, `History`; các quyền thao tác phụ thuộc View. Không cấp grants tự động. Backend kiểm đồng thời Employees.View, quyền sinh trắc học, phạm vi nhân viên/thiết bị và chủ sở hữu phiên thu. Lưu yêu cầu cả Register và Sync vì bắt buộc tự đồng bộ mọi máy.

Migration chỉ tạo năm bảng `EmployeeBiometricTemplates`, `BiometricDeviceSyncs`, `BiometricOperations`, `BiometricDeviceCapabilities`, `BiometricAudits`; thêm năm permission và bốn dependency. Không sửa dữ liệu nhân viên/chấm công, không thêm role grant, không tự seed/migrate khi startup. Các bảng có RowVersion, khóa duy nhất chống yêu cầu trùng/thu trùng/đồng bộ trùng; FK Restrict giữ lịch sử.

Mẫu trung tâm, mẫu chờ và bản mẫu đã xác nhận từng máy mã hóa bằng Data Protection, purpose riêng ràng buộc nhân viên/vị trí. Dùng kho khóa ISUP hiện có, DPAPI, cùng tài khoản Windows cho Web/Worker. Không xóa kho khóa khi dọn đầu ra build. Vân tay tối đa 16 KiB, ảnh/model khuôn mặt tối đa 1 MiB. Ưu tiên model khi firmware cung cấp; nếu chỉ trả JPEG thì ảnh chính là dữ liệu cần thiết để đăng ký, được mã hóa như mẫu, không có ảnh preview công khai.

Kênh nội bộ Named Pipe giới hạn cùng tài khoản Windows, thông điệp Data Protection chứa operation ID/actor/nonce/thời gian, chống phát lại, không chứa mẫu. Web không đăng ký transport SDK. Worker đọc lệnh từ HRM_DB và kiểm quyền lại ngay trước tác động thiết bị. Kênh hiện dành cho Web/Worker **trên cùng máy Windows**, không phải API liên máy/Linux.

Audit chỉ ghi actor, nhân viên, thiết bị, vị trí, hành động, thời điểm và trạng thái. Tắt SDK file log khi bật sinh trắc học; không spool payload chứa template. Không log request/response mẫu, ciphertext hoặc lỗi thiết bị nguyên văn. Luồng chấm công thông thường và lịch sử vẫn đi theo pipeline hiện có.

## ISAPI qua phiên ISUP đã xác thực

Transport tạo request phía máy chủ; trình duyệt không được gửi endpoint/body tùy ý. Các endpoint dưới đây là đường triển khai cần tiếp tục xác nhận theo firmware thực tế:

| Chức năng | Method / endpoint | Nội dung chính |
| --- | --- | --- |
| Danh tính | GET `/ISAPI/System/deviceInfo` | Model/firmware |
| Khả năng | GET `/ISAPI/AccessControl/capabilities` | isSupportCaptureFingerPrint/isSupportCaptureFace |
| Giới hạn ngón | GET `/ISAPI/AccessControl/CaptureFingerPrint/capabilities` | min/max fingerNo |
| Thu vân tay | POST `/ISAPI/AccessControl/CaptureFingerPrint` | XML CaptureFingerPrintCond với fingerNo đã chọn, như phép kiểm MCCTEST trước đây |
| Kiểm nhân viên | POST `/ISAPI/AccessControl/UserInfo/Search?format=json` | UserInfoSearchCond.EmployeeNoList |
| Tạo nếu thiếu | POST `/ISAPI/AccessControl/UserInfo/Record?format=json` | UserInfo employeeNo/name/userType=normal |
| Khả năng ghi ngón | GET `/ISAPI/AccessControl/FingerPrintCfg/capabilities?format=json` | Setup/Download, cover, giới hạn |
| Đọc ngón | POST `/ISAPI/AccessControl/FingerPrintUpload?format=json` | FingerPrintCond employeeNo/cardReaderNo=1/fingerPrintID |
| Ghi ngón | POST `/ISAPI/AccessControl/FingerPrint/SetUp?format=json` hoặc `FingerPrintDownload?format=json` | FingerPrintCfg employeeNo/enableCardReader=[1]/fingerPrintID/fingerType/fingerData |
| Xóa ngón | POST `FingerPrint/SetUp?format=json` hoặc PUT `FingerPrint/Delete?format=json` | Chỉ vị trí cụ thể, kiểm capability xóa trước |
| Khả năng khuôn mặt | GET `/ISAPI/Intelligent/FDLib/capabilities?format=json` | setUp/modelData |
| Thu khuôn mặt | POST `/ISAPI/AccessControl/CaptureFaceData` | XML CaptureFaceDataCond captureInfrared=false, dataType=binary |
| Tiến độ khuôn mặt | GET `/ISAPI/AccessControl/CaptureFaceData/Progress` | Chỉ hiển thị captureProgress thực tế |
| Đọc khuôn mặt | POST `/ISAPI/Intelligent/FDLib/FDSearch?format=json` | faceLibType=blackFD, FDID=1, FPID=mã nhân viên |
| Ghi/xóa khuôn mặt | PUT `/ISAPI/Intelligent/FDLib/FDSetUp?format=json` | FPID/modelData hoặc multipart JPEG; deleteFP=true khi xóa |

ISAPI dùng các số ngón, không chuẩn hóa giải phẫu. Quy ước ứng dụng: 1–5 cái/trỏ/giữa/áp út/út tay trái, 6–10 tương ứng tay phải; cùng số được dùng cho capture và ghi. Không đổi quy ước với dữ liệu đã tồn tại. Hiện một đầu đọc `cardReaderNo=1`; máy nhiều đầu đọc cần xác nhận bổ sung trước khi hỗ trợ.

Khả năng tương thích mẫu được giới hạn bảo thủ theo model/firmware giống nhau. Chưa chứng minh mẫu tương thích giữa model/firmware khác nhau. Đường JPEG sử dụng NET_ECMS_HTTPConfig trên cùng phiên ISUP, cấu trúc native đối chiếu HCISUPCMS.h trong SDK đi kèm; **chưa xác nhận trên camera thật**. URL ảnh trả từ máy chỉ lấy phần `/ISAPI/...` qua phiên ISUP đang xác thực, không tải host bất kỳ bằng HTTP bên ngoài.

Tài liệu đối chiếu: [Hikvision face protocol](https://open.hikvision.com/hardware/v2/08%E5%8D%8F%E8%AE%AE%E9%80%8F%E4%BC%A0/%E4%BA%BA%E8%84%B8%E7%9B%B8%E5%85%B3%E5%8A%9F%E8%83%BD.html); [ISAPI Developer Guide, luồng CaptureFaceData/Progress](https://www.scribd.com/document/803158462/Face-Recognition-Dev-Guide-Clean). Tài liệu không thay thế kiểm firmware thiết bị.

## Kiểm tra đã làm và giới hạn nghiệm thu

- Release Web/Worker build: 0 lỗi/0 cảnh báo.
- 27 kiểm tra an toàn chẩn đoán ISUP và 55 kiểm tra workflow sản phẩm bằng transport tổng hợp + EF InMemory, không SQL/SDK/thiết bị; gồm máy kết nối lại vẫn được chọn để probe nhưng chưa cho thu khi capabilities hết hiệu lực.
- 32 kiểm tra Edge dùng Razor/MVC/service thật với transport tổng hợp: desktop/390/768, SVG/bàn phím, đăng ký liên tiếp/đăng ký lại, consent, AJAX/tab, CSRF, tự đồng bộ online/offline, khuôn mặt và xóa toàn bộ.
- Thêm 4 kiểm tra trình duyệt cho lỗi chọn máy: chọn được máy online chưa kiểm tra, chưa cho thu khi chưa xác nhận capability, probe mở khóa máy hỗ trợ, giữ khóa máy offline. Dùng RAM tổng hợp, không thu mẫu thật.
- Hồi quy offline: Authorization V2 427 kiểm tra, ISUP History 16, Attendance 144. Không thực thi dữ liệu nghiệp vụ HRM_DB.
- Phép kiểm phần cứng **trước đợt quản lý này**: MCCTEST CaptureFingerPrint thành công 512 byte, chất lượng 88/100; timeout và hủy cục bộ đã kiểm. Không lưu mẫu đó.
- **Luồng mới đã kiểm thật MCCTEST**: người dùng thu/lưu vị trí2 (512 byte, chất lượng82/100) và vị trí4 (512 byte, chất lượng86/100), sau đó thêm vị trí7 và9; Save=Completed sau khi đọc lại đúng mẫu/mã/vị trí. Đã kiểm thật probe và truy vấn nhân viên đã tồn tại. Sau lưu tự tạo yêu cầu cho12 máy. Tác vụ nền đã xử lý các yêu cầu nhưng11 máy đích chưa được xác nhận: khác model/firmware so với nguồn và một số yêu cầu gặp tranh chấp RowVersion.
- Đã sửa tranh chấp giữa liveness năm giây và lệnh thiết bị: không cập nhật capabilities của máy đang giữ command gate, giữ token RowVersion khi chép kết quả probe và bắt conflict tại từng vòng nền để vòng sau đọc lại. Không để lỗi tác vụ nền chặn các yêu cầu tự đồng bộ tiếp theo. Không tự thử lại một lệnh ghi có kết quả chưa rõ.
- MCCTEST là DS-K1T804AMF/V1.4.21; các DS-K1T804AMF còn lại V1.4.1/V1.4.0; hai SH-K1T9804BMF và máy camera khác model. Hiện chưa phê chuẩn tương thích mẫu giữa các phiên bản này; không tự gỡ kiểm tra firmware chỉ vì chúng đều nhận lệnh thu thành công. Cần kiểm thử một máy đích và xác nhận nhận dạng thực tế trước khi coi mẫu dùng chung tương thích.
- **Chưa nghiệm thu thiết bị thật**: tạo người dùng mới, chấm công bằng mẫu mới, đăng ký lại/xóa, tự đồng bộ thành công toàn bộ máy tương thích, mất kết nối và hủy có xác nhận từ thiết bị; toàn bộ khuôn mặt/JPEG chưa kiểm trên camera thật. Đã quan sát SDK8 (NETWORK_SEND_ERROR theo HCISUPPublic.h) và MCCTEST kết nối lại; không tự coi lỗi mạng là đã hủy cảm biến. Kết quả RAM không thay thế các bước này.

Preview tại `http://localhost:5084` chỉ là fixture RAM có banner mô phỏng; không dùng làm chức năng chính thức hoặc minh chứng thao tác MCCTEST. Fixture không đọc connection string, SDK hoặc HRM_DB.

## Vận hành phiên thử hiện tại

1. Đã nhận xác nhận và áp migration đã rà soát vào HRM_DB ngày 07/12/2026; kiểm lại không còn pending. Không chạy lại migration, không tạo database khác, không seed, không chạy công cụ activation/backfill cũ.
2. Bản mới nhất đang dùng đầu ra `artifacts/biometric-management-live`. Web7191 được chạy bằng `tools/Start-BiometricTrial.ps1 -Kind Web -WebPort 7191 -WebScheme https -ArtifactsRoot artifacts/biometric-management-live`. Không dùng thư mục đang chạy để build đè; build riêng rồi chỉ chuyển đúng tiến trình đã xác minh.
3. Worker7660 được chạy bằng `tools/Run-BiometricSharedWorker.ps1 -Mode Biometrics`; launcher giữ nguyên môi trường/cấu hình gốc được bảo vệ cục bộ và bật đầy đủ nhận chấm công/lịch sử. Không chạy launcher khi cổng7660/7661 còn bị chiếm. Chuyển tiến trình chỉ sau khi kiểm đúng PID/đường dẫn và không có thao tác thu/ghi đang chạy; giữ nguyên các khóa StopUnconfirmed. Người dùng đã cho phép thay Worker dùng7660, không cần đổi cấu hình thiết bị đang dùng7660. Không đổi router hoặc website7190.
4. Đăng nhập bằng quyền hợp lệ, mở nhân viên thử đã chọn, probe máy, chọn một vị trí chưa dùng, đứng cạnh máy, kích hoạt thu, lưu/xác nhận và kiểm đọc lại. Kiểm chấm công trên máy bằng đúng ngón mới; đối chiếu sự kiện thực tế, không suy từ trạng thái ghi mẫu.
5. Kiểm lại đăng ký lại/xóa chỉ các mẫu tạo trong đợt thử; timeout/hủy/mất kết nối; khuôn mặt trên camera đã xác nhận đúng ID. Việc tự đồng bộ tất cả máy đã được người dùng yêu cầu; hiện các cặp khác model/firmware vẫn chờ xác nhận tương thích. Không tự bỏ điều kiện tương thích hoặc tự ghi đè mẫu khác.
6. Nếu Worker mới thất bại, dừng đúng tiến trình mới rồi dùng `tools/Run-BiometricSharedWorker.ps1 -Mode Restore` để chạy bản gốc đã sao lưu theo yêu cầu ban đầu. Kiểm lại online/chấm công/lịch sử; không áp Down migration hoặc xóa audit để hoàn tác build. Không merge/publish website Production khi chưa được yêu cầu riêng.

Các launcher chỉ khởi chạy bản thử, không tự migrate, không dừng dịch vụ sẵn có và không ghi bí mật vào Git. Đầu ra test/log/ảnh ở `artifacts/` được bỏ qua bởi Git.
# Thẻ chấm công và mã hồ sơ nhập từ thiết bị — 08/12/2026

- Sửa trường hợp lưu mẫu thành công nhưng đặt tay thất bại: sự kiện thật MCCTEST của ID 9 và 141 có MajorType `0x5`, MinorType `0x06` (chưa gán quyền, theo [bảng sự kiện chính thức Hikvision](https://open.hikvision.com/hardware/structures/NET_DVR_ID_CARD_INFO_ALARM.html)). Máy đã nhận diện được ID; hồ sơ mới thiếu doorRight và có lịch đầu đọc 1 rỗng, trong khi hồ sơ Hoàng có `1`/plan `1`.
- Tạo người dùng mới kèm quyền xác thực chuẩn đầu đọc 1/plan 1; kiểm tra đọc lại quyền sau tạo. Không đổi quyền của người dùng đang có trong luồng tạo. Sửa riêng hồ sơ cũ qua ý định ActivateAttendanceAccess trên SyncUser, giữ trong ResultJson, CSRF/quyền/phạm vi hiện có và audit ActivateRequested/ActivateConfirmed; không cho Capture ngầm gửi ý định này hoặc đổi ý định khi phát lại cùng request ID.
- Thao tác sửa chỉ áp dụng ID đã xác minh, nhân viên hoạt động, userType normal, chưa có doorRight và lịch đầu đọc 1 rỗng/chuẩn; dừng với lịch/quyền khác. Giữ nguyên các lịch đầu đọc khác, loại người dùng, hiệu lực, mật khẩu và quyền quản trị. Sau ghi đọc lại doorRight và RightPlan, đối chiếu các cấu hình còn lại.
- Đã sửa thực tế MCCTEST/22 cho Trang/1039/141 và Long/1021/9: SyncUser Completed, quyền và lịch đã được đọc lại xác nhận, có audit; không thu/ghi lại vân tay. Build và 183 kiểm tra biometric/identity/import/card, 427 kiểm tra Authorization V2 đạt. Đã yêu cầu người dùng đặt tay thử lại; chưa ghi nhận xác nhận nhận dạng trực tiếp sau sửa tại thời điểm cập nhật ghi chú này. Không sửa hoặc xóa lịch sử chấm công.

- Bổ sung ô đếm Thẻ ở đầu hồ sơ, cùng hàng Vân tay/Khuôn mặt/Thiết bị; tải từ Profile và cập nhật sau thêm/xóa/lấy từ máy. Màn hình nhỏ chia thành hai cột. Đã kiểm lại 14 kiểm tra trình duyệt thẻ và 19 kiểm tra nhập từ máy.
- Kiểm thật tên có dấu: SyncUser cho NV000021/MCCTEST/ID 141 đã Completed, đọc lại chính xác `Phạm Thị Thu Trang`; RenameConfirmed được audit. So sánh các trường loại người dùng, hiệu lực, quyền và cấu hình xác thực trước/sau cập nhật không phát hiện thay đổi. Hai mẫu ngón 6 và 7 sau đổi tên được kiểm lại bằng Sync/readback mà không ghi mẫu mới. Đã build, 180 kiểm tra biometric/identity/import/card và 427 kiểm tra Authorization V2 đạt; không cần migration cho thay đổi tên/đếm thẻ.

- Chỉnh giao diện Thẻ: chia nhóm thêm thẻ/chọn máy, hiển thị badge và nguyên nhân riêng từng máy, thu gọn nhật ký, chuyển bảng thành từng thẻ trên màn hình nhỏ; ẩn các nút đồng bộ vân tay/khuôn mặt khi đang ở tab Thẻ. Đã xem ảnh desktop/390px và chạy lại 14 kiểm tra trình duyệt thẻ, 177 kiểm tra service/Worker, 427 kiểm tra Authorization V2.
- Sửa tạo nhân viên chưa có trên máy: UserInfo/Record bổ sung Valid với thời hạn không bật, mốc ngày hợp lệ; chỉ áp dụng khi đã xác nhận ID chưa tồn tại, không thay quyền/tên/hạn của người đã có. Định dạng Valid theo [tài liệu ISAPI UserInfo/Record của Hikvision](https://open.hikvision.com/hardware/v2/08%E5%8D%8F%E8%AE%AE%E9%80%8F%E4%BC%A0/%E6%98%8E%E7%9C%B8%E9%97%A8%E7%A6%81.html). Lỗi lệnh ghi kèm endpoint, mã trạng thái và subStatusCode trong danh sách an toàn; không ghi payload hoặc mẫu vào log.
- Kiểm thật sau sửa: Phạm Thị Thu Trang NV000021 (EmployeeID 1039), MCCTEST thiết bị 22, giữ ID đã cấp 141. SyncUser Completed/UserVerified; hai mẫu đã được người dùng thu trước đó tại vị trí 6 và 7 đều Sync Completed, đọc lại chính xác và Synced revision 1. Không thu lại, không đổi ID, không thử nghiệp vụ chấm công; nhận dạng trực tiếp khi đặt tay chưa được xác nhận trong phép kiểm này.

- Tab **Thẻ** nằm cạnh **Khuôn mặt** trong hồ sơ sinh trắc học: thêm/xóa thẻ, chọn máy để lấy thẻ hoặc đồng bộ sang máy, trạng thái và thử xóa lại theo từng máy. Các thao tác chạy AJAX, dùng quyền và phạm vi Biometrics hiện có cùng CSRF.
- Số thẻ là chuỗi tối đa 32 ký tự chữ/số, giữ số 0 ở đầu. SQL UNIQUE trên thẻ đang hoạt động ngăn gán trùng nhân viên; RowVersion cùng khóa thiết bị/nhân viên bảo vệ thao tác đồng thời. Số thẻ được che trong audit và với người chỉ có quyền xem.
- Worker dùng CardInfo/Search, CardInfo/Record (chỉ tạo mới, kiểm trùng bật) và xóa đúng CardNoList; kiểm tra chủ thẻ trước/sau. Không dùng SetUp/Modify, không sao chép quyền thẻ đặc biệt. Thẻ đã thuộc người khác được giữ nguyên; lỗi và mất kết nối không đổi ID đã cấp.
- Chỉ xóa các bản thẻ đã được hệ thống quản lý; máy offline giữ yêu cầu chờ. Chỉ đánh dấu xóa hồ sơ sau khi các bản quản lý đã được đối chiếu. Nhập từ máy không tự xóa thẻ khác, không tự khôi phục thẻ đã xóa và không tự đẩy sang máy khác.
- Migration `20261208035204_AddEmployeeAttendanceCards` đã áp lên HRM_DB: hai bảng thẻ và trạng thái thiết bị, cùng FK CardId nullable trên BiometricOperations. Không sửa/xóa dữ liệu nghiệp vụ cũ.
- Kiểm chứng phần thẻ: 24 kiểm tra service/Worker trên RAM, 14 kiểm tra trình duyệt; hồi quy 32 kiểm tra trình duyệt sinh trắc học và 427 kiểm tra Authorization V2 đều đạt. Đã đọc thật hồ sơ Nguyễn Như Hoàng từ máy VEC (thiết bị 12): Completed, 0 thẻ, không ghi thiết bị. Ghi/xóa và nhận dạng bằng thẻ thật còn cần nghiệm thu khi có thẻ đang sử dụng.
- Hồ sơ mới nhập từ máy sử dụng mã nghiệp vụ `NV` và số tăng dần tối thiểu 6 chữ số, giống thêm nhân viên thủ công. Khóa cấp mã dùng chung cho hai luồng. ID thật trên máy được giữ riêng trong AttendanceDeviceEmployeeMappings; việc thử lại nhận diện hồ sơ bằng thiết bị/ID, không phụ thuộc mã nhân viên.
- Đã sửa 13 hồ sơ nguồn thiết bị 9 từ `MCC9-*` sang `NV000128`–`NV000140` qua EF trong một transaction, giữ khóa nhân viên và cả 13 ánh xạ nguồn, có 13 audit `EmployeeCodeCorrection`. Sau sửa không còn mã MCC hoặc mã nhân viên trùng. Hai kiểm tra hồi quy mới xác nhận cấp mã NV 6 chữ số và nhập lại sau đổi mã không tạo trùng; 19 kiểm tra trình duyệt nhập từ máy đạt.
