# Thiết kế phát hành phần mềm sau Authorization V2 Phase 9

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


**Cập nhật sau phê duyệt:** hướng thiết kế đã được người dùng phê duyệt và triển khai theo bản giản lược, tái sử dụng audit/Identity/guards/backup/admission V2; chưa triển khai production. Xem [nghiệm thu thực tế](SOFTWARE_RELEASE_ACCEPTANCE_20261204.md) và [runbook/cách dùng workflow](SOFTWARE_RELEASE_RUNBOOK.md). Các phần bên dưới giữ lại để giải thích thiết kế ban đầu, không phải mọi tên/thành phần dự kiến đều được tạo thành tầng riêng.

Implementation chỉ có hai thành phần core, CLI và PowerShell; release ledger dùng AuthV2AuditLogs sẵn có thay vì bảng/hệ quyền mới. Có trigger append-only bootstrap sau backup, không migration cleanup. Development chỉ dùng database riêng, không cần package; production dùng machine trust anchor cố định. 40 release assertions, 13 published-package assertions và các hồi quy liên quan đã PASS; chi tiết/số tổng xem báo cáo. HRM_DB chỉ đọc history/schema để chuẩn bị, chưa apply/bật flag/cài hosting/trust production, không sửa Worker/journal/hash.

## 1. Nguyên nhân binary mới bị từ chối

`AuthorizationProductionStateV2.RestoreCoreAsync` dựng publication qua `AuthorizationCutoverOperationsV2.CurrentAsync`, kiểm server/database, Identity guards, cleanup/archive, registry, activation và tài khoản. Cuối cùng so SHA-256 của `NhatTanHRM.dll` đang chạy với `publication.Activation.AssemblyHash`. Release không có ngoại lệ Debug/Development. Vì sửa mã làm thay đổi DLL, bản mới bị từ chối dù các quyền vẫn đúng và registry không đổi. Đây là ràng buộc chủ ý, không phải lỗi cần bỏ gate.

Publication hiện bắt đầu ở `RuntimeBundle`, đọc nối tiếp `RuntimeBinaryDeployment` và `RuntimeCleanupDeployment`. `AuthorizationBinaryDeploymentV2` hiện chỉ là bộ đọc tương thích journal Phase 8; không có writer phát hành mới. `Apply` cho phép thay SourceHash/AssemblyHash nhưng buộc các trường activation còn lại giữ nguyên. Writer cleanup chỉ chấp nhận đúng một migration `LegacyAuthorizationCleanup`, permit và bằng chứng cleanup; không phù hợp với lần phát hành sau cleanup, nhất là khi có migration nghiệp vụ mới.

Bằng chứng đã có: gate review trên clone hậu cleanup từ chối đúng AssemblyHash, registry khớp, audit/journal không đổi. Không suy luận trạng thái HRM_DB hiện tại từ artifact cũ; không truy cập production trong lượt thiết kế này.

## 2. Quyết định đề xuất

Giữ nguyên gate hiện tại cho publication lịch sử. Thêm **giao thức release phiên bản mới, ghi nối tiếp**, dành cho DB đã hậu cleanup. Mỗi release hoặc rollback tạo sự kiện mới, không sửa receipt trước đó. Startup chỉ nhận binary khớp release đã commit và đã được kiểm toàn chuỗi.

Tách phát hành phần mềm khỏi thay đổi chính sách phân quyền. Release thông thường phải giữ nguyên permission catalog/IDs/dependencies, cấu hình quyền/scope/PolicyVersion, Identity membership và kết quả quyết định quyền tại thời điểm maintenance. Nếu thay đổi các contract này, dừng quy trình release thường và yêu cầu đề án migration phân quyền riêng. Không coi đổi registry là tự động tương thích: phải review toàn bộ diff endpoint/verb/resource resolution, kiểm phân quyền âm và ghi hash được duyệt.

Hỗ trợ hai loại phát hành:

| Loại | Schema | Điều kiện |
|---|---|---|
| BinaryOnly | Không DDL | Không có migration chưa review; schema fingerprint và quyền trước/sau bằng nhau |
| ApplicationSchema | Chỉ các migration nghiệp vụ được duyệt đích danh | Exact IDs + hash SQL + schema trước/sau + chứng minh dữ liệu quyền không đổi; không chạy chuỗi migration pending chung |

Đối với module workflow hiện tại, hai migration phòng ban/audit chỉ là ứng viên của loại ApplicationSchema sau rehearsal từ backup đúng schema/history; không tự áp dụng từ thiết kế này.

## 3. Các thành phần dự kiến

Tên sau là hợp đồng thiết kế, chưa phải API/lệnh đã tồn tại.

