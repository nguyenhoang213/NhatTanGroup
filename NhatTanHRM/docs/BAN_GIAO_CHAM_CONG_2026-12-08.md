# Bàn giao NhatTanHRM — máy chấm công, sinh trắc học và đồng bộ

> **Điểm tiếp tục mới nhất:** người dùng đã chuyển sang sửa lịch chi nhánh, khóa sửa công, giao diện người duyệt, lịch cá nhân và bản tin. Toàn bộ bàn giao đợt đó ở [BAN_GIAO_CHUC_NANG_2026-12-08.md](BAN_GIAO_CHUC_NANG_2026-12-08.md). Mã sinh trắc trước đó đã được đẩy lên main và tạo nhánh mới; các PID/trạng thái “chưa push” bên dưới là lịch sử, không dùng làm trạng thái hiện tại. Không tự tiếp tục thao tác máy hoặc đổi SDK/backup từ các yêu cầu cũ.

### Sửa serial đầy đủ/rút gọn và hoàn tất thay Hà Ngọc Ánh ID15

- Sau khi dùng chức năng thay người, người dùng gặp hai lỗi serial tại Nhà Hàng9 và Phương Đông16. Server lưu serial ngắn **K73470958 / GR5652825**, trong khi CMS hoặc deviceInfo có thể trả chuỗi factory đầy đủ. Guard cũ chỉ so một chiều và yêu cầu CMS full serial bằng nguyên chuỗi server.
- Thêm `DeviceSerialIdentity`: chỉ nhận serial đầy đủ hoặc factory ID **đúng9 ký tự**, bỏ padding/case; đối chiếu cả serial server, phiên ISUP/shortSerial và serial đọc qua ISAPI. Không chấp nhận suffix8, giá trị rỗng, serial phiên khác hoặc hai serial đầy đủ mâu thuẫn dù cùng suffix9. Session/generation, serial và đúng tên cũ vẫn được kiểm trước UserInfo/Delete. Thông báo lỗi mới ghi metadata serial tối đa64 ký tự/trường, không có dữ liệu sinh trắc.
- **321 kiểm tra biometric qua**, trong đó12 kiểm tra serial mới. Build Worker và tests0 lỗi/cảnh báo, JS syntax/diff qua. Worker hiện **PID47252**, root **artifacts/face-url-transfer**, launcher4364. Không restart Web trong lượt sửa này.
- Chỉ tiếp tục hai yêu cầu **người dùng đã xác nhận trên giao diện**, cùng actor/device/employee/ID/oldName/newName/revision; cả hai trước đó Failed ở guard serial, checkpoint DeleteRequested chưa xóa. Công cụ `retry-confirmed-replacement-serial` không áp dụng cho yêu cầu khác trạng thái hoặc đã đổi mẫu/ID. **Không chạy lại tùy tiện** vì cần đối chiếu đúng yêu cầu đang xử lý.
- **Nhà Hàng9: 87de1e72-3475-4d85-8375-5e02e82bed33 Completed; Phương Đông16: 630d9872-0adb-4000-9073-2f2baefc9ea3 Completed.** Đã xóa hồ sơ cũ Nguyen Xuan Hung, tạo **Hà Ngọc Ánh / Employee1020 / NV000004 / ID15**, đọc lại xác minh. Các máy khác do người dùng đã thực hiện trước đó; SQL cuối xác nhận **12/12 binding ID15 UserVerified**, không còn xung đột hồ sơ này. Server không có mẫu của Hà Ngọc Ánh nên chỉ xác minh hồ sơ, chưa có mẫu mới để gửi; cần đăng ký sau đó.
- UI đã sửa thử lại sau lỗi cuối: bỏ cache yêu cầu Failed/Partial và đọc lại preview để xác nhận mới. Mất phản hồi mạng vẫn giữ nguyên request ID, tránh gửi xóa hai lần. Đây là thay JS, không yêu cầu đổi schema/grants.

### Cập nhật giao diện tiếp: nút thay nhân viên ở chân hộp thoại

- Người dùng đã tự chạy lại Web bằng Debug/F5; kiểm port7191 thấy Debug PID17816, sau đó42140. API Profile thật của Employee1020 trả `canReplaceDeviceUser=true`, nên blocker “Web chưa nạp” ở mục lịch sử dưới đã được người dùng xử lý; không phải agent vượt chặn restart.
- Người dùng tiếp tục không tìm thấy nút vì lựa chọn thay người nằm trong select trên đầu bảng và hộp thoại đang cuộn xuống. Đã thêm nút **“Thay nhân viên trên máy”** ngay cạnh **“Bắt đầu đồng bộ”**, hiện theo quyền `canReplaceDeviceUser`. Nút giữ đúng những máy đang được chọn, chuyển sang chế độ thay toàn bộ hồ sơ rồi đọc/hiện bảng xác nhận, không tự xóa trước khi duyệt. Nút bị khóa trong lúc đang đồng bộ. Chỉ đổi JS, cần Ctrl+F5 và mở lại hộp thoại.
- Bộ browser fixture đã qua **9 checks**, có kiểm nút trực tiếp, hủy không gửi xóa, bỏ chọn máy, request idempotent và mobile; JS syntax/diff qua. Fixture chặn mọi native mutation; chưa có lần thay người thật từ lượt sửa này. Lần kiểm lại sau đó bị timeout đăng nhập vì Web7191 chưa phản hồi; không suy đoán đã smoke được nút trên phiên thật sau lần timeout. `check_user_replacement_ui.py --live-button` có sẵn để kiểm đọc trên phiên thật khi Web ổn định.

## Sửa nghĩa “ghi đè” thành thay người trên máy — mã đã xong, Web chưa nạp

- Người dùng xác nhận **hai người khác nhau** và yêu cầu thay toàn bộ nhân viên tại ID máy, gồm xóa vân tay/khuôn mặt cũ. Trường hợp đang xem: **Trần Thị Hảo / NV000047 / Employee1065 / ID22**; nhiều máy đang có **Pham Hong Thai**. Hảo hiện **không có mẫu vân tay hoặc khuôn mặt trên server**; đã nói rõ sau thay chỉ tạo hồ sơ mới và cần đăng ký mẫu, người dùng trả lời “ok”. **Chưa thực hiện lệnh xóa người thật trong lượt sửa chức năng này.**
- Thêm lựa chọn **“Thay nhân viên và toàn bộ sinh trắc học”**. Đây là thao tác riêng, không biến consent ghi đè một mẫu thành quyền xóa hồ sơ. Ghi đè mẫu được ẩn khi chỉ đồng bộ thông tin. Luồng mới đọc người đang giữ ID từng máy, hiển thị bảng tên cũ → tên mới, ID, số mẫu server và số không tương thích; cho bỏ chọn từng máy. Cần đánh dấu xác nhận xóa hồ sơ cùng toàn bộ vân tay/khuôn mặt/thẻ cũ trước khi gửi lệnh. Server giữ nguyên nhân viên và mẫu trung tâm.
- API mới `InspectReplacement` POST, `ReplacementPreview` GET, `ReplaceDeviceUser` POST; đã khai báo trong **registry Authorization V2 hiện có**, policy Delete và kiểm thêm Sync/Register theo nhân viên/máy. CSRF, actor ownership, preview5 phút, request idempotent và revision của toàn bộ mẫu được giữ. Preview chỉ trả metadata, không có template. `Profile.canReplaceDeviceUser` ngăn Web cũ hiển thị tính năng chưa có API.
- Worker đọc lại đúng tên cũ/serial trước xóa, xóa cả UserInfo và xác nhận không còn, rồi tạo hồ sơ người mới và ghi/đọc lại tất cả mẫu server tương thích. Mẫu không tương thích báo Partial. Ghi checkpoint OldAbsent trước khi tạo người mới; retry sau mất phản hồi không xóa lần hai. Tạo hàng sync trước native để một lệnh xóa trung tâm đồng thời không bỏ sót đích; kiểm RowVersion/revision trước ghi. Các xác nhận thẻ cũ được chuyển Pending sau whole-profile delete, không báo Synced giả. Không tự xóa/cập nhật hồ sơ người cũ trong HRM_DB.
- `BiometricDeviceTransport.Replacement.cs` chỉ cho xóa khi session+generation+serial khớp và tên tại ID chưa đổi; hồ sơ có localUIRight quản trị bị chặn để đối chiếu. Không bỏ guard riêng MCCTEST. Lịch sử ownership reset ở plan được ingestion đọc để không gán lượt cũ của người khác cho người mới qua global fallback.
- **Build Release0 lỗi/cảnh báo; 309 biometric, 427 Authorization V2, 8 browser checks qua**, JS syntax và git diff --check qua. Test whole-user delete chỉ trên RAM/synthetic transport. Browser `check_user_replacement_ui.py` intercept tất cả lệnh mới, không gửi native deletion; ảnh review/kết quả ở `artifacts/face-url-readback/replacement-ui/`. Bộ kiểm có chặn thiếu consent/Delete, đổi mẫu server, đổi người giữ ID sau xác nhận, bảo toàn mẫu trung tâm, mất phản hồi và phục hồi sau đã xóa.
- Bản mới build tại **artifacts/face-url-readback**. Worker mới đã khởi động bằng launcher **PID15420** (PID Worker thực tế cần đọc port7660); Web vẫn **PID11928**, binary cũ `artifacts/biometric-overwrite-ui/bin/NhatTanHRM/release/NhatTanHRM.exe`, HTTPS7191.
- Người dùng đã trả lời **“Cho phép khởi động lại web7191”**. Lệnh kiểm đúng PID/path/listener rồi Stop-Process11928 và Start-Process bản mới **lại bị automatic approval review từ chối “blocked by policy”**, không có lý do chi tiết, không chạy. Đã thông báo cho người dùng. **Không thử script, shell khác, cổng khác hoặc cách vòng qua chặn.** Chỉ còn bước Web được người vận hành nạp lại và smoke API/UI thật; không tuyên bố tính năng mới đã hoạt động trên Web7191.
- Khi Web được nạp: chọn chế độ thay nhân viên, chọn máy → đọc bảng đối chiếu → xác nhận xóa dữ liệu cũ. Không tự chạy thay ID22 trên các máy chỉ vì các fixture đã qua. Không sửa migration, seed, grant hoặc push các sửa hiện tại.

---

## Cập nhật cuối 08/12, khoảng 18:15 — đọc trước các mốc lịch sử

