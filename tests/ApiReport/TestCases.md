# Test Case Specification

_Sinh tự động từ code bởi `tools/Generate-TestDocs.py` lúc 2026-11-30 11:23 (commit 00db8db9). Không sửa tay - sửa attribute `[TcFact]` trong code._

Tổng số test case: **44** (suite: Api,SqlApi)

## Suite: Api

| ID | Tiêu đề | Ưu tiên | Req | Điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|---|---|
| TC-API-LOGIN-001 | POST /api/sessions đúng thông tin -&gt; 201 kèm JWT, hạn dùng và thông tin user | High | - | Đã đăng ký tài khoản | POST /api/sessions {identifier, password} | 201; tokenType='Bearer'; token là JWT 3 đoạn; expiresAt ở tương lai; user.role='KhachHang'; user.fullName đúng; không lộ mật khẩu |
| TC-API-LOGIN-002 | Sai mật khẩu và tài khoản không tồn tại trả CÙNG một thông báo 401 (không lộ tài khoản có tồn tại) | High | - | - | Login sai mật khẩu<br>Login tài khoản không tồn tại | Cả hai 401, body.message giống hệt nhau, không có token |
| TC-API-LOGIN-003 | POST /api/sessions dữ liệu sai định dạng -&gt; 400 | Medium | - | - | POST /api/sessions với &lt;identifier&gt;,&lt;password&gt; | HTTP 400 |
| TC-API-LOGIN-004 | Sai mật khẩu 5 lần -&gt; khóa (423); khi đang khóa, mật khẩu ĐÚNG cũng bị từ chối | High | - | Tài khoản mới | Login sai x4<br>Login sai lần 5<br>Login đúng mật khẩu | 4 lần đầu 401; lần 5 = 423; lần đúng mật khẩu = 423, không có token |
| TC-API-LOGIN-005 | Đăng nhập không phân biệt hoa/thường với email, bỏ dấu phân cách với SĐT | Medium | - | - | Đăng ký email thường -&gt; login bằng email HOA<br>Đăng ký SĐT -&gt; login bằng SĐT có dấu '-' | Cả hai 201 |
| TC-API-LOGIN-006 | Lockout của một tài khoản không ảnh hưởng tài khoản khác | Medium | - | - | Khóa tài khoản A<br>Login tài khoản B đúng mật khẩu | B vẫn 201 |
| TC-API-OTP-001 | Gửi lại OTP ngay bị giới hạn, xác minh bằng mã hợp lệ | Medium | - | Đăng ký bằng email mới, OTP được thu bởi bộ gửi giả lập | POST /api/email-verifications[/confirm]<br>Gửi lại ngay; xác minh bằng mã sai rồi mã đúng; gửi lại sau khi xác minh; đăng nhập. | 429, 400, 200, 202; đăng nhập 201 với Bearer token. |
| TC-API-REG-001 | POST /api/users bằng email hợp lệ -&gt; 201 và thông báo thành công | High | - | DB đã có đủ 6 role | POST /api/users {fullName, identifier=email, password} | HTTP 201; body.message = 'Đăng ký thành công.'; body không chứa mật khẩu |
| TC-API-REG-002 | POST /api/users bằng SĐT hợp lệ (có dấu cách) -&gt; 201 | Medium | - | - | POST /api/users identifier='0912 345 678' | HTTP 201 |
| TC-API-REG-003 | Đăng ký trùng tài khoản -&gt; 409; trùng cả khi khác hoa/thường | High | - | - | Đăng ký email X (201)<br>Đăng ký lại X<br>Đăng ký lại X viết HOA | Lần 1: 201 (đối chứng). Lần 2 và 3: 409 + message 'đã được đăng ký' |
| TC-API-REG-004 | POST /api/users dữ liệu không hợp lệ -&gt; 400 | High | - | - | POST /api/users với &lt;name&gt;,&lt;identifier&gt;,&lt;password&gt; sai | HTTP 400; message 'Thông tin đăng ký không hợp lệ.' |
| TC-API-REG-005 | POST /api/users body thiếu/hỏng -&gt; 400 (không 500) | Medium | - | - | POST body: '{}' / JSON hỏng / chuỗi rỗng, Content-Type json | HTTP 400 |
| TC-API-REG-006 | POST /api/users sai Content-Type -&gt; 415 | Medium | - | - | POST body JSON nhưng Content-Type text/plain | HTTP 415 |
| TC-API-REG-008 | Đăng ký trên DB mới migrate (chưa seed role) vẫn phải trả 201, không 500 | High | - | DB trống, chưa seed role KhachHang | POST /api/users hợp lệ | HTTP 201 (hoặc ứng dụng tự tạo role khi thiếu). KHÔNG được 500 và không để lại user mồ côi |
| TC-API-ROLE-001 | Các endpoint phân quyền yêu cầu đăng nhập: không token -&gt; 401 | High | - | - | GET &lt;endpoint&gt; không Authorization | 401 (không phải 200 hay 403) |
| TC-API-SESS-002 | GET /api/sessions/current không token / token rác -&gt; 401 | High | - | - | GET với header Authorization = &lt;giá trị&gt; | 401 |
| TC-API-SESS-006 | DELETE /api/sessions/current không token -&gt; 401 | Medium | - | - | DELETE không header Authorization | 401 |
| TC-API-TLS-001 | Gọi API bằng HTTP bị chuyển hướng sang HTTPS (307), giữ nguyên đường dẫn | High | - | - | GET http://localhost/api/customer (không tự theo redirect) | 307; Location bắt đầu bằng https:// và kết thúc bằng /api/customer |
| TC-API-TLS-002 | Đăng nhập qua HTTP KHÔNG được xử lý: bị redirect và không trả token | High | - | Tài khoản đã tồn tại (đối chứng: login qua HTTPS thành công) | Đăng ký + login qua HTTPS (201)<br>POST /api/sessions qua HTTP | Qua HTTPS: 201. Qua HTTP: 307, body không chứa 'token' |
| TC-API-TLS-003 | Gọi qua HTTPS không bị redirect (không vòng lặp chuyển hướng) | Medium | - | - | POST /api/sessions với dữ liệu sai định dạng qua https://localhost | 400 (do logic nghiệp vụ), KHÔNG phải 307 |
| TC-API-TLS-004 | Môi trường Production gửi header HSTS khi truy cập HTTPS (host không phải localhost) | Medium | - | ASPNETCORE_ENVIRONMENT=Production | GET https://hotel.example/api/customer | Response có header Strict-Transport-Security chứa max-age= |