| Thành phần | Trách nhiệm |
|---|---|
| `ReleaseManifestV1` | ReleaseId, version, SourceHash, SHA-256 của từng tệp trong package, PackageHash, entry assembly, runtime/dependency contract, registry/catalog hash, danh sách migration và hash SQL, schema hỗ trợ, config/file format tương thích, rollback target |
| `ReleaseEvidenceV1` | Hash manifest; hash publication tiền nhiệm; database/server; fingerprint cấu hình/PolicyVersion/quyết định quyền; schema/history trước/sau; kết quả suite + thời điểm + runner hash; backup/restore proof; failpoint/restart/rollback proof |
| `ReleaseApprovalV1` | Phê duyệt cụ thể manifest/evidence/predecessor/database/operation/expiry; ký bằng khóa phát hành ngoài package; không nhận tên actor tùy ý từ CLI làm xác thực |
| `SoftwareReleaseJournalV1` | Bản ghi append-only: generation, operation ID, previous receipt hash, loại Release/Rollback, manifest/evidence/approval hash, backup receipt, trạng thái commit và actor đã xác thực |
| `ReleaseCoordinatorV1` | Maintenance lease, drain, backup, đối chiếu lại predecessor/config, permit một lần, DDL allowlist nếu có, append receipt, kiểm restart và recovery |
| Startup release verifier | Kiểm chuỗi lịch sử cũ, cleanup/archive/Identity guards, chữ ký/phê duyệt release mới, schema contract và package trên đĩa; chỉ sau đó mở admission |

Package hash phủ DLL phụ thuộc, deps/runtimeconfig, Razor compiled/static assets/scripts có thể ảnh hưởng UI và deployment config template. Secrets, upload và dữ liệu runtime nằm ngoài package nhưng có policy backup/ACL riêng. Không chỉ băm một DLL rồi cho phép thay tệp phụ hoặc config để vượt gate. Hash dùng chuẩn serialization/version cố định, thứ tự tệp cố định, đường dẫn chuẩn hóa; từ chối path traversal, file thừa hoặc symlink ra ngoài package.

Manifest và evidence ký bằng khóa phát hành được pin trong trust store độc lập, có ACL. Trust store không nằm trong candidate package để candidate tự thay khóa tin cậy. Phê duyệt của operator được xác thực qua kênh quản trị đã triển khai và kiểm quyền SuperAdmin hiện hành; ghi actor thật vào audit. Cách lưu khóa/cấp quyền ký là quyết định cần duyệt khi triển khai. Khóa rotation/revocation cần sự kiện riêng có chữ ký khóa tin cậy đang có; không cho package tự khai báo khóa mới. Chữ ký không thay thế quyền SQL/OS: tài khoản có toàn quyền OS/DB vẫn là trust boundary, cần tách quyền và lưu receipt ra kho bất biến độc lập.

## 4. Bootstrap lần đầu sau Phase 9

Không có đường bootstrap bằng cách tạm bỏ so hash để mở website mới. Dùng maintenance coordinator độc lập, có chữ ký được duyệt và danh tính operator, chạy trước khi website phục vụ. Coordinator không mở route MVC, không chạy seeder, không gọi startup thường của candidate.

Coordinator phải tự thực hiện các kiểm chứng tương đương/khắt khe hơn gate cũ: server/database pin, journal publication hợp lệ, cleanup history/archive/checksum/immutable trigger, Identity guards, singleton SuperAdmin, account membership/scope; kiểm package cũ và publication đang active, bằng chứng release, backup. Hash candidate khác hash cũ là điều kiện dự kiến của thao tác phát hành có phê duyệt, không phải lý do cho phép website candidate tự mở.

Nếu cần bảng ledger mới, bootstrap schema được tách thành DDL nhỏ, exact hash, review riêng và có backup/restore/rehearsal. Append một sự kiện gốc release mới neo vào **hash publication hậu cleanup đã xác minh**; không thay RuntimeBundle hay RuntimeCleanupDeployment cũ. Khóa journal/trigger mới không được làm mất quyền đọc chuỗi cũ.

Website binary mới hiểu ledger chỉ được mở sau receipt hợp lệ. Website binary cũ không hiểu ledger sẽ tiếp tục đọc activation cũ; vì vậy deployment supervisor phải chặn khởi động bản cũ bằng service path/ACL/active-slot độc quyền. Không được chỉ dựa vào startup của binary cũ để thực thi contract mà bản cũ chưa biết. Rollback về bản trước bootstrap phải đi qua coordinator, có maintenance và bằng chứng riêng, không chạy file cũ bằng tay.

## 5. Quy trình release lâu dài