- **Nguyễn Thị Nguyệt (1085/NV000067): ID chung 206 theo Đông Trù**, đã UserVerified trên 11 máy thật. Red River đã chuyển 23 → 206, giữ khoảng lịch sử cũ. Sau yêu cầu bỏ mẫu/ID cũ trên máy test, đã bỏ liên kết server 23 ngay và thực hiện xóa native khi máy online. Operation **1b8aea50-e082-45ba-832d-25a451d7b125 Completed**, đọc lại xác nhận ID23 không còn trên MCCTEST; binding test206 Reserved, chưa nhận là mẫu/hồ sơ mới đã được xác minh. Không xóa ID23 thuộc người khác trên máy thật. Lịch sử test23 lưu trong plan, bao gồm khoảng trước khi bỏ liên kết offline; mã đã bỏ không fallback sang nhân viên khác.
- **Đã xóa đủ 8 hồ sơ** theo yêu cầu: NV000122/123/124/128/130/131/133/135. Năm mẫu FaceModel quản lý trên Nhà Hàng đã xóa và đọc lại trước khi xóa hồ sơ. Các phụ thuộc biometric cũ được lưu metadata vào audit rồi xử lý FK để MVC Employee/Delete thực hiện xóa, giữ AuditLogs và BiometricAudits. Không khẳng định đã xóa mọi hồ sơ người dùng native của 8 người trên tất cả máy. Chi tiết công cụ `RequestedEmployeeDeletion.cs`, `delete_requested_employees.py`.
- **Đã sửa nhận chấm công 5 ID:** 165 → Nguyễn Văn Quang, 204 → Vũ Thị Tuyết/1086, 205 → Nguyễn Thị Chiều/1111, 206 → Nguyễn Thị Nguyệt/1085, 143 → Nguyen Yen Nhi/1155. Người dùng xác nhận tạo mới Nguyễn Văn Quang, không phải Hoàng Văn Quang/NV000118. Đã tạo **1161/NV000143**, chi nhánh Nhà Hàng (Branch6), ID165 UserVerified trên 11 máy thật. Không tạo tài khoản hoặc đoán ngày vào làm. Tổng hồ sơ hiện **135**.
- Nguyên nhân 4 ID đã có hồ sơ không nhận lịch sử: global mapping và binding mới có EffectiveFrom vào chiều 08/12, sau giờ các lượt chấm công. Công cụ **`repair-requested-attendance-ids`** chỉ sửa 5 ID nêu rõ, nguồn tương ứng Nhà Hàng9/Đông Trù13/Phương Đông16, từ **01/11/2026 giờ Việt Nam** theo mốc ánh xạ trước. Đã gán **76 lượt**: 165=1, 204=10, 205=10, 206=2, 143=53; mỗi lượt có AttendanceEventResolution, có audit sửa hiệu lực, giữ payload/giờ/sự kiện gốc. Kiểm SQL sau sửa: **0 lượt chưa gán của 5 ID từ 01/11**. ID143 còn 27 lượt trước tháng11, giữ nguyên. Không chạy công cụ backfill lịch sử cũ.
- **Tự phân phối sau khi lấy mẫu từ máy về server:** mỗi slot Pull đã Imported hoặc Unchanged tạo marker AutoSyncSample riêng, rồi Sync sang các máy khác; nguồn chỉ đọc và giữ Synced. Lệnh gắn revision, AutoDispatch, chờ offline; không chuyển xác nhận ghi đè trung tâm thành quyền ghi đè mẫu khác trên máy đích. CardRead cũng lưu danh sách và lập CardSync trong cùng transaction, bỏ máy nguồn, kiểm chủ thẻ đích. Không thay đổi lược đồ.
- Kiểm thật Pull Hoàng1014/slot1 từ Red River11, operation **61b57d91-795b-4a46-9cd1-2f94a432d365 Completed** (mẫu trùng, không tạo revision mới), tự tạo đủ **11 child** sang các máy khác. Các máy có mẫu khác vẫn yêu cầu xác nhận; Nhà Hàng còn lỗi đọc fingerprint, không báo thành công giả. Thẻ được kiểm bằng fixture RAM, không tạo thẻ thử trong HRM_DB.
- **Đồng bộ đã chạy đủ 11 batch máy thật**, mỗi batch chụp 134 nhân viên +113 vân tay +72 khuôn mặt trước khi tạo Quang. Kết quả parent giữ nguyên lịch sử: **2420 Completed, 720 SkippedIncompatible, 369 mục vấn đề trên3509 mục**. Sau đó chạy lại đúng12 lỗi concurrency, **12/12 Completed**; không ghi đè kết quả batch cũ. Quang tạo sau snapshot, đã SyncUser riêng **11/11 Completed**. Checkpoint và status theo dòng ở `artifacts/face-url-transfer/all-current-employees-sync.json`.
- **Chưa đồng bộ sạch toàn hệ thống:** một số ID máy thật có tên khác hồ sơ (ví dụ ID15=Nguyen Xuan Hung, ID21=Tran Xuan Chinh, ID22=Pham Hong Thai, ID27=Le Hoang Anh); không tự xóa/đổi chủ. Các mẫu khác trên đích cần xác nhận riêng trên giao diện. Nhà Hàng còn **107 lỗi FingerPrintUpload status6/badJsonContent** trong batch, chưa sửa protocol đọc này; một số ảnh JPEG chỉ xác minh được bản ghi/model chứ chưa đối chiếu ảnh. Không coi SkippedIncompatible hoặc VerificationRequired là thành công. Thử lại chung không được tự cấp quyền ghi đè.
- Đã sửa race hàng đợi: Sweep **SaveChanges trước khi publish lệnh**, tránh RowVersion bị command mới đua với lịch NextAttemptAt. Giữ bundle mẫu mã hóa của ChangeUserId khi recover; đổi ID có vân tay phải đọc đủ slot/thẻ, lưu bundle mã hóa, xác minh đích trước khi bỏ nguồn. Nếu native báo mẫu đã có đúng ở ID nguồn, chỉ chuyển riêng slot đã đối chiếu; lỗi đích thì khôi phục slot cũ. Không bỏ kiểm tra trùng vân tay của thiết bị.
- Bản hiện chạy: **Worker PID416**, `artifacts/face-url-transfer/bin/NhatTanHRM.ISUP.Worker/release/`, CMS7660/alarm7661/ảnh7662; log `worker-lan.stdout.log`/`.stderr.log` cùng root. Web11928 vẫn là bản trước tại localhost7191; không thử vượt hành động restart Web đã bị review chặn. Source mới trong Worker đã phục vụ tự phân phối, cleanup và nhận chấm công. Các thao tác xác minh ID đều qua secured API/actor thật, không có mẫu thử trong HRM_DB.
- **296 kiểm tra biometric qua**, build0 lỗi/cảnh báo, `PendingModelChanges=False`, `git diff --check` qua. Những sửa sau commit36c76e2 vẫn **chưa commit/push**. Không tự push hoặc publish Production.

---

> **Kết quả tiếp tục ngày 08/12:** nút bulk đã chạy trên localhost7191; **140/140 hồ sơ và 10/10 mẫu tương thích được xác nhận trên MCCTEST**. Ba mẫu khác đã lấy từ MCCTEST thay server theo xác nhận người dùng. Xem **cuối mục 11** cho kết quả cuối; các trạng thái chờ ở trước đó là diễn biến lịch sử.

Cập nhật ngày **08/12/2026, 12:13 giờ Việt Nam** (05:13 UTC). Lượt đồng bộ MCCTEST đã xử lý hết hàng đợi của lượt đầu; vẫn còn các hồ sơ lỗi và mẫu cần đối chiếu, chưa đẩy sang toàn bộ các máy khác.

## 1. Mục tiêu và chỉ đạo mới nhất

- Người dùng yêu cầu đẩy toàn bộ nhân viên từ server xuống **MCCTEST trước**, sau đó mới tới các máy còn lại; bao gồm thông tin nhân viên, vân tay, khuôn mặt và thẻ đã lưu.
- Người dùng tiếp tục yêu cầu đưa thao tác đồng bộ hàng loạt thành **nút bấm trên giao diện**.
- Máy Test phát tiếng “tít” khi mất EHome. Kết nối đang được xử lý, **chưa được coi là đã ổn định hoàn toàn**.
- Yêu cầu cuối cùng trong lượt này: ghi các việc đã làm và còn dở vào file bàn giao. Chưa triển khai phần nút đồng bộ mới lên Web.

## 2. Nguyên tắc phải giữ

- Đọc `AGENTS.md`, `docs/DEVELOPMENT_WORKFLOW.md`, `docs/SOFTWARE_RELEASE_RUNBOOK.md`.
- Chỉ dùng **HRM_DB**; không tạo database thử, không seed, không sao lưu tự ý, không sửa migration đã áp.
- Không publish, không push Git. Kho mã đang có nhiều thay đổi chưa commit, gồm công việc từ trước lượt hiện tại; không reset/clean/xóa các thay đổi này.
- Giữ Authorization V2, quyền theo phạm vi, ownership, CSRF, RowVersion, audit.
- Không đổi ID đã cấp khi đồng bộ lỗi, không ghi đè người khác, không bỏ kiểm tra trùng ID hoặc ép ghi mẫu khác trên máy.
- Không in connection string, mật khẩu, khóa ISUP, dữ liệu mẫu hoặc ciphertext ra log/bàn giao.
- Không kiểm thử fixture có ghi HRM_DB. Các fixture kiểm thử dùng EF InMemory và dữ liệu tổng hợp.
- Người dùng đã yêu cầu làm và thử chức năng sinh trắc học qua ISUP Worker trong phiên này, bao gồm sửa Worker phục vụ luồng đó. Đây là ngoại lệ theo chỉ đạo trực tiếp của người dùng đối với quy tắc mặc định không sửa Worker trong AGENTS. Không mở rộng sang cấu hình hoặc dữ liệu không liên quan.
- Trước đây người dùng loại trừ kiểm thử nghiệp vụ chấm công. Việc đọc log sự kiện gần đây chỉ phục vụ chẩn đoán nhận dạng; chưa thay luồng tính/chốt công và không được tự xóa lịch sử.

## 3. Những phần đã hoàn thành và đã chạy thật

### 3.1. Đồng bộ từ máy lên server

