# Kết quả triển khai ngày 14/12/2026

## Giao diện công khai Nhật Tân Signature

Đã bổ sung thiết kế sang trọng cho toàn bộ website công khai: bộ nhận diện ivory/xanh trầm/đỏ/champagne, font Noto Serif tiếng Việt tự phục vụ, ảnh ý tưởng WebP, Header/Footer, danh sách, chi tiết, liên hệ và trang lỗi. Trang chủ VI/EN lưu thành bản nháp Visual Builder, có mẫu tái sử dụng; chưa xuất bản thay trang chủ đang hoạt động. Nội dung cũ giữ Header/Footer chung mặc định; thiết kế toàn trang có thể dùng Header/Footer riêng.

Debug/Release 0 lỗi, 0 cảnh báo; 118 kiểm tra offline, 185 điều kiện giao diện Signature và 290 kiểm tra hồi quy website/CMS đạt. Báo cáo giao diện, đường dẫn xem trước, nguồn ảnh/prompt và kết quả trình duyệt ở [SIGNATURE_DESIGN.md](SIGNATURE_DESIGN.md). Chỉ WEBSITE_DB local; không schema/migration/seed, Git hoặc production deployment.

## Cập nhật mới nhất: Visual Page Builder và cấu trúc workspace

Đã rà soát lại toàn bộ **38 thành phần, 12 mẫu ở VI/EN**: **62 trường hợp, 186 khung nhìn**, tổng **683 điều kiện trình duyệt đạt**, không ghi nhận lỗi JavaScript/CSP. Các thành phần lồng trong mẫu mới chèn mặc định tự do và giữ vị trí ban đầu. Sửa ảnh mới đôi khi có khung 0px khi tải chậm, menu nhúng tràn mobile và trường X/Y bị cập nhật khi đang nhập. Save/preview chờ bố cục hoàn tất.

Sửa bản đồ nhập link Google Maps: nhận địa chỉ, link địa điểm, link rút gọn và mã nhúng; giữ đúng vị trí/tọa độ khi lưu/mở lại, resize và public. Đã kiểm tra Google Maps thật với **link đang có trong CMS local**, ảnh hiển thị ghim Nhật Tân; không sửa nội dung thật. Offline hiện **116 điều kiện**, hồi quy CMS/website **290**, SQL **13** và qua restart **16 trình duyệt + 8 SQL/dọn fixture** đều đạt. Debug/Release 0 lỗi, 0 cảnh báo. Không migrate/seed, không Git hoặc production deployment.

Bằng chứng cập nhật: [báo cáo](VISUAL_BUILDER_STATUS.md), [186 ảnh theo danh mục](../artifacts/visual-builder/catalogue/README.md), [bản đồ thật](../artifacts/visual-builder/google-map-live.png). Các số lượng phía dưới là lịch sử các mốc trước.

Hoàn tất đợt tinh chỉnh editor: tám tay nắm kéo giãn; thành phần mới chèn/drag mặc định tự do; khối chứa tăng chiều cao theo nội dung kéo giãn; giữ chế độ của nội dung đã lưu. Thẻ mới rộng 360px và dùng ảnh giữ chỗ trung tính; thẻ cũ dùng logo tự sinh được thay trong editor trước khi người dùng lưu. Bảng màu neo theo ô chọn, theo panel khi cuộn và nằm trong viewport sau resize. Có sáu mẫu gradient, hai màu tùy chọn, góc chuyển, tuyến tính/tỏa tròn, bỏ gradient. Bộ Visual Builder đạt **160 điều kiện**, không có lỗi JavaScript/CSP ghi nhận; kiểm tra kéo giãn, Undo/Redo, lưu/mở lại, placeholder, palette và gradient qua backend. Debug/Release 0 lỗi, 0 cảnh báo; bản local đã mở lại. Không thay đổi schema, không migrate/seed, không Git hoặc production deployment.

Bổ sung **Di chuyển tự do** theo yêu cầu: kéo hai chiều, chồng lớp, X/Y, đưa trước/sau và trở về bố cục thường. Mặc định tự xếp dọc trên màn hình 768px trở xuống, có thể tắt theo thành phần. Đã kiểm tra lưu/mở lại, preview/public và mobile; bộ Visual Builder hiện đạt **139 điều kiện**. Build Debug/Release 0 lỗi, 0 cảnh báo. Bản local đã được mở lại, không thay đổi schema/database hoặc triển khai production.