1. **Đóng gói bất biến:** build một lần, tạo manifest và ký package; test và deploy cùng byte, không build lại sau nghiệm thu. Review diff source, dependency, registry và migration; lưu bản cũ nguyên vẹn.
2. **Rehearsal database riêng:** restore backup được phép vào tên allowlist trước mọi kết nối. Giữ nguyên bản sao bằng chứng journal, không chỉnh hash. Chỉ đọc nguồn production nếu sau này được cho phép; trong giai đoạn triển khai thiết kế dùng backup có sẵn/test DB riêng. Binding vận chuyển cho test nằm trong receipt test riêng, chỉ được test verifier nhận, không sửa chuỗi audit nguồn và không hợp lệ trên HRM_DB.
3. **Kiểm thử:** quyền hiện hành tất cả tài khoản, ownership/resource/scope, workflow/legacy không snapshot, notification, file, CSRF, gate âm, restart, migration up và compatibility rollback, fault injection. Phân biệt test metadata với PWA/push thiết bị thật.
4. **Phê duyệt:** ký manifest/evidence và kế hoạch rollback cụ thể. Đề xuất thời hạn 2 giờ cho evidence phụ thuộc trạng thái DB; báo cáo chức năng theo package bất biến không cần chạy lại vì chờ đồng hồ. Nếu quyền/journal/schema thay đổi, phải tái kiểm/rebind bằng chứng và xin phê duyệt đúng trạng thái mới.
5. **Maintenance:** supervisor ngăn auto-restart và truy cập; kiểm một website instance đã được xác minh, freeze và drain request đang chạy. Lấy lease OS độc quyền và khóa release DB theo server/database; chưa hỗ trợ cluster thì fail closed khi phát hiện instance thứ hai. Không dừng/sửa Worker.
6. **Backup nhất quán theo phạm vi:** tạo SQL COPY_ONLY có CHECKSUM, lưu backup_set_id, kiểm VERIFYONLY và restore thử; chụp package/config và file uploads/PrivateUploads có manifest/ACL. VERIFYONLY một mình không đủ. Ghi checkpoint và phạm vi writer vẫn hoạt động; không coi backup SQL+file là snapshot nguyên tử nếu còn writer.
7. **Kiểm lại ngay trước commit:** predecessor/hash/generation chưa đổi; cấu hình quyền/PolicyVersion/decision hash/schema/history vẫn đúng baseline; approval chưa hết hạn; actor còn quyền; package chưa đổi. Permit một lần gắn operation ID, exact DB/package/migration/predecessor; replay hoặc evidence stale phải bị chặn.
8. **Stage và commit:** stage package ở thư mục version mới; giữ maintenance. Trong transaction Serializable + khóa DB, chạy đúng DDL allowlist, kiểm hậu điều kiện, thêm release receipt/audit và generation mới; không UPDATE/DELETE journal cũ. Không gọi seeder, backfill hay cleanup. Không thay grant/scope như tác dụng phụ của release.
9. **Chuyển active slot:** sau DB commit, supervisor chuyển đường dẫn sang package đã commit; candidate startup xác minh toàn chuỗi + package + schema + account guards. Chỉ mở traffic khi startup và smoke test đạt; thất bại giữ maintenance và chuyển recovery có kiểm chứng.
10. **Đóng release:** append kết quả health/restart, ghi external evidence, lưu bản cũ và backup theo retention được duyệt. Không dùng TTL của approval như hạn hoạt động của release đã commit; startup về sau vẫn được xác minh khi approval hợp lệ tại thời điểm commit.

Giới hạn quan trọng khi Worker vẫn chạy: lease/drain hiện chỉ phủ website. Release không thể tuyên bố toàn DB đứng yên; dùng fingerprint theo bảng/quyền/history cần bảo vệ thay vì so tổng dữ liệu chấm công. Migration đụng bảng Worker ghi hoặc file có writer ngoài website phải bị từ chối cho đến khi có kế hoạch writer coordination riêng được duyệt. SQL backup online nhất quán ở SQL, nhưng phục hồi toàn DB có thể mất chấm công phát sinh sau backup; RPO này phải được phê duyệt riêng, không tự dừng Worker để né điều kiện.

## 6. Atomicity, recovery và rollback

SQL transaction không bao trùm chuyển thư mục/file. Supervisor giữ maintenance độc lập với vòng đời process. Lưu state machine bền vững gắn operation ID: Prepared → BackupVerified → DatabaseCommitted → FilesActivated → Healthy. Trạng thái stage cục bộ không phải nguồn cấp quyền; chỉ receipt DB đã commit mới quyết định binary được phép chạy.

| Lỗi | Recovery bắt buộc |
|---|---|
| Trước DB commit | Rollback transaction, giữ publication cũ; chỉ mở bản cũ sau khi xác minh package/schema cũ còn tương thích |
| Sau DB commit, trước đổi slot | Giữ maintenance; tiếp tục slot candidate khớp receipt hoặc chạy rollback coordinator; không tự chạy binary cũ trái receipt |
| Sau đổi slot, trước Healthy | Candidate phục hồi bằng cùng receipt nếu package/schema đạt; health fail thì append rollback mới đã kiểm |
| Crash/retry hoặc hai coordinator | So operation ID/generation/predecessor; một lần commit; retry chỉ phục hồi đúng operation, không tạo receipt trùng |