- Có nút **Đồng bộ từ máy** trên trang thiết bị và hồ sơ sinh trắc học; trang `/EmployeeBiometrics/Import`.
- Đọc danh sách người dùng trên máy, xem trước/đối chiếu rồi mới nhập hoặc tạo hồ sơ được xác nhận.
- Lấy vân tay và khuôn mặt đã lưu trên máy; mã hóa mẫu khi lưu trung tâm, giữ nguồn và revision, không tự đẩy sang máy khác.
- Dùng ánh xạ theo thiết bị; không cấp ID mới khi đang lấy dữ liệu từ máy. Tên có/không dấu và alias đã được xác nhận được xử lý trong phạm vi đúng nhân viên/ID.
- Lấy dữ liệu không có trên máy không xóa dữ liệu trung tâm. Có kiểm soát revision/tombstone, thay mẫu có xác nhận.
- Các tệp chính: `EmployeeBiometricService.Import.cs`, `BiometricCommandProcessor.Import.cs`, `BiometricDeviceTransport.Import.cs`, `BiometricImportIdentity.cs`, `BiometricImportContracts.cs`, `biometric-import.js`.

### 3.2. Mã nhân viên và nhập lại không trùng

- Hồ sơ mới từ máy dùng mã `NV` tăng dần **6 chữ số**, thống nhất với thêm nhân viên thủ công.
- Có `EmployeeCodeAllocationLock` dùng chung để giữ khóa cấp mã tới khi lưu xong.
- Nhận diện thao tác nhập lại bằng liên kết thiết bị/ID, không phụ thuộc mã nhân viên.
- Đã đổi 13 hồ sơ `MCC9-*` thành **NV000128–NV000140** bằng EF trong một transaction, có audit `EmployeeCodeCorrection`.
- Giữ EmployeeID và cả 13 ánh xạ nguồn; sau sửa không còn mã MCC hoặc mã nhân viên trùng tại lúc kiểm tra.
- Tổng nhân viên hiện tại: **140, tất cả đang hoạt động**.

### 3.3. Thẻ chấm công

- Có tab **Thẻ** cạnh Khuôn mặt: thêm/xóa số thẻ, lấy từ máy, đồng bộ sang máy, trạng thái và thử xóa lại theo thiết bị.
- Số thẻ là chuỗi, giữ số 0 ở đầu. Có UNIQUE cho số thẻ đang hoạt động, kiểm chủ sở hữu, RowVersion và khóa khi thao tác.
- Native dùng CardInfo/Search, Record chỉ tạo mới, Delete đúng CardNoList. Không dùng upsert để chuyển chủ thẻ; không xóa thẻ đã thuộc người khác.
- Xóa trung tâm sau khi các bản đã quản lý được đối chiếu; máy offline tiếp tục chờ. Không tự khôi phục thẻ đã xóa qua lần đọc sau.
- Đã sửa giao diện desktop/mobile: khối thêm thẻ và chọn máy, badge trạng thái, nhật ký thu gọn, hiển thị từng thẻ trên điện thoại, ẩn các nút vân tay/khuôn mặt khi mở tab Thẻ.
- Có ô **đếm số thẻ** cùng hàng với Vân tay/Khuôn mặt/Thiết bị; cập nhật từ Profile và sau thao tác thẻ.
- Hiện server có **0 thẻ đang hoạt động**. Chưa nghiệm thu quẹt thẻ thật; tạo/xóa/xung đột được kiểm trên RAM, đọc thật hồ sơ Hoàng từ máy VEC trả 0 thẻ.
- Các tệp chính: `EmployeeAttendanceCard.cs`, `AttendanceCardContracts.cs`, `EmployeeBiometricService.Cards.cs`, `BiometricCommandProcessor.Cards.cs`, `BiometricDeviceTransport.Cards.cs`, `employee-cards.js`.

### 3.4. Tạo nhân viên mới trên máy, họ tên có dấu

- Sửa UserInfo/Record bổ sung Valid hợp lệ để MCCTEST chấp nhận tạo nhân viên chưa có trên máy.
- Tên gửi xuống máy chỉ có **họ tên có dấu**, không kèm mã NV. Giới hạn an toàn 32 byte UTF-8, không cắt dở ký tự.
- Vẫn nhận diện tên cũ có tiền tố mã và alias không dấu. Không ghép gần đúng hai tên khác nhau; người trùng tên/chung tên sau rút gọn cần xác minh ID.
- SyncUser có thể cập nhật riêng họ tên đã xác minh qua UserInfo/Modify, đối chiếu các cấu hình quyền trước/sau; có audit RenameRequested/RenameConfirmed.
- Đã thử thật: **Phạm Thị Thu Trang, EmployeeID 1039, NV000021, MCCTEST ID 141** lưu và đọc lại đúng tên có dấu. Hai mẫu vị trí 6, 7 còn nguyên sau đổi tên; kiểm bằng Sync/readback, NativeMutationStarted=false.

### 3.5. Lỗi có vân tay nhưng chấm thất bại

- Nhật ký thật của Long và Trang: MajorType `0x5`, MinorType `0x06` = chưa gán quyền sử dụng đầu đọc, dù máy đã nhận ra đúng ID.
- Hồ sơ Hoàng có doorRight `1`, RightPlan `1:1`; hồ sơ mới của Long/Trang thiếu doorRight và lịch đầu đọc 1 rỗng.
- Tạo người dùng mới hiện kèm quyền chuẩn đầu đọc 1/plan 1 và kiểm tra đọc lại quyền.
- Sửa riêng hồ sơ cũ bằng cờ `ActivateAttendanceAccess` trong SyncUser, lưu ý định trong ResultJson, có audit ActivateRequested/ActivateConfirmed. Không cho Capture gửi ngầm ý định này hoặc đổi ý định bằng cùng request ID.
- Native guard: đúng người, nhân viên hoạt động, userType normal, chưa có doorRight, lịch đầu đọc 1 rỗng/chuẩn; giữ cấu hình khác và lịch các đầu đọc khác, chặn lịch/quyền riêng khác.
- Đã sửa thật **Long (EmployeeID 1021, NV000008, ID 9)** và **Trang (1039, ID 141)** trên MCCTEST; người dùng đã phản hồi **“ok rồi”** sau khi thử chấm lại.
- Không xóa/thu lại vân tay để xử lý lỗi quyền.

### 3.6. Các thay đổi trước đó đang cùng nằm trong workspace

- Trang `/Attendance/Mappings` đã chuyển sang AJAX; giữ CSRF/phạm vi và phản hồi theo dòng.
- Có các thay đổi Nhân thân/ngày sinh không bắt buộc, giao diện chi nhánh, đường dẫn sinh trắc học, nhập nhân sự/chức vụ và ID từ Excel, cùng sửa các luồng hồ sơ liên quan.
- Không coi mọi diff là do phần nút đồng bộ mới. Đọc `docs/EMPLOYEE_BIOMETRICS.md` và lịch sử/tệp công cụ hiện có để phân biệt.

## 4. Database và kiểm thử đã xác nhận

- HRM_DB có **89 migration đã áp**; migration cuối `20261208035204_AddEmployeeAttendanceCards`.
- Các migration mới trong workspace đã áp:
  - `20261207155900_AddEmployeeRelativeBirthDate`.
  - `20261207163941_AddDeviceEmployeeIdentity`.
  - `20261208022033_AddBiometricImportMetadata`.
  - `20261208035204_AddEmployeeAttendanceCards`.
- Phần nút đồng bộ mới dùng ResultJson của BiometricOperations, **chưa thêm schema/migration mới**. Vẫn cần chạy kiểm tra pending model sau khi hoàn thiện.
- Bản `artifacts/recognition-final` đã build và đạt:
  - **183** kiểm tra biometric/identity/import/card trên dữ liệu tổng hợp.
  - **427** kiểm tra Authorization V2.
- Trước đó đã chạy **14** kiểm tra trình duyệt Thẻ, **19** kiểm tra nhập từ máy và **32** kiểm tra giao diện sinh trắc học; có ảnh desktop/mobile trong artifacts.
- Các kết quả trên **không bao gồm toàn bộ mã nút bulk vừa viết dở** hoặc kiểm thử đầy đủ thay đổi LAN mới nhất. Không được báo phần bulk đã hoàn tất chỉ dựa vào bộ kiểm tra cũ.

## 5. Trạng thái chạy hiện tại — phải kiểm lại PID trước mọi thao tác

| Thành phần | Giá trị tại lúc bàn giao |
|---|---|
| Web | `https://localhost:7191`, PID **26248** |
| Web binary | `artifacts/recognition-final/bin/NhatTanHRM/release/NhatTanHRM.exe` |
| Worker | CMS **7660**, Alarm **7661**, PID **11696** |
| Worker binary | `artifacts/bulk-sync-ui/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe` |
| Worker launcher | `tools/Run-BiometricSharedWorker.ps1 -Mode Biometrics -ArtifactsRoot artifacts/bulk-sync-ui -McctestLanAddress 192.168.1.100` |
| Worker log | `artifacts/bulk-sync-ui/worker-lan.stdout.log`, `.stderr.log` |
| Bộ giám sát bulk tạm thời | Đã kết thúc; PID cũ **26672**, command session **79995** đã exited |

- Không build đè lên output đang có tiến trình chạy. Dùng artifacts root mới cho lần build tiếp theo.
- Không kill tiến trình theo tên chung; xác minh ExecutablePath/port đúng tiến trình đang sở hữu.
- Trước khi restart Worker kiểm không có capture/lease hoặc thao tác native Running/Saving/Verifying. Không tự xác nhận cảm biến đã dừng thay người dùng.
- Launcher nhập bí mật/key ring hiện có ở trong bộ nhớ; không mở/in file bí mật ra output.

## 6. MCCTEST và EHome chập chờn — chưa xong