Sửa bổ sung hover trong Studio: lớp đánh dấu dùng nền trong suốt, không tô đỏ che nội dung. Đã tái hiện và kiểm tra chữ/ảnh/section cùng thao tác chọn; bộ Visual Builder hiện đạt **119 điều kiện**, không ghi nhận lỗi JavaScript/CSP.

Đã triển khai Nhật Tân Studio dùng GrapesJS Core 0.23.9: 38 thành phần, 12 mẫu, ảnh thumbnail/upload, cây cấu trúc lồng nhau, dữ liệu động, VI/EN, Header/Footer, menu kéo thả và Global Styles. Có autosave, lịch sử, preview Desktop/Tablet/Mobile, so sánh và áp dụng đúng snapshot với kiểm tra phiên bản/hash. Nháp không thay đổi public; quyền xuất bản kiểm riêng tại backend.

Mã web chuyển vào `src/NhatTanWebsite.Web/`, giữ assembly, user-secrets và App_Data. Root có solution, tests, docs, tools, scripts, deployment, artifacts và logs theo cấu trúc yêu cầu. Tất cả test vẫn trong `tests/NhatTanWebsite.Tests.csproj`.

Nghiệm thu cuối: Debug/Release **0 lỗi, 0 cảnh báo**; **104 kiểm tra offline**, **115 điều kiện Visual Builder trên Edge**, **13 kiểm tra SQL Server**, **16 điều kiện trình duyệt + 8 kiểm tra SQL/dọn fixture qua restart WEBSITE_DB** đều đạt. Hồi quy CMS/website hiện có đạt 290 điều kiện trong đợt nâng cấp. Không thay đổi schema hoặc áp migration, không chuyển đổi/xuất bản hàng loạt nội dung thật, không Git hay production deployment.

Xem [báo cáo nghiệm thu và ảnh](VISUAL_BUILDER_STATUS.md), [hướng dẫn Studio](VISUAL_PAGE_BUILDER.md). Các phần dưới là lịch sử triển khai và có số lượng kiểm thử của từng thời điểm trước đó.

Mã nguồn ứng dụng mới nằm toàn bộ trong `NhatTanWebsite/`, có project và solution riêng. Không sửa mã nguồn, migration, cấu hình hoặc dữ liệu HRM. Chưa commit/push và chưa triển khai VPS. Đã kiểm thử offline và **đạt 13/13 kiểm tra SQL Server thật trên WEBSITE_DB local**, theo đầu ra người dùng cung cấp khi chạy bằng tài khoản Windows của họ. Đã nghiệm thu CMS trên WEBSITE_DB local qua khởi động lại web: 23 kiểm tra trình duyệt và 7 kiểm tra SQL/dọn fixture đạt. Đã tạo và xác nhận đăng nhập tài khoản SuperAdmin local. Chưa nghiệm thu Ubuntu runtime.

## Kết quả theo giai đoạn

| Giai đoạn | Đã triển khai | Kiểm chứng / phần chờ |
| --- | --- | --- |
| 1. Nền tảng | MVC net10.0, EF Core 10, Identity, WEBSITE_DB guard, phân quyền module/thao tác, audit, 3 migration SQL Server | Debug/Release đạt 0 lỗi, 0 cảnh báo. 71 kiểm tra offline đạt. Model khớp migration. WEBSITE_DB local kết nối thành công, không còn migration chờ; 13/13 kiểm tra SQL thật đạt theo đầu ra người dùng cung cấp. |
| 2. CMS và Section Builder | CRUD nội dung, rich text được làm sạch, slug, draft/public/scheduled snapshot, 15 template, nhân bản/ẩn/hiện, kéo thả bằng tay nắm và nút ↑ ↓, preview desktop/mobile, lịch sử và khôi phục cả slug | Playwright xác nhận các luồng chính, kéo thả thực tế, preview iframe có tải nội dung nháp, khôi phục, ẩn/lưu trữ, trùng slug và quyền xuất bản. |
| 3. Website và các module | Trang công khai, thương hiệu/lĩnh vực, tin tức, tuyển dụng/ứng tuyển/CV, liên hệ, Media Library, VI/EN, menu/footer, SEO/redirect và tài khoản | Các luồng chính chạy với dữ liệu tạm trong InMemory. Form, ảnh WebP/crop/delete, CV riêng, lọc/phân trang, cấp quyền Editor, chuyển ngôn ngữ, redirect 301 và rate limit đã được kiểm tra. Dữ liệu chính thức chưa được cung cấp. |
| 4. Giao diện, tài liệu và Linux | CSS thương hiệu, desktop/tablet/mobile, README, hướng dẫn CMS, kiến trúc, Ubuntu/Nginx/systemd | 290 kiểm tra Playwright đạt; 94 ảnh chụp. Publish linux-x64 thành công, chưa chạy host/native image processing trực tiếp trên Ubuntu. |

