# Test Result Report

- Thời gian: 2026-11-30 11:23
- Commit: 00db8db9
- Số file TRX đọc: 1
- Tổng test case: 44  (FAIL: 2 | PASS: 42)
- **Kết luận: FAILED**

| ID | Suite | Tiêu đề | Kết quả | Số lần chạy | Thời gian (s) | Bug | Ghi chú / lỗi | Bằng chứng |
|---|---|---|---|---|---|---|---|---|
| TC-API-LOGIN-001 | Api | POST /api/sessions đúng thông tin -> 201 kèm JWT, hạn dùng và thông tin user | PASS | 1 | 1.48 | - | - | - |
| TC-API-LOGIN-002 | Api | Sai mật khẩu và tài khoản không tồn tại trả CÙNG một thông báo 401 (không lộ tài khoản có tồn tại) | PASS | 1 | 0.39 | - | - | - |
| TC-API-LOGIN-003 | Api | POST /api/sessions dữ liệu sai định dạng -> 400 | PASS | 2 | 0.62 | - | - | - |
| TC-API-LOGIN-004 | Api | Sai mật khẩu 5 lần -> khóa (423); khi đang khóa, mật khẩu ĐÚNG cũng bị từ chối | PASS | 1 | 0.73 | - | - | - |
| TC-API-LOGIN-005 | Api | Đăng nhập không phân biệt hoa/thường với email, bỏ dấu phân cách với SĐT | PASS | 1 | 0.65 | - | - | - |
| TC-API-LOGIN-006 | Api | Lockout của một tài khoản không ảnh hưởng tài khoản khác | PASS | 1 | 0.89 | - | - | - |
| TC-API-OTP-001 | Api | Gửi lại OTP ngay bị giới hạn, xác minh bằng mã hợp lệ | PASS | 1 | 1.48 | - | - | - |
| TC-API-REG-001 | Api | POST /api/users bằng email hợp lệ -> 201 và thông báo thành công | PASS | 1 | 0.43 | - | - | - |
| TC-API-REG-002 | Api | POST /api/users bằng SĐT hợp lệ (có dấu cách) -> 201 | PASS | 1 | 0.34 | - | - | - |
| TC-API-REG-003 | Api | Đăng ký trùng tài khoản -> 409; trùng cả khi khác hoa/thường | PASS | 1 | 0.49 | - | - | - |
| TC-API-REG-004 | Api | POST /api/users dữ liệu không hợp lệ -> 400 | PASS | 4 | 1.64 | - | - | - |
| TC-API-REG-005 | Api | POST /api/users body thiếu/hỏng -> 400 (không 500) | PASS | 3 | 0.76 | - | - | - |
| TC-API-REG-006 | Api | POST /api/users sai Content-Type -> 415 | PASS | 1 | 0.21 | - | - | - |
| TC-API-REG-008 | Api | Đăng ký trên DB mới migrate (chưa seed role) vẫn phải trả 201, không 500 | PASS | 1 | 1.24 | DEF-002 | - | - |
| TC-API-ROLE-001 | Api | Các endpoint phân quyền yêu cầu đăng nhập: không token -> 401 | PASS | 6 | 2.16 | - | - | - |
| TC-API-SESS-002 | Api | GET /api/sessions/current không token / token rác -> 401 | PASS | 4 | 2.83 | - | - | - |
| TC-API-SESS-006 | Api | DELETE /api/sessions/current không token -> 401 | PASS | 1 | 0.24 | - | - | - |
| TC-API-TLS-001 | Api | Gọi API bằng HTTP bị chuyển hướng sang HTTPS (307), giữ nguyên đường dẫn | PASS | 1 | 0.27 | - | - | - |
| TC-API-TLS-002 | Api | Đăng nhập qua HTTP KHÔNG được xử lý: bị redirect và không trả token | PASS | 1 | 1.48 | - | - | - |
| TC-API-TLS-003 | Api | Gọi qua HTTPS không bị redirect (không vòng lặp chuyển hướng) | PASS | 1 | 0.25 | - | - | - |
| TC-API-TLS-004 | Api | Môi trường Production gửi header HSTS khi truy cập HTTPS (host không phải localhost) | PASS | 1 | 0.27 | - | - | - |
| TC-SQL-BOOK-001 | SqlApi | Tạo giữ chỗ rồi đọc từ Location và danh sách | PASS | 1 | 0.19 | - | - | - |
| TC-SQL-BOOK-002 | SqlApi | Từ chối dữ liệu đặt phòng sai và loại không tồn tại | PASS | 1 | 0.21 | - | - | - |
| TC-SQL-BOOK-003 | SqlApi | Hết chỗ và mở chỗ lại sau khi hủy | PASS | 1 | 0.40 | - | - | - |
| TC-SQL-BOOK-004 | SqlApi | Giới hạn ba lượt giữ chỗ đang hiệu lực | PASS | 1 | 0.71 | - | - | - |
| TC-SQL-BOOK-005 | SqlApi | Khách chỉ được xem và hủy booking của mình | PASS | 1 | 0.55 | - | - | - |
| TC-SQL-BOOK-006 | SqlApi | Hủy giữ chỗ và từ chối hủy lần hai | PASS | 1 | 0.27 | - | - | - |
| TC-SQL-BOOK-007 | SqlApi | Thanh toán mô phỏng bị tắt ngoài Development | PASS | 1 | 0.19 | - | - | - |
| TC-SQL-DB-001 | SqlApi | Khởi tạo schema SQL Server từ migrations | FAIL | 1 | 0.87 | DEF-003 | 1/1 lần chạy fail. System.InvalidOperationException : An error was generated for warning 'Microsoft.EntityFrameworkCore.Migrations.PendingModelChangesWarning': The model for context 'AppDbContext' has pending changes. Add a new migration before updating the database. See https://aka.ms/efcore-docs-pending-changes. This exception can be suppressed or logged by passing event ID 'RelationalEventId.PendingModelChangesWa | - |
| TC-SQL-DB-002 | SqlApi | Seed phòng và booking mẫu trên SQL Server | FAIL | 1 | 1.06 | DEF-004 | 1/1 lần chạy fail. Microsoft.EntityFrameworkCore.DbUpdateException : An error occurred while saving the entity changes. See the inner exception for details. / ---- Microsoft.Data.SqlClient.SqlException : String or binary data would be truncated in table 'ASPHotelApiTest_c9a5c4deb1a343cbbe0967b3144b6d4f.dbo.Bookings', column 'Code'. Truncated value: 'DEMO-BOOKING'. | - |
| TC-SQL-PAY-001 | SqlApi | Tạo Checkout và xem bản ghi chờ thanh toán | PASS | 1 | 0.19 | - | - | - |
| TC-SQL-PAY-002 | SqlApi | Chặn truy cập thanh toán của khách khác, nhân viên và khách ẩn danh | PASS | 1 | 0.83 | - | - | - |
| TC-SQL-PAY-003 | SqlApi | Từ chối tạo Checkout cho booking đã hủy | PASS | 1 | 0.26 | - | - | - |
| TC-SQL-PAY-004 | SqlApi | Thanh toán thành công và xử lý callback lặp | PASS | 1 | 0.24 | - | - | - |
| TC-SQL-PAY-005 | SqlApi | Thanh toán thất bại giữ nguyên booking | PASS | 1 | 0.30 | - | - | - |
| TC-SQL-PAY-006 | SqlApi | Từ chối session không xác nhận được hoặc sai số tiền | PASS | 1 | 0.21 | - | - | - |
| TC-SQL-PAY-007 | SqlApi | Thông báo quay lại từ hủy Stripe Checkout | PASS | 1 | 0.19 | - | - | - |
| TC-SQL-ROOM-001 | SqlApi | Tìm phòng theo số khách, giá và phân trang | PASS | 1 | 0.04 | - | - | - |
| TC-SQL-ROOM-002 | SqlApi | Từ chối khoảng ngày và bộ lọc sai | PASS | 1 | 0.03 | - | - | - |
| TC-SQL-ROOM-003 | SqlApi | Xem phòng công khai và ẩn phòng bảo trì | PASS | 1 | 0.05 | - | - | - |
| TC-SQL-ROOM-004 | SqlApi | Danh sách loại phòng đang mở bán | PASS | 1 | 0.16 | - | - | - |
| TC-SQL-ROOM-005 | SqlApi | Chi tiết loại phòng và tồn kho theo ngày | PASS | 1 | 0.17 | - | - | - |
| TC-SQL-ROOM-006 | SqlApi | Chi tiết loại phòng sai ngày hoặc không mở bán | PASS | 1 | 0.01 | - | - | - |
| TC-SQL-ROOM-007 | SqlApi | Chi tiết nội bộ chỉ cho nhân viên được phân quyền | PASS | 1 | 0.42 | - | - | - |