- DeviceId **22**, ISUP ID **MCCTEST**, model **DS-K1T804AMF**, firmware **V1.4.21**.
- IP máy do người dùng xác nhận: **192.168.1.198**.
- Máy tính: Wi-Fi **192.168.1.100**, Ethernet **192.168.1.4**, hai interface cùng subnet. Chưa sửa route, metric hoặc cấu hình mạng hệ điều hành.
- Từ máy tính đã ping `.198` thành công và đọc HTTP challenge được; mạng LAN không mất hoàn toàn.
- Cấu hình máy chủ ISUP người dùng báo: **nhattannhahang.cameraddns.net:7660**, DNS đã kiểm ra **117.4.247.175**.
- Người dùng **chưa xác nhận đã đổi cấu hình trên máy sang 192.168.1.100:7660**; lần trả lời gần nhất vẫn nói dùng DDNS.
- Đã thêm `IsupOptions.DeviceAdvertisedAddresses` và dùng địa chỉ theo thiết bị cho **DAS và Alarm**. Không đổi địa chỉ của các chi nhánh khác.
- Đã thêm tham số `-McctestLanAddress` trong launcher; Worker đang chạy với override MCCTEST = **192.168.1.100**.
- Log xác nhận đã trả `DAS 192.168.1.100:7660` và MCCTEST online lại. Tuy nhiên sau đó vẫn có các lần offline/SDK 8/10 trong đợt bulk. **Không kết luận đã chữa xong mất EHome.**
- Snapshot cuối: online lại **05:08:51 UTC**, offline trước đó **05:08:17 UTC**. Cần theo dõi thêm, xác nhận cấu hình trực tiếp LAN trên thiết bị và giữ thông tin callback/generation chính xác.
- Không bỏ guard offline/ownership, không đổi global AdvertisedAddress thành IP LAN vì sẽ ảnh hưởng các máy ở chi nhánh.

## 7. Đồng bộ thật 140 nhân viên xuống MCCTEST — hết lượt đầu, còn lỗi

### 7.1. Hàng đợi hiện có

- Đã gửi đủ **140 lệnh SyncUser**, chưa gửi sang toàn bộ 12 máy.
- File kế hoạch/checkpoint: `artifacts/bulk-sync/device-22-20261208-044833.json`.
- Công cụ tạm: `artifacts/hardware-acceptance/BulkDeviceSync.cs` và mode `bulk-device` trong Program.cs cùng thư mục.
- Công cụ gọi **EmployeeBiometricService/BiometricAccess/IPC Worker thật**, giữ audit và kiểm ID; không gọi SDK trực tiếp hoặc ghi mẫu thô qua SQL.
- ClientRequestId cố định trong file kế hoạch giúp tiếp tục mà không tạo lại thao tác. File chỉ chứa metadata/ID/trạng thái, không chứa mẫu.
- Bộ giám sát đã kết thúc sau khi quan sát xong hồ sơ và 10 mẫu tương thích. Không còn tiến trình bulk-device 22 tại lúc kiểm tra cuối.
- Resume cùng file chỉ quan sát lại các thao tác đã có; **không tự reset các dòng Failed/OverwriteConfirmationRequired thành Planned**. Thử lại cần xử lý đúng nguyên nhân và giữ reservation/ownership/consent.
- Không chạy hai bộ giám sát cùng một file checkpoint; luôn kiểm tra tiến trình trước khi resume.

Lệnh resume (chỉ khi bộ giám sát cũ không còn chạy):

```powershell
dotnet artifacts/recognition-final/bin/HardwareAcceptance/release/HardwareAcceptance.dll bulk-device 22 artifacts/bulk-sync/device-22-20261208-044833.json
```

### 7.2. Kết quả cuối lượt đầu, kiểm tra lúc 05:13:02 UTC

| Trạng thái hồ sơ | Số lượng |
|---|---:|
| Completed | 132 |
| Failed | 8 |
| Queued/Running/WaitingForDevice | 0 |
| Tổng | 140 |

- Mẫu vân tay tương thích: **7 Completed**, **3 OverwriteConfirmationRequired**; không có thao tác ghi đè tự động.
- Ba mẫu cần đối chiếu: Nguyễn Như Hoàng/1014/NV000001 vị trí **1**; Phạm Thị Thu Trang/1039/NV000021 vị trí **6 và 7**. Máy có mẫu khác tại các vị trí này; giữ nguyên và chỉ thay khi người dùng xác nhận rõ.
- Server có **111 mẫu vân tay**, **75 FaceModel**, **0 thẻ** đang hoạt động.
- MCCTEST chỉ có **10 mẫu vân tay cùng dòng DS-K1T804AMF** có thể đồng bộ theo guard hiện tại.
- **101 mẫu SH-K1T9804BMF** chưa xác nhận tương thích với MCCTEST; **75 khuôn mặt** không được MCCTEST hỗ trợ. Tổng **176 mục SkippedIncompatible**. Không được gỡ guard chỉ để báo “đã gửi toàn bộ”.
- Máy báo Online, IsupLastSeenAt **05:12:57 UTC** ở lần kiểm tra cuối. Tiếp tục theo dõi EHome, không suy ra đã ổn định lâu dài chỉ từ một lần online.

### 7.3. Tám hồ sơ lỗi cần đối chiếu/thử lại an toàn

| EmployeeID | Mã | Họ tên | Lỗi đã ghi |
|---:|---|---|---|
| 1078 | NV000060 | Lê Minh Hoàng | Tên/ID chưa xác định duy nhất hoặc đã thuộc nhân viên khác |
| 1101 | NV000083 | Lê Thị Tuyến | RowVersion/dữ liệu thay đổi đồng thời |
| 1106 | NV000088 | Lê Quang Đạo | SDK 8 |
| 1110 | NV000092 | Nguyễn Thị Hiếu | SDK 10 |
| 1112 | NV000094 | Nguyễn Thị Vĩnh | SDK 10 |
| 1113 | NV000095 | Nguyễn Ngọc Nam | SDK 10 |
| 1116 | NV000098 | Phạm Thị Thu Trang | Tên/ID chưa xác định duy nhất hoặc đã thuộc nhân viên khác |
| 1128 | NV000110 | Nông Thị Viên | RowVersion/dữ liệu thay đổi đồng thời |

- Hai hồ sơ Phạm Thị Thu Trang (1039 và 1116) là hai EmployeeID khác nhau. Không tự gộp, không chuyển ID 141 sang hồ sơ 1116.
- Xem `BiometricDeviceIdentity.Reserve`: nhánh tìm namedUsers chạy trước nhánh preferred ID; tên/alias khớp một ID đã được giữ cho người khác sẽ bị chặn. Cần đối chiếu chính xác hoặc cải thiện việc bỏ qua người trùng tên đã thuộc binding khác rồi cấp ID riêng, **nhưng chưa triển khai sửa này**. Luôn giữ trường hợp tên trùng chưa có bằng chứng ID ở trạng thái chặn.
- SDK/RowVersion: đọc lại trạng thái trên máy/binding trước; chỉ retry bằng request mới khi đã biết thao tác có thể đối chiếu an toàn, không đổi reservation hay ConfirmOverwrite=true hàng loạt.

## 8. Nút đồng bộ hàng loạt — mã nguồn mới, còn dở

### 8.1. Đã viết trong source

- Nút **Đồng bộ xuống máy** trên từng dòng Attendance/Index; nút **Đồng bộ nhân viên xuống máy** ở đầu trang.
- Trang `Views/EmployeeBiometrics/BulkSync.cshtml`: chọn một/tất cả máy, chọn vân tay/khuôn mặt/thẻ, thống kê số lượng, luôn đẩy thông tin nhân viên đang hoạt động.
- `wwwroot/js/biometric-bulk.js`: POST AJAX có CSRF, giữ request ID khi phản hồi lỗi, xem tiến độ từng máy và chi tiết nhân viên, nút thử lại các mục lỗi.
- `BiometricBulkContracts.cs`, `EmployeeBiometricService.Bulk.cs`: tạo manifest metadata, quyền Sync toàn công ty, start/status/retry, lịch sử đợt gần nhất.
- `BiometricBulkDispatcher.cs`: BackgroundService phía Web chỉ tạo các lệnh nghiệp vụ hiện có. SDK/native vẫn ở ISUP Worker. Manifest lưu vào ResultJson; parent Kind BulkSync, State BatchRunning, AutoDispatch=false.
- Đã đăng ký dispatcher/coordinator trong Program.cs. Đã khai báo các action BulkSync/StartBulkSync/BulkSyncStatus/RetryBulkSync trong controller, registry V2 và endpoint manifest.
- BiometricCommandWorker đổi thứ tự chờ device gate trước global limiter để lệnh chờ cùng một thiết bị không giữ hết slot của các máy khác.
- Chưa có parent **BulkSync** nào trong HRM_DB tại lúc bàn giao. Đợt hiện tại là công cụ tạm ở mục 7, không phải luồng nút mới.

### 8.2. Chưa hoàn thành

1. **Full build lại toàn bộ source mới nhất**. Build Worker LAN đã thành công, nhưng diễn ra trước các chỉnh sửa source bulk cuối cùng; không coi đó là full build/kiểm thử nút.
2. Viết/chạy kiểm tra service cho start đồng thời, request replay, background resume, actor/scope thay đổi, offline, template revision đổi, retry chỉ lỗi, không ghi đè mẫu khác, tương tác các đợt cùng thiết bị.
3. Rà kỹ khóa device/session và SaveChanges/ChangeTracker.Clear của coordinator; đảm bảo không mất checkpoint khi child đã commit, không deadlock với IPC Worker và không tạo đợt/child trùng.
4. Kiểm trường hợp click Start khi đã có batch đang chạy nhưng lựa chọn dữ liệu khác; hiện trả batch cũ cùng actor, cần thông báo rõ hoặc kiểm tùy chọn.
5. Hoàn thiện fixture RAM cho trang bulk: đăng ký coordinator/dispatcher trong `tools/biometric-preview/Program.cs`, thêm wrapper/route hiển thị view (tương tự trang Import) thay vì yêu cầu layout Identity thật.
6. Kiểm trình duyệt nút, CSRF, polling/reload, retry, all-devices, lỗi inline và mobile. Chưa có `check_bulk.py`.
7. Chạy lại Authorization V2/endpoint coverage và `dotnet ef migrations has-pending-model-changes`. Chưa thấy lý do cần migration cho bulk, không tạo chỉ vì thói quen.
8. Chưa triển khai Web mới, nên **người dùng chưa nhìn thấy nút bulk mới trên localhost**. Web đang chạy recognition-final.
9. Khi triển khai, tránh tạo lại toàn bộ 140 thao tác chỉ để hiện tiến độ. Có thể tạo một parent bulk tiếp nhận chính RequestId/OperationId và trạng thái cuối của file checkpoint. **Chưa viết phần tiếp nhận này**.
10. Hoàn tất 8 hồ sơ lỗi, đối chiếu 3 mẫu khác trên MCCTEST và cho người dùng kiểm tra máy Test trước khi mở rộng sang các máy còn lại. Không coi 132 hồ sơ + 7 mẫu đã xác nhận là hoàn tất toàn bộ dữ liệu.