## Kết quả kiểm thử

- Build solution Debug: **0 lỗi, 0 cảnh báo**.
- Build solution Release: **0 lỗi, 0 cảnh báo**.
- Console tests: **71/71**, không truy cập SQL Server. Bao gồm database guard từ chối HRM_DB, slug tiếng Việt, XSS/URL allowlist, kiểm tra section, nháp/xuất bản/hẹn giờ/khôi phục, concurrency, cache, URL/ngày công khai, độc lập bản dịch và phân quyền.
- SQL Server local: **13/13**, theo kết quả người dùng cung cấp. Windows Authentication kết nối WEBSITE_DB thành công; không còn migration chờ. Chi tiết phạm vi kiểm thử ở cuối báo cáo.
- Playwright với Microsoft Edge headless: **290 điều kiện kiểm tra đạt**, không có lỗi JavaScript hoặc vi phạm CSP được ghi nhận.
- **31 trang/biến thể** tại 1440px, 768px, 390px; kiểm HTTP status và tràn ngang cho từng trang. 93 ảnh trang cộng 1 ảnh drawer mobile = **94 ảnh**. Các kiểm tra này là điều kiện/khẳng định trong một bộ nghiệm thu, không phải 290 kịch bản nghiệp vụ độc lập.
- Đã xem trực tiếp các ảnh đại diện của trang chủ desktop/mobile, dashboard mobile, Section Builder, liên hệ tiếng Anh và quản lý bản dịch tablet. Không phát hiện vấn đề còn lại trong các ảnh đại diện này.
- Ba migration: `20261214060350_InitialWebsite`, `20261214061133_AddDraftSlugConstraints`, `20261214062741_AddRevisionSlugs`. `has-pending-model-changes` không có thay đổi. Đã tạo script idempotent tại `artifacts/website-migrations.sql`. Người dùng xác nhận WEBSITE_DB local không còn migration chờ; không suy ra đã thực thi chính script này.
- EF CLI trên máy là 10.0.0, thấp hơn thư viện 10.0.16 nên lệnh EF có thông báo khuyến nghị cập nhật công cụ. Build Debug/Release không có cảnh báo.
- `dotnet publish -c Release -r linux-x64 --self-contained false` thành công vào `artifacts/publish-linux`. Không dùng lệnh triển khai production.

Kết quả chi tiết: [browser results](../artifacts/browser/results.json), [unit results](../artifacts/unit-results.txt). Ảnh ví dụ: [trang chủ desktop](../artifacts/browser/home-1440.png), [trang chủ mobile](../artifacts/browser/home-390.png), [Section Builder](../artifacts/browser/builder-1440.png), [liên hệ tiếng Anh](../artifacts/browser/contact-en-1440.png). Tất cả artifacts được gitignore.

## Các lỗi đã sửa trong quá trình kiểm tra

1. Vùng xử lý status code làm yêu cầu POST thiếu CSRF bị trả sai mã HTTP: đã giữ đúng 400.
2. Slug và ngày công khai có thể thay đổi khi chỉ lưu nháp: đã tách DraftSlug/PublishedAt và snapshot hẹn giờ.
3. Đặt lịch mới sau khi lịch trước đã đến hạn có thể làm nội dung quay về bản công khai cũ: đã giữ snapshot đến hạn làm bản nền.
4. Lịch sử cần bao gồm nội dung ban đầu và slug: bootstrap/publish có revision và restore phục hồi slug vào nháp.
5. Thao tác kéo thả khó ổn định khi bắt đầu từ tiêu đề khối: đã bổ sung tay nắm kéo riêng và kiểm tra bằng thao tác chuột. Bộ kiểm thử giữ hai khối nguồn/đích cùng vùng nhìn để tránh công cụ tự cuộn làm lệch tọa độ.
6. Vùng báo lỗi rỗng tạo dấu chấm thừa và inline style xung đột CSP: đã thay bằng partial chỉ render khi có lỗi.
7. Preview iframe cần được CSP cho phép tải cùng origin: đã thêm `'self'` vào frame-src và xác nhận nội dung nháp thực sự tải trong khung mobile.

## Phần còn chờ để nghiệm thu đầy đủ

