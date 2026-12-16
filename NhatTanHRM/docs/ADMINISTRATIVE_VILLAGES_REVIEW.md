# Bổ sung thôn, bản, ấp, tổ dân phố — kiểm tra ngày 06/12/2026

Trạng thái: đã bổ sung nhập thủ công và hạ tầng danh mục JSON dùng chung, **chưa hoàn thành bộ dữ liệu thôn toàn quốc và ánh xạ thôn cũ–mới**. Không đưa dữ liệu mẫu, dữ liệu chưa được cấp phép hoặc ánh xạ suy đoán vào vận hành. Người dùng đã xác nhận: “Chưa có, chỉ dùng nguồn được cấp phép rõ ràng”. Sau đó người dùng yêu cầu ưu tiên Cục Thống kê và giữ nguyên tên thôn khi đối chiếu xã.

## Nguồn chính thức được ưu tiên

- [Danh mục hành chính Cục Thống kê](https://danhmuchanhchinh.nso.gov.vn/): truy cập thực tế HTTP 200, giao diện danh mục tỉnh/huyện/xã, danh mục hiện hành 34 tỉnh/thành.
- [Bảng chuyển đổi ĐVHC mới–cũ](https://danhmuchanhchinh.nso.gov.vn/TAPTIN/BangChuyendoi%C4%90VHCmoi_cu_final.xlsx): tải lại thực tế HTTP 200, 1.146.952 byte, so sánh trực tiếp toàn bộ byte giống tệp nguồn đã dùng để dựng JSON đang triển khai. Không đổi dữ liệu chỉ vì tải lại cùng nội dung.
- [Địa bàn](https://danhmuchanhchinh.nso.gov.vn/DiaBan1.aspx): đã mở trang và mở chi tiết một xã bằng trình duyệt. Đây chưa phải bằng chứng về danh mục thôn toàn quốc hoặc ánh xạ thôn cũ–mới.
- Hướng dẫn công khai mô tả danh mục và đối chiếu tỉnh/huyện/xã. Trong HTML có liên kết ThonAp.aspx đã bị comment; thử đường dẫn đó trả HTTP 404. Chưa tìm được tệp công khai chứa danh mục thôn và bảng chuyển đổi thôn đầy đủ trên các phần đã kiểm tra. Không kết luận cơ quan không có dữ liệu nội bộ.

Nguồn Cục Thống kê đã là nguồn bảng chuyển đổi cấp xã trong phiên bản `vn-2025-conversion-current-2026-09-25.2`. Các lỗi/ngoại lệ được ghi trong tài liệu bàn giao chính vẫn giữ trạng thái cần xác minh. Không diễn giải một ánh xạ xã có nhiều đích thành một kết quả duy nhất bằng tên thôn.

## Hai nguồn cộng đồng đã kiểm tra

| Nguồn | Phản hồi thực tế | Kết luận sử dụng |
| --- | --- | --- |
| [VuiZ API](https://diachi.vuiz.net/api/docs) | Danh mục thôn cũ/mới và `/api/stats` trả HTTP 200. Stats báo 142.858 thôn cũ, 88.543 thôn mới. | Chưa xác nhận quyền sao chép hàng loạt và lưu nội bộ. Không nhập dữ liệu này vào runtime. |
| [Tuổi Trẻ IT](https://diachi.tuoitreit.vn/) | Trang HTTP 200; `api.php` và `action=convert` không có khóa đều HTTP 401. Tài liệu mô tả tham số `subward` tùy chọn. | Chưa có khóa, chưa xác minh được kết quả chuyển đổi API khi có thôn; chưa có giấy phép dữ liệu cho lưu nội bộ. |

VuiZ: kiểm tra giới hạn 8 cặp xã thuộc các tỉnh cũ 01, 02, 40, 46, 52, 66, 79, 92, ưu tiên xã chia tách. Các phản hồi có tổng 215 mục cũ và 396 mục mới. Cả 396 mục mới ghi `verified: false`; phản hồi cũ không cung cấp cờ này. Không phát hiện mã trùng/tên rỗng trong từng mẫu, nhưng điều đó không chứng minh độ đầy đủ hoặc tính chính xác toàn quốc. Có mẫu tên giống địa chỉ đường phố, nên chưa thể mặc định mọi dòng là đơn vị thôn chuẩn.

Thử xã cũ 00007: chuyển đổi thông thường và hai lần bổ sung `old_village_code` khác nhau đều trả cùng hai xã đích 00008, 00025. Tham số này không được tài liệu API công khai mô tả, nên thử nghiệm không chứng minh API có hỗ trợ chuyển đổi theo thôn; không dùng phản hồi để tạo ánh xạ.

Tuổi Trẻ IT: mã giao diện công khai lấy kết quả bằng tỉnh/huyện/xã rồi ghép chuỗi thôn khi hiển thị. Đây không phải bằng chứng API có ánh xạ thôn chính xác. Không suy luận hành vi API có xác thực từ đoạn giao diện này.

Không tìm thấy trên các trang đã kiểm tra giấy phép cho phép tải trọn bộ và lưu nội bộ. API công khai, CORS, robots Allow hoặc hạn mức gọi không được coi là quyền tái sử dụng dữ liệu. Không liên hệ hoặc gửi tin cho bên thứ ba thay người dùng. Một số bộ MIT/CC BY đã kiểm tra trước đó chỉ đến cấp xã, chưa giải quyết thiếu dữ liệu thôn.

## Số lượng và tỷ lệ bao phủ

| Chỉ tiêu | Đã đưa vào ứng dụng | Số liệu nguồn tham khảo |
| --- | ---: | --- |
| Thôn cũ | **0** | VuiZ tự báo 142.858, chưa kiểm kê toàn quốc độc lập |
| Thôn mới | **0** | VuiZ tự báo 88.543, chưa kiểm kê toàn quốc độc lập |
| Ánh xạ thôn cũ–mới | **0** | Chưa có bộ dữ liệu được cấp phép và kiểm chứng |
| Xã cũ có danh mục thôn trong ứng dụng | **0/10.035 = 0%** | Mẫu khảo sát 8 xã không đại diện đầy đủ toàn quốc |
| Xã mới có danh mục thôn trong ứng dụng | **0/3.321 = 0%** | Mẫu khảo sát 8 xã không đại diện đầy đủ toàn quốc |
| Tỷ lệ phủ tổng số thôn thực tế toàn quốc | **Chưa xác định** | Chưa có mẫu số quốc gia cùng thời điểm được kiểm chứng |

Thống kê `wardMapRatio: 100.0` của VuiZ là làm tròn 10.032/10.035 **xã**, không phải độ phủ **thôn**. Không sử dụng con số đó để nghiệm thu thôn.

## Phần đã triển khai

- `AddressInput` bổ sung mã/tên thôn cũ và mới; `AdministrativeAddressSnapshot` và `OriginalAdministrativeAddress` bổ sung bản lưu thôn gồm mã, tên, xã cha, nhập tay hay danh mục, phiên bản và trạng thái xác minh.
- Tận dụng cột JSON snapshot đã có của hồ sơ/ứng viên và chi tiết đề nghị thay đổi. Không tạo bảng danh mục SQL, không thêm cột, không cần migration. Không thay đổi hồ sơ hiện tại bằng script.
- Thành phần chung `_AdministrativeAddress.cshtml` có ô thôn cũ/mới gõ tìm trực tiếp, chọn bằng chuột/bàn phím hoặc nhập tên tự do. Áp dụng nhân viên, hồ sơ cá nhân/đề nghị thay đổi và ứng viên.
- Khi chọn xã mới từ địa chỉ cũ mà chưa có ánh xạ thôn được xác minh, giữ nguyên tên thôn cũ dưới dạng **nhập thủ công**, không mang mã thôn cũ sang danh mục mới. Người dùng được sửa trước xác nhận. Không coi việc giữ tên là xác nhận địa giới thôn không thay đổi.
- Tên thôn không phân tích từ chi tiết lịch sử, không đổi số nhà/đường, không ghi lặp tự động vào `AddressDetail`. `FullAddress` được tạo ở backend với chi tiết, thôn, xã và tỉnh. Không ghi đè bản địa chỉ gốc.
- Service dùng chung chỉ đọc các tệp tùy chọn một lần khi khởi tạo; chỉ mục RAM theo **(mã xã, mã thôn)**, không giả định mã thôn toàn quốc duy nhất. Lỗi thôn không làm hỏng danh mục xã.
- Thôn chỉ được dùng tự xác định xã khi có đúng mã cha/con, quan hệ xã cũ–mới hợp lệ và một ánh xạ đầy đủ được xác minh, có nguồn và căn cứ. Nhiều đích, một phần, thiếu ánh xạ hoặc tên tự do đều yêu cầu chọn/xác minh. Không so khớp tên để tạo liên kết.
- Endpoint có sẵn `Units` hỗ trợ `villages`/`old-villages` theo xã; `Convert` nhận thêm mã thôn cũ tùy chọn. Không tạo hệ phân quyền mới. Mã thôn được kiểm tra phía máy chủ, tên danh mục lấy từ dữ liệu đã duyệt, không tin tên client; tên nhập tay được đánh dấu rõ.
- Chuẩn hóa hàng loạt giữ thôn và địa chỉ gốc; đề nghị thay đổi giữ dữ liệu đề xuất riêng đến khi duyệt; audit tiếp tục dùng cơ chế hiện có. Excel/hiển thị dùng full address từ snapshot.
- Không gọi API ngoài khi vận hành. Không gửi tên thôn nhập tay đến API tra cứu; chỉ gửi mã danh mục cho endpoint nội bộ. Không gửi dữ liệu nhân viên cho hai nguồn khảo sát.

Các file chính bổ sung/sửa: `Services/AdministrativeAddressService.Villages.cs`, `AdministrativeAddressService.cs`, `AdministrativeAddressPersistence.cs`, `Models/AdministrativeAddressSnapshot.cs`, `Controllers/AdministrativeAddressController.cs`, `EmployeeAddressController.cs`, partial và JavaScript địa chỉ chung; `tests/NhatTanHRM.Tests/AdministrativeAddress/VillageChecks.cs`, các kiểm tra HTTP; `tools/administrative-address/probe_village_sources.py`, `browser_villages.py` và các smoke trình duyệt liên quan.

## Tiếp nhận bộ JSON sau này

Hiện **không tạo** `old-villages.json`, `new-villages.json`, `village-mapping.json` rỗng để giả lập đã có dữ liệu. Chúng chỉ được thêm vào `Data/AdministrativeAddress` khi có nguồn thật đáp ứng yêu cầu. Các mẫu khảo sát ở `artifacts` không nằm trong publish.

Schema danh mục: `Code`, `WardCode`, `Name`, `AdministrativeType`, `SourceUrl`, `Verified`. Mã giữ dạng chuỗi, danh tính theo cặp xã–thôn. Chuẩn hóa Unicode cần giữ tên gốc trong nguồn và không tự sửa địa danh theo suy đoán.

Schema ánh xạ: `OldWardCode`, `OldVillageCode`, `NewWardCode`, `NewVillageCode`, `MappingType`, `Complete`, `Verified`, `LegalReference`, `EffectiveDate`, `SourceUrl`. Một thôn có thể nhiều đích; không bỏ đích hoặc chọn đích đầu. Các mã tỉnh/huyện được kiểm tra thông qua quan hệ xã đã có.

Kèm `villages-metadata.json`: `Version`, `UpdatedAt`, `Sources` (tên, URL, giấy phép), `Counts`, `InternalReusePermitted`, `PermissionReference`, `CompletenessNote`. Chỉ đặt quyền sử dụng là true sau khi người duy trì đã kiểm tra giấy phép/xác nhận thật; giá trị này không thay thế xác minh quyền sử dụng. Nếu có hai danh mục nhưng chưa có ánh xạ, metadata ghi số ánh xạ 0 và có thể chưa có file ánh xạ, không tự tạo liên kết.

Đối chiếu mã/quan hệ/trùng/tổng số và mẫu số bao phủ, chạy kiểm thử ngoại tuyến, tăng phiên bản, build/publish thông thường. Service kiểm các tệp, quan hệ và đích; dữ liệu thiếu/hỏng về chế độ nhập thủ công. Khi có bộ thôn, phiên bản địa chỉ gồm phiên bản danh mục xã và phiên bản thôn, đồng thời snapshot lưu phiên bản thôn riêng. Cấu hình project đã đóng gói JSON/license ở thư mục riêng, không đặt trong wwwroot.

## Kiểm thử và tình trạng triển khai

- **20.123** kiểm tra service/dữ liệu đạt, gồm **28** kiểm tra thôn: giữ chuỗi gốc, mã cha, tên client giả, không đoán từ tên giống, chia tách có liên kết xác minh, nhiều đích, một phần, chưa xác minh, file thiếu/hỏng, quyền chưa xác nhận, không đọc lại file, 10.000 chuyển đổi đồng thời. Dữ liệu hư cấu chỉ nằm trong thư mục fixture ở artifacts, không vào dữ liệu vận hành hoặc SQL nghiệp vụ.
- **56** kiểm tra HTTP/SQL trên database kiểm thử có sẵn đạt: lưu/sửa thôn nhân viên và ứng viên, lưu thôn gốc, đề nghị–duyệt, chuẩn hóa hàng loạt không mất thôn, scope, CSRF, rowversion, version và audit. Không tạo database mới, không ghi hồ sơ giả vào HRM_DB.
- **21** kiểm tra trình duyệt thôn (desktop 1366/mobile 390) và **28** kiểm tra hồi quy địa chỉ đạt. Kiểm thử giao diện ánh xạ thôn dùng phản hồi hư cấu chỉ trong ngữ cảnh trình duyệt kiểm thử; thuật toán backend được kiểm riêng bằng fixture ngoại tuyến.
- Build Debug và publish Release đạt, không cảnh báo/lỗi biên dịch; EF xác nhận không thay đổi model và không cần migration. Đo service danh mục hiện hành lần cuối: khoảng 322 ms khởi tạo, 29,29 MB cấp phát, 11,97 MB managed giữ lại, tra mã xã khoảng 0,045 µs; chưa có benchmark bộ thôn toàn quốc vì chưa có bộ hợp lệ.
- Đã kiểm bằng tài khoản có sẵn trên cổng 7190/7191: form, nhập thôn thủ công, API danh mục thôn trả rỗng/available=false đúng thực trạng, Excel, Chốt công, địa chỉ gốc. Chỉ POST đăng nhập, không POST thay đổi nghiệp vụ.
- Website 7190 đã có phần nhập/lưu thôn từ bản cập nhật trước. **Bản JavaScript cuối giữ nguyên tên thôn khi chọn xã mới hiện đã có ở localhost 7191; chưa áp dụng lên 7190**. Lệnh dừng/copy/khởi động lại website để áp dụng lần cuối bị kiểm tra tự động từ chối, chỉ báo `blocked by policy`, không nêu lý do chi tiết; xác minh sau đó hai website vẫn chạy và không có phần lệnh đó được thực hiện. Không thử đi vòng qua từ chối.
- Không sửa ISUP Worker, không cập nhật SQL schema lần này, không commit/push. Linux/PWA standalone vẫn chưa nghiệm thu thực tế như giới hạn đã ghi ở tài liệu chính.

Bằng chứng cục bộ: `artifacts/administrative-address/village-research/source-review.json`, `nso-review.json`, các mẫu phản hồi và trang công khai; `village-final-service-output.txt`, `http-tests.json`, `village-browser-tests.json`, `browser-tests.json`, `live-browser-tests.json`.

Chưa nghiệm thu toàn bộ dữ liệu thôn. Còn thiếu giấy phép/xác nhận tái sử dụng, bộ danh mục quốc gia có mốc thời gian và mã cha rõ ràng, ánh xạ thôn có căn cứ cùng báo cáo độ đầy đủ; bản JavaScript cuối chưa được áp dụng lên cổng 7190 như đã nêu.