## 9. Thứ tự đề nghị cho người tiếp nhận

1. Đọc bàn giao này, xem PID/path/ports và DB trạng thái hiện thời. Không tạo lại 140 yêu cầu đã có.
2. Theo dõi MCCTEST sau LAN override và xác nhận người dùng đã đổi server trên máy thành 192.168.1.100:7660 chưa. Chưa ổn thì tập trung kết nối, không bỏ guard hoặc mở rộng đẩy dữ liệu toàn bộ chi nhánh.
3. Lấy kết quả cuối từ batch tạm/checkpoint, đối chiếu lỗi từng ID, retry an toàn và giữ nguyên dữ liệu/mẫu ngoài phạm vi.
4. Hoàn thiện và kiểm thử nút bulk trên RAM, build vào thư mục artifacts mới (không ghi đè các binary đang chạy).
5. Nghiệm thu nút ở localhost bằng đợt hiện tại được tiếp nhận hoặc một đợt rõ phạm vi; không fake số thẻ/nhân viên trong HRM_DB để thử.
6. Sau khi máy Test được xác nhận ổn mới thực hiện phần đồng bộ các máy còn lại theo yêu cầu đã nêu; báo rõ máy offline, mẫu khác dòng và thiết bị không có camera.
7. Cập nhật tài liệu/kết quả thật; không publish hoặc push Git.

## 10. Tệp và lệnh đọc hữu ích

- Tài liệu chức năng: `docs/EMPLOYEE_BIOMETRICS.md`.
- Bộ build gồm main/Worker/tests/fixture: `artifacts/biometric-import/validation.slnx`.
- Báo cáo kiểm thử gần nhất đã xác nhận: `artifacts/recognition-final/biometric-tests.log`, `authorization-tests.log`.
- HTTP/service acceptance helper: `artifacts/hardware-acceptance/Program.cs`, `.csproj`, `BulkDeviceSync.cs`.
- Script SQL đọc: `artifacts/hardware-acceptance/Read-Sql.ps1`; tự đọc cấu hình trong bộ nhớ, không in bí mật.
- Các fixture: `tools/biometric-preview/check_browser.py`, `check_import.py`, `check_cards.py`. Python Playwright ở `artifacts/tools/python-playwright`.