## Suite: SqlApi

| ID | Tiêu đề | Ưu tiên | Req | Điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|---|---|
| TC-SQL-BOOK-001 | Tạo giữ chỗ rồi đọc từ Location và danh sách | Medium | - | Khách đăng nhập; Standard còn chỗ | POST/GET /api/bookings; GET /api/bookings/{code}<br>Tạo booking 2 khách, 2 đêm; đọc Location, chi tiết và danh sách. | 201; Location đúng mã; 200 khi đọc; Held, 2 đêm, 2 khách, 500000/đêm, tổng 1000000, hạn giữ ở tương lai. |
| TC-SQL-BOOK-002 | Từ chối dữ liệu đặt phòng sai và loại không tồn tại | Medium | - | Khách đăng nhập; Standard tối đa 2 khách | POST /api/bookings<br>Tạo lần lượt với thiếu ngày trả, 3 khách và ID loại phòng không tồn tại; đọc danh sách. | 400, 400, 404 với thông báo tương ứng; danh sách vẫn rỗng. |
| TC-SQL-BOOK-003 | Hết chỗ và mở chỗ lại sau khi hủy | Medium | - | Suite có đúng 1 phòng; hai khách đăng nhập | POST /api/bookings; DELETE /api/bookings/{code}<br>A giữ Suite; B thử cùng khoảng ngày; A hủy; B thử lại. | 201, 409 hết phòng, 204, 201; booking mới thuộc B và có mã khác. |
| TC-SQL-BOOK-004 | Giới hạn ba lượt giữ chỗ đang hiệu lực | Medium | - | Khách đăng nhập; Standard còn chỗ | POST /api/bookings; GET /api/bookings<br>Một khách tạo bốn lượt giữ chỗ vào bốn khoảng ngày khác nhau. | Ba lần 201; lần thứ tư 409 vì giới hạn; danh sách có đúng 3 booking. |
| TC-SQL-BOOK-005 | Khách chỉ được xem và hủy booking của mình | Medium | - | A có booking; B, A và lễ tân có token | GET /api/bookings; GET/DELETE /api/bookings/{code}<br>B xem danh sách, chi tiết và hủy booking của A; thử xem với lễ tân và ẩn danh; A đọc lại. | B có danh sách rỗng, nhận 404 khi xem/hủy; lễ tân 403, ẩn danh 401; A vẫn thấy Held. |
| TC-SQL-BOOK-006 | Hủy giữ chỗ và từ chối hủy lần hai | Medium | - | Khách có giữ chỗ cho ngày tương lai | DELETE/GET /api/bookings/{code}<br>Hủy, xem lại, rồi gửi yêu cầu hủy lần nữa. | 204; GET 200 có Cancelled; lần hủy tiếp theo 409. |
| TC-SQL-BOOK-007 | Thanh toán mô phỏng bị tắt ngoài Development | Medium | - | Khách có booking Held; ứng dụng chạy Testing | POST /api/bookings/{code}/simulated-payment<br>Gọi mô phỏng thanh toán rồi đọc lại booking. | 404; booking vẫn Held. |
| TC-SQL-DB-001 | Khởi tạo schema SQL Server từ migrations | High | - | SQL Server có thể tạo cơ sở dữ liệu tạm riêng | Áp dụng migrations trên cơ sở dữ liệu mới, rồi kiểm tra danh sách migrations còn chờ. | MigrateAsync hoàn tất thành công, có migrations đã áp dụng và không còn migration chờ. |
| TC-SQL-DB-002 | Seed phòng và booking mẫu trên SQL Server | High | - | Schema từ model hiện tại trên SQL Server tạm | Chạy RoomSeeder rồi đọc phòng và booking mẫu. | Seed thành công; có phòng 101 và một booking đã xác nhận. |
| TC-SQL-PAY-001 | Tạo Checkout và xem bản ghi chờ thanh toán | Medium | - | Khách có booking Held giá 1000000; Stripe giả lập | GET/POST /api/bookings/{code}/payments<br>Đọc danh sách ban đầu; khởi tạo Checkout; đọc danh sách lại. | 200 với danh sách rỗng; 200 có URL Checkout, mã và hạn; danh sách có Card/Pending, đúng mã, số tiền 1000000, paidAt=null. |
| TC-SQL-PAY-002 | Chặn truy cập thanh toán của khách khác, nhân viên và khách ẩn danh | Medium | - | A có booking Held; có token B và lễ tân | GET/POST /api/bookings/{code}/payments<br>B gọi GET/POST trên booking A; thử GET/POST không token và với lễ tân; A đọc lại danh sách. | B nhận 404; không token 401; lễ tân 403; A đọc danh sách 200 và rỗng. |
| TC-SQL-PAY-003 | Từ chối tạo Checkout cho booking đã hủy | Medium | - | Khách đã hủy booking | POST /api/bookings/{code}/payments<br>Khởi tạo thanh toán rồi đọc danh sách thanh toán. | 409; danh sách vẫn rỗng. |
| TC-SQL-PAY-004 | Thanh toán thành công và xử lý callback lặp | Medium | - | Checkout đang Pending; cổng trả về giao dịch thành công đủ tiền | GET /api/payments/stripe/return<br>Gọi return hai lần với cùng session; đọc booking và danh sách thanh toán. | Hai lần 200, Succeeded/Confirmed; booking Confirmed; đúng một bản ghi Succeeded có paidAt. |
| TC-SQL-PAY-005 | Thanh toán thất bại giữ nguyên booking | Medium | - | Checkout Pending; cổng trả về giao dịch thất bại | GET /api/payments/stripe/return<br>Gọi return rồi đọc booking và lịch sử thanh toán. | 200, Failed/Held; booking Held; bản ghi Failed và paidAt=null. |
| TC-SQL-PAY-006 | Từ chối session không xác nhận được hoặc sai số tiền | Medium | - | Checkout Pending; có session không tồn tại và session sai số tiền | GET /api/payments/stripe/return<br>Gọi return cho session thiếu, session lạ và session lệch 1 VND; đọc lại booking và lịch sử. | Ba phản hồi 400; booking Held và thanh toán vẫn Pending. |
| TC-SQL-PAY-007 | Thông báo quay lại từ hủy Stripe Checkout | Medium | - | Checkout Pending; không cần token cho callback | GET /api/payments/stripe/cancel<br>Gọi URL cancel không token rồi xem booking và lịch sử bằng token khách. | 200 với thông báo hủy; booking Held; bản ghi vẫn Pending. |
| TC-SQL-ROOM-001 | Tìm phòng theo số khách, giá và phân trang | Medium | - | Danh mục phòng mẫu | GET /api/rooms<br>Tìm 3 khách, giá 800000–900000, ở 2 đêm, page=2, pageSize=1. | 200; 2 phòng phù hợp; trang 2 có phòng 202, tổng giá 1700000. |
| TC-SQL-ROOM-002 | Từ chối khoảng ngày và bộ lọc sai | Medium | - | Không cần đăng nhập | GET /api/rooms<br>Tìm với ngày nhận mà thiếu ngày trả, hoặc tìm với minPrice lớn hơn maxPrice. | 400; thông báo đúng cho từng bộ lọc sai. |
| TC-SQL-ROOM-003 | Xem phòng công khai và ẩn phòng bảo trì | Medium | - | Có phòng 101 và phòng bảo trì 103 | GET /api/rooms/{id}<br>Tra lần lượt ID của phòng 101, 103 và ID không có. | 200 với số phòng 101 và loại Standard; 404 cho hai ID còn lại. |
| TC-SQL-ROOM-004 | Danh sách loại phòng đang mở bán | Medium | - | Có Standard, Deluxe, Suite và loại ngừng bán | GET /api/room-types<br>Lấy danh sách loại phòng không dùng token. | 200; chỉ có Standard, Deluxe, Suite theo giá tăng dần. |
| TC-SQL-ROOM-005 | Chi tiết loại phòng và tồn kho theo ngày | Medium | - | Standard có 2 phòng hoạt động và 1 bảo trì | GET /api/room-types/{id}<br>Tra Standard không gửi ngày, rồi tra khoảng 2 đêm trong tương lai với 3 khách. | 200; tiện ích có Wi-Fi; lần đầu availability=null; lần sau 2 đêm, giá 1000000, 2 phòng, canAccommodate=false. |
| TC-SQL-ROOM-006 | Chi tiết loại phòng sai ngày hoặc không mở bán | Medium | - | Có loại hoạt động và loại ngừng bán | GET /api/room-types/{id}<br>Tra Standard với ngày trả bằng ngày nhận; tra loại ngừng bán với yêu cầu hợp lệ. | 400 cho ngày sai; 404 cho loại ngừng bán. |
| TC-SQL-ROOM-007 | Chi tiết nội bộ chỉ cho nhân viên được phân quyền | Medium | - | Có token khách và lễ tân; phòng 101 có booking mẫu sắp đến | GET /api/staff/rooms/{id}<br>Tra cùng ID với khách ẩn danh, khách đã đăng nhập và lễ tân; lễ tân tra thêm ID không có. | 401, 403, 200 và 404; phản hồi 200 có phòng 101 và mã BKDEMO1234. |