1. **Nghiệm thu web trên WEBSITE_DB local**. Kết nối Windows Authentication và trạng thái không còn migration chờ đã được xác nhận bằng tài khoản người dùng. Bộ kiểm thử SQL thật đạt 13/13 (chi tiết bên dưới). Đã xác nhận đăng nhập CMS bằng tài khoản tạm có quyền pages, thao tác trình duyệt và dữ liệu còn nguyên qua restart tiến trình web thật (chi tiết phiên mới bên dưới). Tài khoản tạm đã được dọn; đã tạo tài khoản SuperAdmin local qua CLI và xác nhận đăng nhập, còn nghiệm thu các module khác trên SQL local.
2. **Chạy thử trên Ubuntu thực tế**, gồm native SkiaSharp, quyền DataRoot, service user, HTTPS/Nginx và tải CV sau restart. Hiện mới xác nhận cross-publish.
3. **Nội dung và tài sản chính thức**: logo, ảnh/video, thông tin doanh nghiệp, lịch sử/lãnh đạo/thành tựu, thương hiệu/địa chỉ/liên hệ và bản dịch chính thức. Hệ thống khởi tạo placeholder ở trạng thái nháp; dữ liệu xuất bản trong ảnh chụp chỉ là fixture kiểm thử đã ghi nhãn.
4. **Phạm vi kỹ thuật hiện tại**: thư mục ảnh là nhãn phẳng; cắt ảnh theo vùng giữa bằng rộng/cao; chưa có UI kéo vùng cắt, SMTP/ATS hoặc bộ quét malware CV. Cache/rate limit dành cho một instance. Chưa có bộ quản lý consent cookie. Đây không phải kết quả kiểm thử xâm nhập hay thử tải quy mô production.

## Sự cố SQL Server local đã xử lý theo yêu cầu bổ sung

Nhật ký Windows ghi SQL Server không bind được `172.26.32.1:1433` (error 26024/17182, 0x2741), khiến MSSQLSERVER dừng và SSMS báo Named Pipes 40/Error 2. Sau khi người dùng yêu cầu thay đổi, chỉ tắt `Enabled` của TCP IP13 cũ, giữ loopback `127.0.0.1:1433` và khởi động dịch vụ qua UAC. Kết quả: **MSSQLSERVER Running, TCP localhost:1433 kết nối được**. Không mở Listen All/LAN, không khởi động ISUP Worker, không chạy câu lệnh SQL hay sửa dữ liệu. Chưa kiểm chứng đăng nhập SQL/SSMS bằng tài khoản của người dùng. Script hỗ trợ tại `tools/Repair-LocalSqlNetwork.ps1` chỉ dùng cho sự cố local đã được chỉ định, không phải bước startup hoặc triển khai website.

## Phiên tiếp tục: nghiệm thu SQL local

- `--database-status` hiện kiểm tra guard trước khi mở kết nối, hiển thị server/loại xác thực, trả thông báo SQL và exit code 1 khi kết nối thất bại; không in connection string, không migrate/seed.
- Bổ sung `tests/Database/` trong `tests/NhatTanWebsite.Tests.csproj`: bộ SQL chạy chủ động với `--sql-server`, tách khỏi kiểm thử offline. Người dùng chạy bằng tài khoản Windows của họ và gửi kết quả **13/13 đạt** trên SQL Server thật, `Connected: True`, `Pending migrations: none`. Phiên sandbox trước đó gặp lỗi encryption/SSPI; kết quả đó không phản ánh kết nối bằng tài khoản người dùng.
- Ở phiên nghiệm thu SQL trước, kiểm thử offline đạt **58/58** (gồm 13 kiểm tra validation nội dung và 4 kiểm tra database guard bổ sung so với mốc 41 ban đầu). Kết quả Playwright 290 điều kiện phía trên thuộc lần chạy trước; không chạy lại trong phiên này vì không sửa giao diện.
- Hướng dẫn lệnh chẩn đoán và nghiệm thu SQL trong README. Web startup tiếp tục không migrate/seed; không thao tác Git hoặc triển khai production.

### Kết quả SQL Server thật do người dùng cung cấp

Lệnh: `dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release -- --sql-server`. Đích: `localhost`, `WEBSITE_DB`, Windows Authentication. Đầu ra kết thúc: `Completed 13 SQL Server checks against local WEBSITE_DB.`