Ví dụ đọc tiến độ đúng đợt hiện tại, không thay dữ liệu:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File artifacts/hardware-acceptance/Read-Sql.ps1 -Query "SELECT State,COUNT(*) AS Jobs FROM BiometricOperations WHERE DeviceId=22 AND Kind='SyncUser' AND CreatedAt>='2026-12-08T04:48:30+00:00' GROUP BY State;"
```

Ví dụ build source vào output mới:

```powershell
dotnet build artifacts/biometric-import/validation.slnx -c Release --artifacts-path artifacts/bulk-sync-review -v quiet
```

Đừng dùng các lệnh reset dữ liệu/activation/backfill cũ. Đừng coi thao tác ghi/đọc lại mẫu thành công là đã nghiệm thu nhận dạng khi đặt tay thực tế.

## 11. Tiếp tục triển khai ngày 08/12/2026, khoảng 13:30

### Đã triển khai

- Nút **Đồng bộ nhân viên xuống máy**, trang `/EmployeeBiometrics/BulkSync` và nút theo dòng thiết bị đã chạy tại **https://localhost:7191**. Chọn một/tất cả máy, chọn loại dữ liệu, xem tiến độ/chi tiết và thử lại các mục lỗi; đóng/mở lại Web vẫn đọc được checkpoint.
- Chặn replay đổi nội dung, chặn đổi lựa chọn khi batch cùng máy đang chạy, chặn retry batch chưa kết thúc. Khóa theo thiết bị giữ parent/child không trùng; checkpoint lưu trước khi nhả khóa và thông báo IPC. Child đã commit nhưng checkpoint mất được tìm lại bằng RequestId. Worker tiếp tục quét AutoDispatch nếu Web chưa kịp thông báo.
- `AdoptBulkHistory` đối chiếu actor/device/employee/kind/slot/revision/RequestId/OperationId với lệnh thật rồi tạo bản tổng hợp có audit; không gửi lại 140 hồ sơ. Công cụ có nguồn tại `tools/biometric-bulk/`.
- Sửa nhận diện tên trùng: chỉ bỏ qua ứng viên tên trùng nếu ID đã có binding **UserVerified** của nhân viên khác và tên/ID đọc từ máy vẫn khớp binding đó. Vẫn giữ ID đó trong tập đã chiếm; nhân viên khác được giữ ID riêng, không chuyển chủ. Tên trùng chưa xác minh hoặc binding Conflict vẫn bị chặn. Có hai kiểm tra RAM cho hai nhánh này.
- Người dùng xác nhận **MCCTEST vẫn dùng DDNS**, sau đó báo tạm ngắt máy và tiếp tục cho phép kiểm thật. Không đổi cấu hình mạng hệ điều hành hoặc cấu hình server trên máy. Worker giữ override DAS/Alarm riêng MCCTEST `192.168.1.100`; EHome vẫn có offline, chưa coi ổn định.
- Người dùng xác nhận **lấy mẫu trên MCCTEST thay mẫu server** đúng ba vị trí: Employee1014/ID6/ngón1 và Employee1039/ID141/ngón6,7. Bổ sung `BiometricPullForm.Slots` tùy chọn, kiểm vị trí/loại dữ liệu/replay; client cũ không truyền Slots vẫn giữ hành vi cũ. Worker dùng danh sách revision trong plan hiện có, không mở rộng phạm vi sang các ngón khác.
- Theo yêu cầu ảnh giao diện, đã lật ngang từng bàn tay trong `_EmployeeBiometrics.cshtml`: hai ngón cái hướng vào giữa, tọa độ vòng chọn và chữ số đi cùng đúng ngón; không lật ngược chữ, không đổi số slot/nhãn.

### Kiểm chứng

- Full build Web/Worker/biometric tests/Authorization V2/fixture thành công tại `artifacts/bulk-sync-final`; Web sau chỉnh bàn tay build tại `artifacts/biometric-hands`. Không có lỗi biên dịch. Có cảnh báo **NU1900** vì không đọc được nguồn dữ liệu vulnerability NuGet, kể cả khi restore ngoài sandbox; không tắt kiểm tra này hoặc đổi package để né cảnh báo.
- **211 kiểm tra sinh trắc học/identity/import/card/bulk** qua trên dữ liệu tổng hợp EF InMemory; **427 kiểm tra Authorization V2** qua. Log tại `artifacts/bulk-sync-final/biometric-tests.log`, `authorization-tests.log`.
- **11 kiểm tra trình duyệt bulk RAM** qua: chọn máy/loại dữ liệu, CSRF, mất phản hồi/replay, coordinator, chi tiết, reload, tất cả máy/offline, đổi lựa chọn lỗi inline, mobile, lỗi JavaScript. Script `tools/biometric-preview/check_bulk.py`, ảnh/kết quả `artifacts/bulk-sync-review/browser/`.
- Đăng nhập thật localhost kiểm nút/link/JS/CSRF và lịch sử đợt được tiếp nhận đều qua. `tools/biometric-bulk/check_live.py` kiểm Web thật desktop/mobile, mở hộp thoại và chọn ngón sau khi lật; không thu mẫu hoặc gửi sync POST. Ảnh tại `artifacts/bulk-sync-live/browser/`, gồm `hands-flipped.png`.
- Kiểm `Database.HasPendingModelChanges()` bằng đúng assembly mới: **False**. Không tạo/áp migration; HRM_DB vẫn có migration cuối `20261208035204_AddEmployeeAttendanceCards`. Không tạo dữ liệu thử vào HRM_DB, không seed, backup, publish hoặc push.

### Kết quả thật và yêu cầu đang chờ

- Đợt cũ được tiếp nhận thành parent **a3eb0984-8566-433e-b58d-67d69ed2499f**, không tạo lệnh native mới. Tổng metadata 326 dòng: 140 hồ sơ, 10 mẫu tương thích và 176 mẫu không tương thích; không dùng 326 làm số nhân viên.
- Retry qua HTTP/CSRF tạo batch **34e23c7b-ee32-4241-b716-a0ef6e419b17**. Thêm **6 hồ sơ Completed**: kết quả tích lũy **138/140 hồ sơ Completed**, **7/10 mẫu tương thích Completed**. Hai hồ sơ còn lỗi là Employee1078 (Lê Minh Hoàng) và Employee1116 (Phạm Thị Thu Trang); ba mẫu vẫn bị chặn ghi đè. Không gộp hai EmployeeID trùng họ tên.
- Sau khi nạp bản sửa tên trùng, đã gửi retry HTTP bằng request `31345102-e8a3-44a2-902e-299814426937`, batch **77bc37a7-7e26-4ce8-b77d-fd446f53f263**. Lúc đọc cuối: **BatchRunning, 145 Completed, 5 WaitingForDevice, 176 SkippedIncompatible**. 145 = 138 hồ sơ + 7 mẫu; 5 chờ = 2 hồ sơ + 3 mẫu. Không tạo lại các hồ sơ/mẫu đã thành công.
- Hai lệnh **Pull có xác nhận thay mẫu trung tâm** đang WaitingForDevice:
  - Employee1014, chỉ slot1, operation **4ad74b81-e106-4865-8dc9-60f371d99770**, request **19cfa3be-540f-41e6-886b-413cb93327f3**.
  - Employee1039, chỉ slot6,7, operation **ed199d77-711d-485d-ac82-77b0b533d3fc**, request **93adeae1-1089-442e-b411-656db7fc0342**.
- Không báo ba mẫu đã thay xong: máy đang offline. Chờ máy kết nối, đọc PullResults/revision/source sync và kết quả hai hồ sơ. Pull không tự đẩy mẫu sang máy khác. Nếu Pull đổi revision trước khi child Sync cũ chạy, child cũ phải dừng theo revision; không sửa ExpectedRevision/consent của lệnh cũ để ép chạy. Khi đối chiếu xong có thể gửi lệnh Sync mới cho đúng revision để xác nhận lại trên chính MCCTEST, không tạo lại cả 140 hồ sơ.
- Chưa mở rộng sang toàn bộ máy khác; vẫn chờ nghiệm thu MCCTEST/kết nối và mẫu thật.

### Runtime cuối lượt — kiểm lại trước thao tác tiếp

| Thành phần | PID đã kiểm | Binary / cổng |
|---|---:|---|
| Web thử mới | 8656 | `artifacts/biometric-hands/bin/NhatTanHRM/release/NhatTanHRM.exe`, https://localhost:7191 |
| Worker mới | 25684 | `artifacts/bulk-sync-final/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe`, CMS7660/Alarm7661 |
| Phiên Web Debug có sẵn | 31324 | `src/NhatTanHRM.Web/bin/Debug/net10.0/NhatTanHRM.exe`, không dừng/sửa phiên này |

- Worker trước được dừng đúng PID/path 11696 sau kiểm SQL không có capture/lease/native/batch đang chạy; launcher giữ cấu hình cũ và LAN override. Script thao tác `tools/biometric-bulk/Restart-ReviewedWorker.ps1` mặc định còn PID cũ, **không chạy lại mù**. Log mới `artifacts/bulk-sync-final/worker-lan.stdout.log`, `.stderr.log`.
- Web cũ 26248 đã dừng, không còn chạy recognition-final. Không build đè binary đang chạy. Web mới đã khôi phục batch đang chờ sau restart.
- Có thể đọc trạng thái bằng `dotnet artifacts/bulk-sync-final/bin/biometric-bulk/release/biometric-bulk.dll status 77bc37a7-7e26-4ce8-b77d-fd446f53f263`. Chạy bằng Windows identity hiện hành ngoài sandbox nếu SSPI trong sandbox lỗi; không đổi connection string để né xác thực.
- Công cụ `pull-mcctest-confirmed` dùng hai RequestId cố định ở trên, chỉ replay hai lệnh đã gửi. Không dùng nó để mở rộng xác nhận sang người/ngón khác.

### Kết quả cuối sau MCCTEST kết nối lại — thay thế trạng thái chờ ở trên

- Cả hai hồ sơ Employee1078 và Employee1116 đã Completed sau bản sửa tên trùng. Tích lũy **140/140 hồ sơ**; không gộp nhân viên và không chuyển ID đã thuộc người khác.
- Hai Pull `4ad74b81-e106-4865-8dc9-60f371d99770` và `ed199d77-711d-485d-ac82-77b0b533d3fc` đều **Completed**, lần lượt nhập đúng 1 và 2 mẫu. Revision mới: Employee1014/slot1 **revision4**; Employee1039/slot6 và slot7 **revision2**; nguồn Device22. Không ghi dữ liệu xuống máy, không tự đẩy sang máy khác.
- Công cụ `reconcile-confirmed-source` tại `tools/biometric-bulk/Program.cs`, build `artifacts/bulk-sync-reconcile`, gửi đúng ba lệnh Sync có RequestId ổn định theo employee/slot/revision, **ConfirmOverwrite=false**. Cả ba Completed và **NativeMutationStarted=false**, nghĩa là chỉ đọc/đối chiếu mẫu đã có trùng khớp; không có ghi native. Chỉ thực hiện khi hai Pull có xác nhận đã hoàn tất và source sync trùng revision.
- Bản tổng hợp cuối **43126187-c6fc-4c76-ae43-a3adca90c421**: **Completed**, 140 hồ sơ và 10 mẫu tương thích thành công, **176 SkippedIncompatible**, không còn mục lỗi/chờ trong kết quả hiện tại. Hai parent Partial trước đó giữ nguyên làm lịch sử, không sửa kết quả lệnh cũ. Parent cuối tiếp nhận các OperationId thật, không gửi lại cả 140 hồ sơ.
- Máy đã online lại trong lượt cuối (IsupLastSeenAt đọc được `2026-12-08T06:30:18Z`), nhưng chưa đủ bằng chứng kết luận EHome hết chập chờn hoặc nhận dạng vật lý đã nghiệm thu. Chưa mở rộng batch sang các máy còn lại. Người dùng kiểm máy Test trực tiếp trước khi tiếp tục các chi nhánh.
- Bản sửa bàn tay đã chạy tại Web PID8656 và được kiểm trực tiếp trên trình duyệt: ngón cái hướng vào giữa, click ngón4 vẫn chọn đúng slot4 và chữ số đọc bình thường. Nguồn dữ liệu, nhãn tay trái/phải và slot giữ nguyên.

### Cập nhật tiếp: cột ID trên máy và câu hỏi về Red River

- Theo yêu cầu mới, thêm cột **ID trên máy** cạnh Nhân viên tại `/ManagedAttendance`. Lấy mapping theo thiết bị trong phạm vi chi nhánh được xem, gom ID giống nhau; nếu ID khác nhau thì hiện tên máy hoặc số máy (danh sách đầy đủ ở tooltip). Chưa có mapping theo máy thì dùng ánh xạ chung đang hiệu lực và ghi **ID chung**; reservation chưa UserVerified có nhãn **Chưa xác minh**. Không thay ID, nhân sự, dữ liệu chấm công hoặc thiết bị.
- Build Web `artifacts/managed-attendance-device-ids` đạt **0 lỗi/0 cảnh báo**. Đã nạp localhost7191, PID mới **15388**, thay Web8656; Worker25684 và Web Debug10880 giữ nguyên. Không build đè output đang chạy.
- Kiểm trình duyệt thật bằng `tools/biometric-bulk/check_attendance_ids.py`: cột ID, Hoàng ID6, Trang ID141 và tên MCCTEST, 30 dòng/trang, lọc, trạng thái rỗng colspan9, mobile đều qua; chỉ đọc, không gửi POST nghiệp vụ. Ảnh `artifacts/managed-attendance-device-ids/browser/`.
- Người dùng hỏi các dòng SkippedIncompatible và cung cấp model **SH-K1T9804BMF**. Đọc metadata xác nhận batch Red River tạo lúc `2026-12-08T06:34:40Z` do thao tác giao diện đang có các dòng này: mẫu vân tay Hoàng mang key DS-K1T804AMF/V1.4.1 hoặc V1.4.21, còn Red River SH-K1T9804BMF/V1.4.1. Luật hiện tại của `BiometricCompatibility` yêu cầu cùng model cho fingerprint; đây là **chưa được xác nhận dùng chung trong phần mềm**, không phải bằng chứng phần cứng chắc chắn không tương thích. Không tự mở whitelist hoặc ép ghi chéo model. Trang sản phẩm hikvision.vn xác nhận SH-K1T9804BMF là máy Hikvision nhưng thông tin đã đọc không xác nhận dùng chung template với DS-K1T804AMF.
- Nút bulk đã được người dùng tiếp tục thao tác sau kết quả MCCTEST; không dùng trạng thái batch MCCTEST để suy ra các batch máy khác đã xong. Không dừng/xóa batch của người dùng khi cập nhật cột ID.

### Chỉ đạo mới: bỏ chặn khác model cho vân tay

- Người dùng yêu cầu trực tiếp **“bỏ chặn khác model đi”** sau đối chiếu model SH-K1T9804BMF. Đã bỏ so sánh model/firmware đối với Fingerprint trong `BiometricCompatibility`, dùng chung cho Web và Worker. Vẫn kiểm EnrollmentSupported, khoảng slot và DataFormat=Fingerprint; quyền, chủ ID, revision, kiểm mẫu trước ghi, xác nhận ghi đè và readback giữ nguyên. Quy tắc riêng FaceModel/JPEG giữ nguyên.
- Coordinator xét lại các fingerprint SkippedIncompatible của batch đang chạy bằng capability hiện tại. Batch đã kết thúc giữ nguyên lịch sử; BulkStatus có `retryable` và giao diện có nút **Đồng bộ các mục còn lại**. Retry chỉ lập lại các mục chưa thành công hoặc fingerprint vừa đủ điều kiện, giữ các dòng Completed. Không chỉnh consent hay đổi revision trong lệnh cũ.
- Full build tại `artifacts/biometric-cross-model` đạt **0 lỗi/0 cảnh báo**. **217** kiểm tra biometric/identity/import/card/bulk, **427** Authorization V2 và **11** kiểm tra bulk RAM qua. Log nằm trong root build này; kiểm trình duyệt Red River thật bằng `tools/biometric-bulk/check_cross_model.py` qua, chỉ đọc trạng thái, không gửi sync POST. Ảnh `artifacts/biometric-cross-model/browser/red-river.png`.
- Lúc cập nhật có batch Red River đang chạy do người dùng thao tác. Không hủy hoặc reset batch/child. Lần restart thông thường bị chặn đúng vì đang có native command. Đã bổ sung `-DrainNative` vào `Restart-ReviewedWorker.ps1`: giữ chính các SQL session applock `Biometrics.DeviceCommand.<deviceId>` mà processor dùng, chờ native hiện tại kết thúc, ngăn queued child vào Running, kiểm không còn native state/capture lease, kiểm lại PID/path rồi mới dừng đúng Worker. Các queued child và parent được giữ trong DB để bản mới tiếp tục. Không bỏ guard hoặc xác nhận cảm biến đã dừng thay người vận hành.
- Runtime mới: **Web PID30432, localhost7191**, binary `artifacts/biometric-cross-model/bin/NhatTanHRM/release/NhatTanHRM.exe`; **Worker PID14600**, binary `artifacts/biometric-cross-model/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe`, CMS7660/Alarm7661. Worker log `artifacts/biometric-cross-model/worker-lan.stdout.log`, `.stderr.log`. Web15388 và Worker25684 đã được thay; Web Debug10880 giữ nguyên.
- Kiểm DB sau nạp: sáu ngón 1,2,3,6,7,8 của Employee1014 trên Red River đã có child Sync **Queued**, không còn bị loại chỉ vì khác model. Đây chưa phải kết quả ghi/nhận dạng thành công: batch tiếp tục chạy nền, phải đọc kết quả thực tế, mẫu khác vẫn cần xác nhận riêng. Không tạo batch mới hoặc gửi lại 140 hồ sơ chỉ để bỏ chặn.
- Không thêm migration, không seed/grant/backup/publish/push. Tài liệu chức năng được cập nhật đầu `EMPLOYEE_BIOMETRICS.md`; mô tả luật cùng model trước đây là lịch sử và đã được chỉ đạo mới thay thế.

### Xác nhận mẫu server, lựa chọn trên giao diện và dọn ổ C

- Người dùng chọn dùng mẫu server cho xung đột ngón7 của Hoàng trên Red River. Đã đối chiếu server thực tế có **6 mẫu vân tay**, không phải 7 mẫu; chỉ thay **ngón số7**. Lệnh **39277ed7-cfec-47ae-aa6d-d04fdfe61f7e**, request **5de6f9ab-d374-5e1b-9844-65ebcea346fe**, Employee1014/Device11/ID6/slot7/revision3, ConfirmOverwrite=true, đã **Completed** và đọc lại Synced đúng revision3. Mẫu server và nguồn Device12 giữ nguyên, không thay các ngón khác.
- Đã tiếp nhận kết quả xác nhận này cùng các child thật vào bản tổng hợp Red River **374c4842-b078-4d71-a81d-47c4e71fc5b4**: **251 Completed, 0 problems, 0 unsupported**, không tạo lại lệnh đồng bộ. Đây là đợt 140 hồ sơ + 111 mẫu vân tay của Red River, không phải xác nhận mọi máy đều xong. Công cụ có nguồn tại `tools/biometric-bulk/confirm_server_finger7.py` và mode `resolve-red-river-finger7` trong Program.cs.
- Theo yêu cầu mới, đã thêm nút **Thay bằng mẫu trên server** ở từng dòng BulkSync có State=OverwriteConfirmationRequired. Hộp xác nhận nêu nhân viên/mã, máy, ID máy, vị trí và revision. POST `ConfirmBulkOverwrite` có CSRF và policy Biometrics.Sync toàn công ty; kiểm actor, nguồn batch/child, trạng thái xung đột, nhân viên hoạt động, ID hiện tại và revision/tombstone. Chỉ vị trí được chọn nhận consent; các mục khác không bị gửi lại. Batch đang chạy cần kết thúc trước khi chọn thay.
- Xác nhận tạo parent metadata mới, giữ lịch sử child cũ. Coordinator dùng lệnh Sync hiện có; consent chỉ nằm trên job được chọn, default false cho plan cũ. RequestId ổn định chống gửi trùng khi mất phản hồi; Retry thông thường xóa consent và nguồn xác nhận để không tự dùng lại quyền ghi đè. Không thêm schema/migration.
- **230 kiểm tra sinh trắc học và 427 Authorization V2 qua**. **9 kiểm tra trình duyệt thay mẫu qua**: hiển thị nút, nội dung xác nhận đúng phạm vi, Cancel không POST, CSRF, replay khi mất phản hồi, ghi/đọc lại và giữ revision nguồn, reload, mobile, lỗi JavaScript. Fixture chỉ EF InMemory/transport giả, không ghi dữ liệu thử vào HRM_DB. Script `tools/biometric-preview/check_bulk_overwrite.py`, log/ảnh `artifacts/biometric-overwrite-ui/`.
- Web mới **PID11928**, `https://localhost:7191`, binary `artifacts/biometric-overwrite-ui/bin/NhatTanHRM/release/NhatTanHRM.exe`. Worker vẫn **PID14600**, `artifacts/biometric-cross-model/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe`. Web Debug10880 giữ nguyên. Kiểm Web thật thấy payload và JS mới, endpoint xác nhận thiếu CSRF trả400; không tạo xung đột giả trên máy thật để thử nút.
- Người dùng hỏi kiểm tra ngón mới có trùng ngón/người khác: **chưa có đối chiếu sinh trắc 1:N giữa các vị trí/nhân viên** trong luồng hiện tại. Kiểm dữ liệu/readback cùng vị trí không chứng minh hai lần thu là hai ngón khác nhau; không báo đã hỗ trợ kiểm trùng đầy đủ. Mã/tài liệu SDK hiện có chưa cung cấp bộ matcher cho luồng này; không tự ghép/đoán vân tay từ byte hoặc hash.
- Người dùng yêu cầu ưu tiên xóa build vì ổC đầy. `tools/Clear-UnusedBuildOutputs.ps1` kiểm đường dẫn tuyệt đối trong workspace, chỉ xóa bin/obj không có tệp tracked, reparse point, tệp nghiệp vụ hoặc tiến trình đang chạy. Giữ bản đang chạy cùng obj đi kèm, Debug/source, SDK nguồn, cấu hình/khóa, PrivateUploads/uploads/App_Data, checkpoint và log. Có lỗi đường dẫn Windows quá dài ở lượt đầu; đã dùng LiteralPath có tiền tố đường dẫn dài trên đúng target đã kiểm, tiếp tục xóa xong.
- Đã giải phóng khoảng **48 GiB**; ổC đạt **50,02 GiB trống**, sau build bản giao diện cuối còn **48,20 GiB trống**. Phần lớn binary/logical build lịch sử trong artifacts/tests/tools đã xóa, chỉ giữ source/log; các lệnh chạy DLL build cũ trong mục lịch sử cần build lại khi thực sự dùng. Không xóa database hoặc runtime Worker.
- Lượt dọn bổ sung các đầu ra kiểm thử nằm bên trong hai root build đang dùng bị tự động kiểm tra từ chối với **“blocked by policy”**; đã giữ nguyên, không chạy cách khác để vượt chặn. Kết quả dọn bin/obj trước đó lưu tại `artifacts/build-output-cleanup-20261208.json` (lượt chạy cuối); không dùng file này làm release gate.

