# Hợp nhất MCCTEST

`merge-mcctest.sql` là bản sửa dữ liệu có phạm vi cố định, đã được người vận hành yêu cầu: MCCTEST cũ ID 22 sang MCCTEST mới ID 23 (`MCCTEST2`). Không dùng cho thiết bị khác.

Mặc định `@Apply = 0`: thực hiện đầy đủ kiểm tra và thay đổi trong transaction rồi rollback. Chỉ đặt `@Apply = 1` khi được yêu cầu áp dụng. Chạy bằng kết nối HRM_DB hiện hành, không đưa mật khẩu vào dòng lệnh hoặc nhật ký.

Script dùng khóa thiết bị giống Worker, kiểm máy nguồn/đích và mã nhân viên, gộp khóa duy nhất với bản ghi hiện hành ở máy mới được ưu tiên. Không sao chép trạng thái đã xác minh từ máy cũ sang máy mới. Nhật ký trước và sau chỉ lưu metadata; không lưu template hoặc ciphertext trong audit. Các lệnh ghi đè vẫn cần xác nhận; lịch sử lệnh hoàn tất và lượt chấm công quá khứ giữ nguyên thiết bị nguồn.

Đã áp dụng ngày 13/12/2026. Chạy lại dry-run sau khi áp dụng không có dòng cần sửa. Không có thay đổi schema hoặc Worker.