1. Bản nháp đã commit đọc được từ context và kết nối mới.
2. Nội dung xuất bản hiển thị qua truy vấn public trên SQL.
3. SQL từ chối ghi đè từ context có phiên bản cũ.
4. Ghi đồng thời thất bại không để lại revision của bản thua.
5. Unique index từ chối public slug trùng.
6. Unique index từ chối draft slug trùng.
7. Unique index từ chối TranslationKey/ngôn ngữ trùng.
8. Khóa ngoại từ chối revision không có nội dung cha.
9. SQL ngăn xóa nội dung còn lịch sử revision.
10. Transaction rollback không để lại redirect.
11. Lưu nháp giữ nguyên snapshot đang công khai.
12. Snapshot hẹn giờ được lưu độc lập với snapshot công khai.
13. Dữ liệu fixture của lần nghiệm thu được dọn sau kiểm thử.

Không khẳng định đã bootstrap tài khoản quản trị, kiểm tra UI trên SQL, restart web hay chạy Ubuntu từ kết quả này.

## Phiên tiếp tục: CMS trên WEBSITE_DB và restart web

- Đã đọc AGENTS.md và báo cáo này. `--database-status` trong sandbox gặp SQL error 20 về mã hóa. Chạy riêng lệnh ngoài sandbox theo quyền được cấp: `Database: WEBSITE_DB`, `Server: localhost`, `Authentication: Windows`, `Connected: True`, `Pending migrations: none`, exit code 0. Không đổi mã hóa hoặc cấu hình SQL Server.
- Bổ sung `--cms-local` trong project duy nhất `tests/NhatTanWebsite.Tests.csproj`, mã kiểm thử tại `tests/CmsLocal/`. SQL suite và CMS suite dùng chung guard local WEBSITE_DB tại `tests/Database/LocalWebsiteDatabase.cs`. Có thêm kiểm tra offline chặn server remote/database khác trước khi kết nối.
- Lượt đầu đạt **21/21 điều kiện trình duyệt + 7/7 kiểm tra SQL/dọn fixture**. Host chạy HTTPS loopback ở Development, không dùng InMemory. Tài khoản tạm chỉ có quyền module pages; đăng nhập thành công và bị từ chối quản lý users. Kiểm CSRF, nháp riêng tư, rich text, thêm/đổi thứ tự section, xuất bản, hẹn giờ, nháp mới và preview không cache.
- Đã dừng tiến trình host PID `28012`, khởi chạy host mới PID `17592` với cùng DataRoot riêng cho lượt test. Cookie đăng nhập còn hợp lệ; tiêu đề/slug nháp, thứ tự section, revision, danh sách hẹn giờ và nội dung công khai được giữ nguyên. URL nháp/hẹn giờ chưa đến hạn không công khai; người ẩn danh không xem được preview. Không ghi nhận lỗi JavaScript hoặc CSP.
- Đọc lại SQL sau khi host đã dừng xác nhận ba snapshot và ba slug độc lập (public v1, scheduled v2, draft v3), lịch tương lai, thứ tự section, revision và audit. Giao dịch dọn fixture xóa đúng tài khoản/claim/trang/revision/audit của lượt test. Không tạo hoặc thay đổi role, không khởi tạo tài khoản quản trị vận hành.
- Bằng chứng lượt đầu: [browser results](../artifacts/cms-local/cms-local-788e591ac9524e8c8764d59bf793f6d1/results.json), [SQL và cleanup](../artifacts/cms-local/cms-local-788e591ac9524e8c8764d59bf793f6d1/sql-results.json), [CMS sau restart](../artifacts/cms-local/cms-local-788e591ac9524e8c8764d59bf793f6d1/cms-after-restart.png), [trang công khai sau restart](../artifacts/cms-local/cms-local-788e591ac9524e8c8764d59bf793f6d1/public-after-restart.png). Đã xem ảnh CMS sau restart.
- Build Release cuối của project test đạt **0 lỗi, 0 cảnh báo**. Kiểm thử offline cuối đạt **61/61**. Đã chạy lại bộ SQL có sẵn sau khi dùng chung guard: **13/13 đạt**, kết nối WEBSITE_DB local thành công, không có migration chờ và fixture đã dọn. Playwright InMemory 290 điều kiện ở phần trước thuộc lượt cũ, không chạy lại trong phiên này.
- Không migrate/seed tại startup hay trong test này; không truy cập database khác; không thao tác Git hoặc triển khai production. Còn nghiệm thu các module khác trên SQL, tài khoản vận hành nếu chưa có, Ubuntu runtime và nội dung chính thức.
### Kết quả chốt phiên