### Sau khi đẩy main: lỗi ảnh Nhà Hàng và bỏ popup xác nhận dừng

- Người dùng đã yêu cầu đẩy toàn bộ mã lên main: commit **36c76e2** đã fast-forward và push lên origin/main, kiểm remote đúng SHA, workspace sạch tại mốc push. Các sửa ở mục này phát sinh sau mốc đó, chưa tự push tiếp.
- Lỗi ảnh thực tế: Employee1159/NV000141, Device9/Nhà Hàng/MCC001, model DS-K1T342DX firmware V3.3.5. UploadFace `a9f48118-a0e4-4a63-aec6-d7ba509b826c` đã lưu FaceJpeg revision1 mã hóa; child Sync `ef665614-524c-400d-a7df-ebba237583bd` Failed SDK6 sau bước chuẩn bị native. Máy vẫn online, Probe thành công, chưa có khuôn mặt ở ID/vị trí này trên máy. Không xóa ảnh server hoặc dữ liệu thiết bị.
- Header HCISUPPublic.h đi kèm định nghĩa SDK6 là NET_DVR_VERSIONNOMATCH. Tài liệu NET_ECMS_HTTPConfig yêu cầu cờ `/ISAPI/System/capabilities` → `isSupportISUPHttpPassthrough`; mã cũ chỉ kiểm export trong DLL. Đã bổ sung FaceTransferCapabilities, cache theo device/generation, chặn đường JPEG trực tiếp chưa xác nhận và đổi thông báo SDK6 thành lỗi giao thức ảnh thay vì khuyên kiểm mạng chung. 235 kiểm tra tổng hợp qua; build `artifacts/face-upload-fix` không lỗi/cảnh báo. Launcher SharedWorker đã cho phép main sau khi nhánh thử được hợp nhất, giữ giới hạn cổng và cấu hình cũ.
- Worker đã đổi sang `artifacts/face-upload-fix`, **PID41552** tại lúc kiểm; Web vẫn PID11928/localhost7191. Probe `bb17dc64-3f48-4349-b5b6-d452716fb1bd` Completed, máy không công bố hỗ trợ đường JPEG HTTP qua ISUP. Điều này **không có nghĩa máy không nhận khuôn mặt qua HTTP trực tiếp hoặc JSON faceURL**.
- Người dùng cho biết đã test thành công bằng **IP HTTP trực tiếp + ảnh trong folder HTTP + gửi link ảnh**. Đây là đường JSON faceURL khác với multipart JPEG/NET_ECMS_HTTPConfig đang lỗi. Chưa tìm thấy cấu hình/IP/link ảnh lần test đó trong repo; IP Device9 trong HRM_DB đang trống. Đã hỏi lại địa chỉ máy và URL ảnh để nối lại đúng đường đã chạy được, chưa tự mở listener, thay firmware, publish Production hoặc xuất ảnh giải mã ra folder công khai. Cần tiếp tục phần này sau khi có thông tin; chưa báo tải ảnh xuống máy đã sửa xong.
- Theo ảnh giao diện mới, đã bỏ riêng `window.confirm` trước ConfirmStopped trong `employee-biometrics.js`. Người vận hành vẫn phải bấm nút **Xác nhận đã kết thúc tại máy**; backend chỉ chấp nhận đúng phiên StopUnconfirmed và consent=true, không tự khẳng định cảm biến đã dừng.
- Kiểm trình duyệt thật qua `tools/biometric-bulk/check_stop_confirmation_ui.py`: mô phỏng Profile activeCapture và chặn POST ConfirmStopped ở trình duyệt, xác nhận không có popup và nút vẫn gửi đúng capture/thiết bị/ngón/consent. **Không gửi xác nhận dừng thật, không thay lease thật**. JS đã phục vụ trực tiếp từ nguồn trên localhost; Ctrl+F5 để nạp. Sửa source tiếp theo giới hạn thông báo JPEG vào máy có module khuôn mặt, tránh thông báo này chen vào hướng dẫn máy chỉ có vân tay; chưa rebuild/nạp lần chỉnh câu chữ đó.

### Cập nhật tiếp: faceURL, ID chung và ưu tiên xóa MCCTEST