**Rollback binary thường:** append receipt Rollback mới, generation tăng, tham chiếu release đích và hash package cũ; kiểm tương thích với **schema và quyền hiện tại**, không phục hồi quyền về thời điểm backup, không xóa release lỗi. Tái kiểm signer, account guards, audit chain và registry; sau đó đổi slot trong maintenance. Không tự chạy Down migration nghiệp vụ. Nếu schema không hỗ trợ binary cũ thì rollback binary bị chặn và chọn forward-fix.

**Disaster recovery:** khôi phục SQL/file/package đồng bộ từ backup đã restore-test là quy trình riêng, cần phê duyệt phạm vi dữ liệu mất và RPO/RTO. Bản restore đương nhiên không chứa các giao dịch phát sinh sau backup; không hứa bảo toàn chúng bằng cách sửa receipt. Lưu ledger/evidence/audit tail vào kho bất biến ngoài DB trước phục hồi khi còn đọc được; ghi sự kiện recovery nối tiếp có neo từ backup và receipt ngoài DB qua verifier được review, đối chiếu/replay dữ liệu sau backup chỉ bằng cơ chế hợp lệ riêng. Không merge audit bằng UPDATE hash thủ công. Không tự động restore toàn DB chỉ vì smoke test thất bại.

Mục tiêu vận hành đề xuất cho binary-only là rollback không mất dữ liệu nghiệp vụ (RPO=0); RTO phải đo trong rehearsal rồi chốt. RPO/RTO cho schema release và disaster recovery phải được phê duyệt theo kết quả thật, không tự gán cam kết.

## 7. Ma trận nghiệm thu trước khi cho phép production

- Binary A → B → C, restart mỗi bước; binary-only nhiều lần, không chạy cleanup; journal cũ và mọi audit prefix bất biến.
- Package/script/dependency/config sai hash, registry/catalog ngoài contract, signer lạ, chữ ký sửa, approval hết hạn lúc commit, replay, operation trùng, sai DB/server, predecessor/config stale đều bị chặn.
- Release không sửa role/grant/default/override/scope/PolicyVersion, mọi quyết định quyền và metadata Identity bảo vệ; quyền hợp lệ thay đổi sau release vẫn hoạt động khi restart, không pin nhầm policy ở thời điểm cũ.
- SQL migration đúng IDs/hash; migration thiếu/thừa/cleanup/DDL ngoài allowlist bị chặn; history/schema hậu kiểm đúng. Workflow hai migration giữ data, system audit không downgrade sai.
- Backup checksum, restore SQL+files test, backup giả/sai DB/không có receipt bị chặn; mất file sau restore và package không khớp bị chặn.
- Race hai release, release/config update, release/HTTP đang chạy; drain timeout; process khác account/machine; writer ngoài website. Không tuyên bố hỗ trợ multi-instance từ lease file local hiện tại.
- Fault injection ở mọi state và trước/sau commit; retry sau kill; không mở traffic với cặp DLL/schema/receipt sai; rollback append-only; rollback về package bị revoke/không tương thích bị chặn.
- Boot lần đầu sau Phase9; không có ledger mới thì gate cũ vẫn fail closed; binary cũ không thể được supervisor chạy ngoài quy trình sau bootstrap; không cho marker test mở HRM_DB.
- Tests, evidence và release receipt chứa cùng package hash; bản copy database test được allowlist trước khi mở kết nối; không truy cập HRM_DB khi chạy nghiệm thu.

## 8. Phạm vi xin phê duyệt và lộ trình

Đề xuất phê duyệt thiết kế **release ledger append-only + manifest ký + maintenance coordinator độc lập + gate verifier phiên bản mới**, hỗ trợ BinaryOnly và ApplicationSchema theo allowlist. Mọi production apply vẫn là bước phê duyệt riêng sau khi có artifact review được.

Sau khi duyệt thiết kế mới được triển khai theo ba bước: (1) contract/verifier + tests offline và ledger test-only; (2) coordinator/backup/restart/rollback/fault injection trên DB riêng, không HRM_DB; (3) tổng hợp evidence/package/bootstrap runbook để người dùng duyệt triển khai production. Không phục hồi V1 hay tái dùng writer cleanup.

Các lựa chọn cần chốt trước code: nơi giữ khóa/trust store và ai được ký; kênh xác thực operator; cơ chế supervisor/active-slot trên máy hiện tại; storage/retention cho backup và evidence bất biến; RTO mục tiêu và giới hạn downtime. Có thể triển khai prototype chỉ test sau khi duyệt thiết kế tổng thể, nhưng không tự suy diễn phê duyệt production từ phê duyệt prototype.
