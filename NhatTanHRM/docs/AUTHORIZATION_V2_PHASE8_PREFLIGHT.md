# Giai đoạn 8 — tiền kiểm kích hoạt Authorization V2

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Cập nhật giao diện mới nhất — icon V1, 04/12/2026

Sidebar đã dùng icon nhóm của V1 thay `bi-folder` cố định; các icon mục con chấm công/tăng ca/quản trị đã đồng bộ. Đã build/test và append deployment audit theo quy trình hiện hữu (backup #1065), restart không cờ và xác nhận HTML thật. Không đổi quyền, kích hoạt/backfill lại hoặc tác động ISUP. Website đang chạy bình thường tại các URL bên dưới. Lần hậu kiểm giao diện mới nhất hoàn tất phần SuperAdmin/740 quyết định; kiểm tài khoản thường không chạy lại do cấu hình VerificationAccount không hợp lệ tại thời điểm này. Chi tiết và bằng chứng trong mục icon V1 mới nhất của AUTHORIZATION_V2_PROGRESS.md; các số liệu nghiệm thu đầy đủ bên dưới mô tả bản trước.

## Trạng thái mới nhất — đã nghiệm thu phục hồi sau restart, 04/12/2026

**Authorization V2 đang phục vụ trên HRM_DB. Blocker Login đã sửa và nghiệm thu.** Các mục “website dừng/chưa kích hoạt” bên dưới là lịch sử trước lần nghiệm thu này.

- Login/AccessDenied công khai chỉ khi có cả đăng ký Account/Public và AllowAnonymous hợp lệ; anti-forgery được giữ. Logout và ChangePassword vẫn có bảo vệ. Không có luồng khôi phục mật khẩu trong nguồn.
- Bản Release mới được triển khai bằng `--authorization-v2-update-binary`, có kiểm chứng source/assembly, compatibility catalog/schema/registry, bằng chứng test mới, admission/drain, backup **#1060** + VERIFYONLY và permit trong transaction. Không gọi activation hoặc backfill lại. Audit RuntimeBinaryDeployment nối hash publication; không sửa hàng RuntimeBundle gốc, không bỏ gate assembly.
- Hậu kiểm thật trước và sau restart đều **42 PASS**, 740/740 quyết định theo plan; Login đúng bằng SuperAdmin và tài khoản thường, Sidebar và các trang nhân sự/chấm công/đơn từ/công việc GET an toàn, quyền mặc định/vai trò/override/scope được đối chiếu, tài khoản thường không vào quản trị SuperAdmin. Cấu hình quyền và fingerprint legacy giữ nguyên.
- Fixture: Identity HTTP thật 46 PASS; binary deployment 24 PASS; permit/drain 42 PASS; hồi quy 393 + 66 + 114 + 130 PASS. Build Release 0 warning/error.
- Website đã restart **không cờ** từ PID 7944 sang 9364, tự phục hồi V2 bằng journal + deployment chain. Đang chạy tại **https://localhost:7189**; LAN **http://192.168.1.24:5057** đã GET Login=200. Không dừng ISUP Worker.

Bằng chứng cuối: `artifacts/authorization-v2-phase7/production-acceptance-after-restart.json`, Phase=DatabaseAndLoginReadOnlySmokePassed, AfterRestart=true. Đọc mục nghiệm thu mới nhất của AUTHORIZATION_V2_PROGRESS.md để xem hashes, chi tiết test và receipt deployment. Report activation cũ mô tả lần dừng trước khi sửa Login.

Vận hành thường ngày: dùng đúng Release đã được audit, khởi động không cờ activation/deployment. Trong Visual Studio chọn Release; không chạy thêm Debug/IIS hoặc một instance khác. Khi cập nhật binary lần sau, cần bằng chứng test và baseline publication trước đúng phiên bản, kiểm tương thích rồi append deployment audit qua service; không sửa hash bằng SQL. Các gate fail-closed vẫn còn nguyên.

Cache client cũ vẫn cần xóa trên từng browser/profile đã truy cập; xem hướng dẫn bên dưới. Không có thao tác tự purge client. Không commit/push, không restore, không xóa quyền cũ hoặc sửa workflow/chấm công.


## Trạng thái sau thao tác được xác nhận — 04/12/2026

**HRM_DB đã commit journal AuthorizationV2; website hiện đã dừng do lỗi smoke đăng nhập.** Mục tiền kiểm “chưa kích hoạt” bên dưới là lịch sử trước thao tác này.

Publisher đã tạo/VERIFY backupset **1044**, cài Identity guard và commit journal. SELECT-only xác minh 740/740 quyết định, cấu hình/policy=1 và fingerprint legacy không đổi; audit V2=2. Source/Release đúng bằng chứng trước chuyển, không sửa/rebuild DLL ứng dụng.

Trang Login trả 200 nhưng thiếu toàn bộ form/token: `AuthorizationV2TagHelper` suppress output khi state anonymous trước khi xét endpoint hạ tầng Account/Public. Công cụ hậu kiểm dừng trước POST đăng nhập. Theo chỉ dẫn của người dùng, đã dừng website Release, giữ journal/dữ liệu V2 và ISUP Worker nguyên trạng; không rollback, restore hoặc bypass guard. Chưa nghiệm thu restart hay các trang nghiệp vụ có đăng nhập. Cần sửa lỗi và nghiệm thu deployment/binding mới trước khi mở lại.

URL cấu hình: localhost HTTPS 7189 / HTTP 5057, LAN 192.168.1.24 cùng cổng; **hiện website không phục vụ**. Report: `artifacts/authorization-v2-phase7/production-activation.json`, Phase=Halted_LoginFormMissing. Chi tiết trong mục kích hoạt mới nhất của AUTHORIZATION_V2_PROGRESS.md. Không commit/push.

Cache client: trên Chrome/Edge mở trang đúng origin, nhấn Ctrl+Shift+Delete, chọn thời gian All time và chỉ chọn Cached images and files để xóa cache cũ; làm cho từng browser/profile đã truy cập, kể cả các origin localhost/LAN khác nhau. Dùng InPrivate/Incognito khi smoke lại. Chưa tuyên bố đã xóa cache client hoặc thu hồi bản tài liệu đã tải xuống.


Cập nhật 04/12/2026. **Hoàn thành phần kỹ thuật trong phạm vi single-instance Windows/Visual Studio; HRM_DB chưa kích hoạt.** Yêu cầu mới nhất là phải chờ người dùng xác nhận trước khi kích hoạt. Các câu cho phép kích hoạt ở phiên cũ không còn áp dụng.

## Môi trường và phạm vi

- Một website trên máy Hoang, chạy bằng Visual Studio; chưa có VPS/IIS/CDN trong topology được cung cấp. Profile `http`: cổng 5057; `https`: 7189 và 5057. LAN dùng 192.168.1.24.
- ISUP Worker là Generic Host độc lập. Không đưa worker hoặc minimal API/device intake vào drain, không start/stop worker, không thay credential/cấu hình thiết bị.
- Lần kiểm tra tiến trình cuối không thấy NhatTanHRM.exe, NhatTanHRM.ISUP.Worker.exe hoặc iisexpress.exe. Đây chỉ là quan sát tại thời điểm kiểm tra, không phải bằng chứng drain. Không dừng tiến trình nào.
- Không thêm transport điều khiển host, distributed coordinator hoặc hạ tầng VPS. `AuthorizationFleetFreezeV2` có sẵn được giữ lại; đường vận hành hiện tại chỉ dùng admission và drain của website duy nhất.

## Đường kích hoạt đã hoàn thiện

1. Website giữ file lease độc quyền `NhatTanHRM-Hoang-HRM_DB-website.lock` trong thư mục temp của tài khoản Windows, xuyên suốt vòng đời process. Process thứ hai chạy cùng tài khoản không được vào startup. Phạm vi này đúng với Visual Studio single-instance hiện tại; không tuyên bố bảo vệ nhiều Windows account/máy chủ hoặc binary cũ chưa có interlock.
2. Chỉ tham số dòng lệnh tường minh `--authorization-v2-activate` gọi publisher. Không có endpoint HTTP cấp permit, không đọc permit từ JSON, không tự kích hoạt bởi appsettings hay receipt. Tham số được tách khỏi cấu hình ứng dụng.
3. Đường chuẩn chạy trước khi website lắng nghe, seeder hoặc hosted service bắt đầu. Publisher vẫn lấy drain lease, chặn MVC và `/uploads`, chờ request hiện hữu kết thúc; phiên hủy/timeout tự resume. Nếu gọi từ công cụ nội bộ, phải ở ngoài request MVC đã được đếm để tránh chờ chính request đó.
4. Kiểm actor SuperAdmin duy nhất đang hợp lệ, review acknowledgement đúng plan/actor/toàn bộ IssueId; kiểm plan không còn delta ngoài phạm vi đã duyệt. Publisher tạo backup FULL COPY_ONLY/CHECKSUM/COMPRESSION vào file mới và RESTORE VERIFYONLY trong phiên freeze. Không dùng backup cũ làm permit kích hoạt.
5. Trong transaction Serializable và applock `AuthorizationV2.Configuration`, kiểm lại journal, plan, singleton, một role/scope, catalog/history, fingerprint legacy/V2 và policy version. Đối chiếu nội dung plan được chuẩn hóa thứ tự; fingerprint snapshot vẫn giữ nguyên để kiểm drift.
6. Issuer kiểm bằng chứng và cấp capability trong bộ nhớ gắn server/database, source/assembly/registry hash, version, hai fingerprint, backupset/path và operation ID. Publisher đọc lại binding rồi Consume một lần trước DDL/journal. Mọi lần thử sai cũng đốt permit.
7. Cài và kiểm Identity guard trong cùng transaction; ghi audit `RuntimeBundle` chứa binding rồi commit. Sau đó mở một bundle cho backend, Sidebar và ConfigurationWrites. Gate HRM_DB chỉ nhận runtime admission đã xác minh; flag test hoặc RuntimeBundle riêng lẻ không mở được production.
8. Khởi động lại đọc journal trước seeder, kiểm đúng Hoang/HRM_DB, registry/assembly, Identity guard và tài khoản/scope. Journal V2 hợp lệ phục hồi cả bundle, bỏ seeder legacy. Cấu hình Legacy trái journal, thiếu guard hoặc sai assembly bị chặn. Mismatch journal/runtime tiếp tục trả 503 cho MVC và upload.

Không chạy migration, không sửa nghiệp vụ/workflow/chấm công, không xóa schema/quyền cũ. Rollback transaction trước commit không để lại Identity DDL hoặc journal. Sau commit không restore toàn DB: giữ dữ liệu phát sinh. Đường rollback Legacy hiện có vẫn đòi parity và từ chối drift; publisher production mới chỉ hỗ trợ kích hoạt, không cung cấp nút quay Legacy bỏ qua các điều kiện đó.

## Kiểm thử đã đạt

| Bộ kiểm chứng | Kết quả |
| --- | --- |
| Solution Release | 0 warning, 0 error |
| Giai đoạn 8 SQL/HTTP toàn trình | 42 PASS |
| Permit | Drift từng trường, hết hạn/clock tương lai, burn-on-failure, replay, 32 tác vụ cạnh tranh |
| Drain | Chờ inflight, từ chối request mới, resume, dispose idempotent, timeout recovery |
| Hồi quy giai đoạn 7 | 393 PASS |
| Hồi quy quản trị giai đoạn 5 | 66 PASS |
| Hồi quy Sidebar/vai trò giai đoạn 6 | 114 PASS |
| Engine | 130 PASS |

42 kiểm tra mới bao gồm file lease giữa hai process, publisher đồng thời, khóa writer cấu hình, sai version/fingerprint, fault sau backup/permit/guard/journal, rollback DDL/audit, HTTP MVC/upload 503 khi freeze, intake ngoài drain, backend/Sidebar sau publish, POST cấu hình thật qua gate, replay, restart, journal sai assembly và guard bị disable. Gate HRM_DB dương tính được mô phỏng chỉ bằng tên kết nối và admission nội bộ trong test; không mở kết nối ghi HRM_DB.

Artifact cục bộ: `artifacts/authorization-v2-phase7/phase8-evidence.json`, `production-readiness.json`, `artifacts/phase8-build.txt`, `phase8-phase7-regression.txt`, `phase8-phase5-regression.txt`, `phase8-phase6-regression.txt`, `phase8-engine-regression.txt`. Fixture SQL dùng tên thử riêng, không dùng tài khoản/dữ liệu production, không chạy Program/seeder/worker hoặc gửi thông báo ra ngoài. Bằng chứng giai đoạn 8 được đối chiếu source/assembly/registry hiện tại trong tiền kiểm production; JSON không phải quyền kích hoạt.

## HRM_DB sau tiền kiểm

Mode `--production-readiness` chạy SELECT-only với interceptor chặn ghi, không tạo backup mới. Kết quả: không drift, dữ liệu trước/sau không đổi, PolicyVersion=1, audit V2=1, không cấu hình vi phạm, 55 dòng migration history. `TechnicalPreflightPassed=true`, `TestedBuildMatches=true`, `ProductionActivated=false`, `CanActivateProduction=false` trong report. Giá trị cuối vẫn false vì chưa có xác nhận vận hành và permit mới tại thời điểm chuyển.

Không gọi activation trên HRM_DB, không cài guard production, không DML/DDL, không sửa runtime config trên máy đang phục vụ, không dừng website/worker, không commit/push.

## Thao tác sau khi người dùng xác nhận

1. Dùng đúng source và bản Release đã kiểm thử; đóng website binary cũ nếu đang chạy, giữ ISUP Worker nguyên trạng. Khóa admission mới không thể ngăn một binary cũ vốn chưa có interlock. Không chạy hai instance hoặc đổi sang IIS/VPS trong quy trình này.
2. Trong Visual Studio chọn Release và profile hiện tại, thêm `--authorization-v2-activate` vào Application arguments cho đúng một lần chạy. Hoặc chạy từ thư mục repo:

   ```powershell
   dotnet run --project src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-build --no-restore --launch-profile https -- --authorization-v2-activate
   ```

   **Chưa chạy lệnh này khi chưa được xác nhận.** Giữ RuntimeBundle không đặt trước khi kích hoạt; không bật ba flag thành phần. Source root và plan/acknowledgement lấy từ workspace hiện tại. Startup sẽ từ chối nếu thiếu bằng chứng hoặc có drift; không tự acknowledge issue hay backfill lại.
3. Sau lần thành công, bỏ tham số kích hoạt khỏi lần chạy sau. Journal tự phục hồi V2; không cần ghi cờ appsettings. Không đổi sang binary Debug hoặc rebuild source khác sau cutover mà chưa có quy trình deployment được kiểm chứng: journal khóa assembly hiện hành.
4. Đăng nhập bằng phiên trình duyệt sạch, kiểm quyền cá nhân/quản lý, Sidebar, GET đơn/công việc/chấm công và tệp của đúng tài khoản. Không duyệt đơn, ghi chấm công, gọi thiết bị hoặc phát thông báo thật để smoke test.
5. Cache tài liệu đã được browser tải công khai từ trước không thể bị thu hồi chỉ bằng header no-store. Cần xóa cache origin cũ trên các client đã truy cập; xác nhận việc này với người vận hành trước mở sử dụng. Phiên mới sẽ nhận bảo vệ upload/no-store. Không tuyên bố đã purge cache client từ phiên tiền kiểm này.
6. Nếu journal đã commit nhưng startup/smoke lỗi, giữ fail-closed và kiểm tra journal/guard/binary. Không bật Legacy thủ công, không restore backup toàn HRM_DB, không xóa dữ liệu V2 hoặc giao dịch phát sinh.

Phần triển khai/kiểm thử đã hoàn thành trong phạm vi hiện tại. Việc còn chờ người dùng là xác nhận kích hoạt, phối hợp lần chạy website với bản đã kiểm thử và xác nhận xử lý cache client cũ. Các bước backup/verify/drift/guard/publish tại thời điểm kích hoạt đã nằm trong publisher, không yêu cầu xây thêm hạ tầng.