- Người dùng giao chọn nơi lưu ảnh. Đã triển khai `FaceImageTransfer`/`FaceImageLeaseStore`: HTTP 7662, URL ngẫu nhiên 256 bit, JPEG tối đa 1 MiB, tối đa 128 file; hết hạn 2 phút, dọn mỗi 15 giây và khi dừng. Folder `%LOCALAPPDATA%/NhatTanHRM/BiometricFaceTransfer`, không ghi ảnh vào wwwroot hoặc log URL/token. Base đang dùng `http://192.168.1.100:7662`; gửi JSON `faceURL` bằng ISAPI trên phiên ISUP đã xác thực, không dùng multipart NET_ECMS_HTTPConfig cho JPEG nữa. Có `saveFacePic=true` cho các lần gửi mới.
- Nhà Hàng đã tải ảnh thật qua HTTP. Lệnh ảnh Mai Anh `0ab01cce-c800-4142-bd36-9c4d4a225980` đã gửi; firmware chỉ trả `FPID,modelData` trong FDSearch, không trả JPEG. Có hỗ trợ đọc JPEG multipart nếu firmware trả ảnh kèm JSON; **không đoán ảnh từ model và không tự coi model khác JPEG là mẫu khác**. Trường hợp không đối chiếu được chuyển `VerificationRequired` với thông báo rõ. Không thêm matcher khuôn mặt hay vân tay.
- Người dùng đã xác nhận **Mai Anh chấm công thành công**; server ghi nhận AttendanceEvent **60400**, Device9, Employee1159, ID **61**, thời gian máy **08/12/2026 15:12:06 +07**, Method24, đã ánh xạ đúng. Đây là bằng chứng chấm công thực tế; không sửa kết quả đọc lại thành “byte JPEG trùng”.
- Người dùng từ chối thu gọn các ID dự kiến trên bảng và yêu cầu thống nhất ID **toàn bộ nhân viên**, ưu tiên máy thật, cho hai máy offline chờ. Thay đổi Razor thu gọn đã gỡ hoàn toàn; không thay cách trình bày đó. Đã đọc inventory 10 máy online bằng `read_uniform_id_inventory.py`; Thăng Long18 và MCCTEST22 offline tại lúc đọc. Metadata và phương án tại `artifacts/face-url-readback/uniform-id-{inventory,metadata,plan}.json`; không có ảnh/mẫu trong các file này.
- 107 người ban đầu có ID chung; 30 người có ID khác nhau khi tính MCCTEST. Các liên kết **đã xác minh** trên máy thật không chênh nhau, nhưng kiểm inventory đầy đủ phát hiện **13 ID / 117 vị trí máy** bị người khác chiếm trên 9 máy thật (ví dụ Hà Ngọc Ánh/NV000004 dùng15 ở Red River, ID15 ở Nhà Hàng là Nguyen Xuan Hung). Vì vậy **chưa thống nhất xong toàn hệ thống**, không xóa/ghi đè các hồ sơ đang chiếm ID trên máy thật.
- Người dùng chốt **Mai Anh/NV000141/Employee1159 giữ61**, **Nguyễn Thu Trang/NV000142/Employee1160 giữ62**, giữ cả hai hồ sơ. Đã thêm 2 ánh xạ ID chung, bỏ **10 + 9 liên kết Reserved không có dữ liệu/lệnh native theo ID cũ**, audit `AdoptCommonId` / `ReleaseReservedId` (Action tối đa20 ký tự). Source9 đã xác minh được giữ nguyên. `sync_fixed_employee_ids.py` đã tạo/đọc lại hồ sơ đúng **61 và62 trên cả10 máy online: 20/20 Completed**; không gửi mẫu hoặc thay quyền đầu đọc. Kết quả `fixed-id-sync-results.json`. Không tự gán ID cho hồ sơ mới chưa có nguồn đã xác minh.
- Yêu cầu ưu tiên mới nhất: **xóa toàn bộ ID trên MCCTEST trước**, giữ dữ liệu server. Người dùng đang kết nối lại máy; MCCTEST đã online. Đã thêm command nội bộ `ClearTestUsers`, chỉ qua operator có quyền company Delete+Sync, xác nhận serial `DS-K1T804AMF20260327V010421ENLA0453715`, kiểm thêm danh tính phiên/live model, xóa từng ID trong inventory rồi đọc lại0. Lệnh chờ/batch của riêng MCCTEST bị hủy; chặn các lệnh ghi khác để máy không tự nhận lại hồ sơ. Không có endpoint xóa toàn máy công khai.
- Operation xóa **28283a98-5919-4df9-98b7-f3be6726f728**, request **b4e0c612-cbdf-4bed-a79b-90c29232e1b3**, tạo bằng `biometric-bulk ... clear-mcctest-users DELETE-MCCTEST-USERS`. Tại lần ghi chú này đang **Running**, chưa được báo đã xóa xong. Phiên đầu dừng trước native do serial ISAPI khác cách biểu diễn; xác minh yêu cầu serial đầy đủ của phiên CMS và serial đầy đủ hoặc short serial9 ký tự của đúng máy. Đã sửa thứ tự giữ SQL session lock trước transaction để commit không làm mất applock; lần tạo đầu tuy tool lỗi dispose nhưng operation đã commit nên luôn dùng lại cùng request, không tạo bản trùng.
- Sau khi đọc lại0, chỉ đổi mapping của test thành `Cleared` (giữ mã cũ cho lịch sử), sync bản máy thành `DeviceCleared`; dữ liệu Employee/template server không xóa. Chấm công cũ đến trễ vẫn tra đúng mapping trước thời điểm xóa, sau thời điểm đó không fallback ID chung sai người. UI nguồn không liệt kê Cleared là ID hiện có. Không tự bật đồng bộ lại máy test sau khi dọn; cần đối chiếu ID chung trước.
- **268 kiểm tra sinh trắc học qua**, gồm URL/download/hạn dùng, common-ID preview/audit/idempotency/giữ ID có native chưa rõ, xóa đúng máy/serial, giữ server/máy khác, chặn tự nạp lại. Tất cả fixture EF InMemory, không ghi dữ liệu thử HRM_DB. Build Release0 lỗi/cảnh báo. Các thay đổi này **chưa push main**.
- Runtime lúc ghi chú: Worker **PID30936**, `artifacts/face-url-readback/bin/NhatTanHRM.ISUP.Worker/release/...`, HTTP7662 và CMS7660/Alarm7661; Web vẫn **PID11928** bản `biometric-overwrite-ui` localhost7191. JS lấy từ source nên các nhãn mới có thể tải lại; backend Web lọc Cleared chưa được đổi sang binary mới. Không dừng Web Debug10880.
- **Kết quả cuối ưu tiên MCCTEST:** operation `28283a98-5919-4df9-98b7-f3be6726f728` đã **Completed**, đọc lại trực tiếp **0 người dùng/ID**. **140 mapping cũ của riêng Device22** đổi thành Cleared; không xóa các liên kết lịch sử. Server trước/sau vẫn **188 mẫu đang hoạt động, tổng303328 byte dữ liệu mã hóa**, **142 hồ sơ nhân viên**; Mai Anh61 và Nguyễn Thu Trang62 vẫn xác minh trên10 máy thật. Không gửi lệnh xóa người dùng tới máy thật nào. Còn13 trường hợp đụng ID trên máy thật trong mục thống nhất toàn hệ thống, chưa thực hiện chuyển/xóa những hồ sơ đó.
- Đã thử nạp Web mới để giao diện không tiếp tục liệt kê ID test đã xóa, nhưng **automatic approval review từ chối lệnh dừng/khởi động lại Web Development** với lý do duy nhất **“blocked by policy”**. Lệnh không chạy; Web11928 giữ nguyên. Không dùng script hay cách khác để vượt chặn. Native clear đã hoàn tất độc lập; người xem bản Web cũ có thể còn thấy liên kết lịch sử. Nguồn backend mới đã lọc Cleared và nhãn JS tiếng Việt đã sẵn sàng. Không tự push các sửa sau36c76e2.

### Mở lại đồng bộ MCCTEST sau khi người dùng gặp chốt chặn

- Người dùng báo thông báo chặn sau khi dọn máy. Đã bổ sung mở lại có kiểm soát: `BiometricTestUserReset.Resume`, operator mode `resume-mcctest-sync <inventoryId>`. Yêu cầu quyền company Sync+Register, đúng serial, lần dọn Completed, inventory của chính actor đọc trong2 phút xác nhận0 người, không có phiên/native đang chạy. Giữ nguyên các lệnh cũ đã Cancelled, không chạy lại consent/lệnh ghi cũ.
- Đã đọc0 bằng inventory **58a3e6cb-6721-419b-8ff2-8704b458abc8**, rồi mở lại và chuẩn bị **142 liên kết ID theo ID chung hoặc nguồn đã xác minh ở máy thật**, **0 trường hợp thiếu ID nguồn**. Mai Anh61, Nguyễn Thu Trang62; kiểm trùng numeric ID trước khi commit. Các mapping test cũ được lưu vào metadata lịch sử của operation dọn máy với khoảng hiệu lực; các bản mới Reserved bắt đầu tại lúc mở lại. Không đổi ID/binding máy thật hoặc tự thêm ID chung cho33 người còn chưa có global mapping.
- Guard ghi/AutoSync nay kiểm `ResumedAt`, không chặn vĩnh viễn chỉ vì có lịch sử ClearTestUsers. Nhân viên mới chưa có ID chung/ID nguồn xác minh không được cấp một ID test riêng. Lịch sử chấm công đến trễ dùng mapping trước khi xóa; khoảng máy trống không fallback sang ID của người khác. Không tạo migration hoặc sửa quyền/grant.
- **274 kiểm tra sinh trắc học qua**, gồm từ chối inventory không rỗng, giữ chốt khi chưa mở, đổi ID test14 sang ID nguồn61, lưu lịch sử cũ theo thời điểm, idempotency, tạo/đọc lại đúng ID sau khi mở. Build Release0 lỗi/cảnh báo; `PendingModelChanges=False`.
- Worker mới **PID20820**, `artifacts/face-url-transfer/bin/NhatTanHRM.ISUP.Worker/release/...`; Web11928 giữ nguyên, không thử lại hành động restart Web bị chặn trước đó. Người dùng kết nối lại MCCTEST, phiên ISUP đã online và đợt BulkSync do giao diện gửi đang xử lý profile/mẫu bình thường.
- **Kiểm thật đã đạt:** Mai Anh/Employee1159/ID61 operation **e1d160ed-5da0-4b97-b198-87eb489d500e** Completed; Nguyễn Thu Trang/Employee1160/ID62 operation **6bcb9611-b35f-418c-9cca-e08682d1c5b4** Completed. Cả hai binding Device22 **UserVerified**. `check_mcctest_resume.py verify-results` đọc Profile + lịch sử Completed xác nhận lại, lưu `artifacts/face-url-transfer/mcctest-resume-verified.json`. Các lệnh kiểm bổ sung từng chờ sau đợt BulkSync; không nhầm thời gian chờ hàng đợi thành lỗi chốt chặn. Phần sửa/mở chặn đã hoàn tất; không khẳng định toàn bộ đợt bulk đã hoàn tất nếu parent còn BatchRunning. Thay đổi vẫn chưa push.