Sau khi hoàn thiện kiểm tra dọn claim và đầu ra có che thông tin nhạy cảm, chạy lại bộ CMS: **21/21 điều kiện trình duyệt + 7/7 SQL/dọn fixture đạt**, exit code 0. Host trước/sau restart có PID `35804` / `21620`. Bằng chứng cuối: [browser results](../artifacts/cms-local/cms-local-db338a1193494296a9d1fd7c416768c7/results.json), [SQL và cleanup](../artifacts/cms-local/cms-local-db338a1193494296a9d1fd7c416768c7/sql-results.json), [CMS sau restart](../artifacts/cms-local/cms-local-db338a1193494296a9d1fd7c416768c7/cms-after-restart.png), [trang công khai sau restart](../artifacts/cms-local/cms-local-db338a1193494296a9d1fd7c416768c7/public-after-restart.png). Đã xem trực tiếp ảnh trang công khai sau restart; nội dung/section đúng fixture. Đã chạy bộ SQL 13/13 và offline 61/61 trong phiên này. Tài khoản/nội dung tạm đã được xóa, host test đã dừng.
## Cập nhật đăng nhập, tài khoản và logo theo yêu cầu

- Nhãn đăng nhập là **Tài khoản/Email**, nhận cả tên tài khoản và email; vẫn dùng ASP.NET Core Identity (`WebsiteUser : IdentityUser`, UserManager và SignInManager). Giữ khóa khi sai nhiều lần, cookie và kiểm tra tài khoản hoạt động.
- Theo yêu cầu bổ sung, mật khẩu tài khoản mới tối thiểu **8 ký tự**; vẫn cần chữ hoa, chữ thường, số và ký tự đặc biệt. Cập nhật chính sách server và biểu mẫu tạo tài khoản.
- Đã chạy CLI `--create-admin` trên WEBSITE_DB local để tạo tài khoản `hoang2103`, quyền **SuperAdmin**. Không tạo email giả; không migrate/seed nội dung hoặc ghi đè tài khoản có sẵn. Mật khẩu truyền qua môi trường tiến trình và không lưu trong mã nguồn, tài liệu hay cấu hình. Đã xác nhận đăng nhập bằng mật khẩu người dùng yêu cầu và truy cập quản lý tài khoản.
- Logo được người dùng chỉ định lấy từ HRM: chỉ sao chép `wwwroot/assets/images/logo.png` sang `wwwroot/images/nhat-tan-logo.png` của website. SHA256 hai tệp giống nhau: `4F68C13EC05C3ABC94A8D7D38562D1CB98A8AE420B5E6CC57C848905003FE75F`. Không sửa HRM; không dùng mã nguồn, cấu hình hay database HRM. Logo hiển thị ở đăng nhập, sidebar CMS và header/footer công khai. CMS vẫn cho chọn logo công khai bằng cài đặt group.
- Build Release: **0 lỗi, 0 cảnh báo**. Offline: **71/71 đạt**, gồm kiểm tra Identity băm/kiểm mật khẩu 8 ký tự, chặn mật khẩu ngắn/thiếu độ phức tạp, không ghi đè tài khoản và validation đăng nhập.
- CMS SQL/restart sau cập nhật: **23/23 điều kiện trình duyệt + 7/7 kiểm tra SQL/dọn fixture đạt**. Thêm kiểm tra nhãn và đăng nhập cùng tài khoản bằng username rồi email. Bằng chứng: [browser results](../artifacts/cms-local/cms-local-ba65db4bf6044f60971bae981cb7453e/results.json), [SQL cleanup](../artifacts/cms-local/cms-local-ba65db4bf6044f60971bae981cb7453e/sql-results.json). Fixture được dọn; tài khoản vận hành được giữ nguyên.
- Kiểm tra website local thực tế bằng tài khoản yêu cầu: **9/9 đạt**. Xác nhận login, quyền quản trị, minlength 8, logo các vị trí và mobile không tràn ngang. Đã xem ảnh login mobile và CMS dashboard. Bằng chứng: [live results](../artifacts/accounts/results.json), [login mobile](../artifacts/accounts/login-mobile.png), [CMS dashboard](../artifacts/accounts/cms-dashboard.png). Đã khởi động bản Release local ở `https://localhost:7240` và `http://localhost:5240`, PID lúc khởi động `35636`.
- Bổ sung hướng dẫn nhập trang chủ đầu tiên trong CMS_GUIDE.md; giải thích bản nháp, xem trước, xuất bản, section và menu. Không thao tác Git hoặc triển khai production.
