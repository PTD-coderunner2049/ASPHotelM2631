# Luồng nghiệp vụ và cách đọc, sửa giao diện Aurora

Tài liệu này mô tả các luồng đang có trong code của dự án. Đường dẫn dưới đây tính từ thư mục gốc repository. Mở ứng dụng bằng `dotnet run --project ASPHotelM2631.Web`, rồi vào `http://localhost:5160/` (nếu terminal báo cổng khác thì dùng cổng đó). Trang gốc chuyển tới giao diện khách hàng.

## 1. Một màn hình hoạt động như thế nào?

```text
URL /aurora/pages/*.html
  → HTML khai báo data-role, #app, file CSS và file JS
  → app.js đọc vai trò và số trang trong #hash
  → file views.js / các file màn hình tạo HTML vào #app
  → người dùng bấm nút hoặc gửi form
  → handlers gọi core/api.js
  → Controller → Application → Infrastructure → database
  → core/store.js cập nhật dữ liệu; app.js render lại màn hình
```

CSS được trình duyệt tải từ thẻ `<link>` trong HTML; JS được tải từ thẻ `<script type="module">`. `app.js` là bộ điều phối giao diện, **không phải** nơi chứa toàn bộ bố cục. Phần lớn HTML người dùng nhìn thấy được tạo bằng template string trong các file JS của từng màn hình.

Các trang kế toán dùng [`accounting.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/accounting.js) riêng thay cho `app.js`. Mỗi file HTML kế toán đặt `data-accounting-page` để chọn đúng màn hình.

## 2. Mở đúng màn hình và tìm đúng file

Tất cả đường dẫn trong bảng bắt đầu bằng `http://localhost:5160/aurora/pages/`.

| Màn hình | URL | Nơi dựng nội dung chính | CSS |
| --- | --- | --- | --- |
| Trang chủ và tìm phòng | `customer.html#0`, `#1` | [`customer/room-pages.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/room-pages.js) | `base.css`, `customer.css` |
| Chi tiết phòng | `customer.html#2` | `customer/room-pages.js` | `base.css`, `customer.css` |
| Đặt phòng, booking của tôi, thanh toán | `customer.html#3` đến `#7` | [`customer/booking-pages.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/booking-pages.js) | `base.css`, `customer.css` |
| Đăng nhập, đăng ký, OTP | `account.html#0`, `#1`, `#2` | [`customer/account.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/account.js) | `base.css`, `customer.css` |
| Lễ tân: tổng quan, đặt tại quầy, booking, sự cố | `reception.html#0` đến `#3` | [`staff/reception.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/staff/reception.js), [`staff/shared.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/staff/shared.js) | `base.css`, `staff.css` |
| Buồng phòng: tổng quan, sơ đồ, cần dọn | `housekeeping.html#0` đến `#2` | [`staff/housekeeping.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/staff/housekeeping.js) | `base.css`, `staff.css` |
| Quản trị: danh mục, nhân viên, sự cố | `admin.html#0` đến `#5` | [`admin/views.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/admin/views.js) | `base.css`, `staff.css` |
| Kế toán: hóa đơn | `accounting.html` | [`accounting.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/accounting.js) | `base.css`, `staff.css`, `accounting.css` |
| Kế toán: doanh thu | `accounting-revenue.html` | `accounting.js` | `base.css`, `staff.css`, `accounting.css` |
| Kế toán: đối soát Stripe | `accounting-reconciliation.html` | `accounting.js` | `base.css`, `staff.css`, `accounting.css` |

Tên và thứ tự trang `#0`, `#1`... nằm trong [`js/core/config.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/config.js). File HTML tương ứng nằm ở [`wwwroot/aurora/pages/`](../ASPHotelM2631.Web/wwwroot/aurora/pages/). `#` chỉ đổi màn hình trong cùng một file HTML, còn ba trang kế toán là ba file HTML thật.

## 3. Các luồng nghiệp vụ

### 3.1. Đăng ký, đăng nhập và phân quyền

1. Khách mở `account.html#1`, nhập thông tin. Form `data-action="register"` gọi `POST /api/users`.
2. Khách nhập mã xác thực email: `POST /api/email-verifications/confirm`; nút gửi lại mã gọi `POST /api/email-verifications`.
3. Đăng nhập tại `account.html#0`: `POST /api/sessions` trả JWT, thời điểm hết hạn và vai trò. FE lưu phiên trong `sessionStorage` qua [`core/api.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/api.js), rồi chuyển đến trang theo vai trò.
4. Khi gọi API cần đăng nhập, `api(path, { auth: true })` gắn `Authorization: Bearer <token>`. `401` nghĩa là chưa có phiên hợp lệ; `403` nghĩa là có phiên nhưng vai trò không được phép. Đăng xuất gọi `DELETE /api/sessions/current` và xóa phiên ở FE.

FE: [`customer/account.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/account.js) dựng form; [`handlers/forms/authentication.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/authentication.js) xử lý gửi form; [`Controllers/Authorization/AuthController.cs`](../ASPHotelM2631.Web/Controllers/Authorization/AuthController.cs) nhận request. Các route `GET /api/customer`, `/api/reception`, `/api/housekeeping`, `/api/accounting`, `/api/manager`, `/api/admin` dùng để kiểm tra quyền theo vai trò.

### 3.2. Xem và tìm phòng

- `GET /api/room-types`: lấy loại phòng; `GET /api/room-types/{id}`: chi tiết loại phòng và giá/khả dụng theo ngày.
- `GET /api/rooms?checkIn=YYYY-MM-DD&checkOut=YYYY-MM-DD&guests=2`: tìm phòng theo ngày, số khách, loại phòng, giá và phân trang. `GET /api/rooms/{id}`: xem chi tiết **theo ID trong database**.
- Ví dụ `GET http://localhost:5160/api/rooms/1` là phòng có ID `1`. Nếu bạn muốn phòng mang số `101`, tìm `number: "101"` trong danh sách rồi dùng `id` trả về; ID và số phòng là hai trường khác nhau.
- Nhân viên xem trạng thái phòng ở `GET /api/staff/rooms/board`; lễ tân xem phòng trống cho kỳ ở cụ thể ở `GET /api/reception/rooms/availability`.

FE: [`customer/room-pages.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/room-pages.js) dựng thẻ phòng và chi tiết; [`handlers/forms/customer.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/customer.js) nhận bộ lọc; [`core/store.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/store.js) đổi dữ liệu API sang dữ liệu dùng để render.

### 3.3. Khách đặt phòng online và thanh toán

```text
Tìm phòng → xem loại phòng → chọn ngày và số khách
→ POST /api/bookings (gửi roomTypeId, không gửi roomId)
→ booking Held → POST /api/bookings/{code}/payments
→ chuyển sang Stripe → /api/payments/stripe/return
→ thanh toán thành công: booking Confirmed
→ khách xem tại GET /api/bookings và GET /api/bookings/{code}
```

Khách có thể hủy booking hợp lệ bằng `DELETE /api/bookings/{code}`. `GET /api/bookings/{code}/payments` trả lịch sử thanh toán của booking thuộc chính khách đó. `POST /api/bookings/{code}/simulated-payment` chỉ có ở môi trường Development để thử xác nhận mà không qua Stripe.

Booking online chọn **loại phòng**, chưa bắt buộc gán một phòng vật lý lúc tạo. Khi booking online đã xác nhận và đến ngày nhận phòng, tác vụ [`RoomPreparationWorker.cs`](../ASPHotelM2631.Web/RoomPreparationWorker.cs) kiểm tra mỗi phút. Mặc định từ **12:00 theo giờ UTC+7** (hai giờ trước giờ nhận phòng 14:00), nó chọn phòng phù hợp nếu chưa gán và đánh dấu `Dirty` để buồng phòng chuẩn bị. Phòng đã được đánh dấu sẵn sàng cho ngày đó không bị đánh dấu lại trong cùng ngày.

FE: `customer/booking-pages.js` dựng các màn hình; [`handlers/forms/customer.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/customer.js) tạo booking; [`handlers/click/bookings.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/click/bookings.js) bắt đầu thanh toán/hủy. Nút **Yêu cầu đổi phòng** của khách hiện chỉ hiện thông báo trên FE, chưa lưu yêu cầu vào backend; lễ tân đổi phòng qua luồng nhân viên bên dưới.

### 3.4. Lễ tân đặt phòng tại quầy và quản lý lưu trú

1. Lễ tân xem `GET /api/reception/rooms/availability` theo ngày nhận/trả, tạo khách qua `POST /api/reception/guests`, rồi tạo booking qua `POST /api/reception/bookings` với `roomId` cụ thể và kênh `WalkIn` hoặc `Phone`.
2. Booking tại quầy bắt đầu ở `Pending`; lễ tân xác nhận qua `POST /api/reception/bookings/{id}/confirm`. Lễ tân tự chọn phòng sẵn sàng, không dựa vào tác vụ chuẩn bị phòng online.
3. Trước check-in, lễ tân cập nhật CCCD/hộ chiếu ở `PUT /api/staff/bookings/{code}/guest`. `POST /api/staff/bookings/{code}/check-in` yêu cầu booking `Confirmed`, đúng ngày lưu trú và phòng sạch còn trống; phòng chuyển sang `Occupied`.
4. Trong kỳ ở, có thể `POST /api/staff/bookings/{code}/change-room` sang phòng cùng loại còn sẵn sàng hoặc `POST /api/staff/bookings/{code}/extend` để gia hạn ngày trả.
5. `POST /api/staff/bookings/{code}/check-out` kiểm tra đúng số tiền còn phải thu, ghi thanh toán nếu có, lập/cập nhật hóa đơn và chuyển phòng về `Dirty` để dọn.

FE: `staff/reception.js` dựng bảng booking, form tại quầy, chi tiết và cửa sổ đổi phòng; [`handlers/forms/reception.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/reception.js) tạo booking; [`handlers/forms/bookings.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/bookings.js) xác nhận/check-in/check-out/đổi phòng; [`Controllers/Stays/StaffBookingsController.cs`](../ASPHotelM2631.Web/Controllers/Stays/StaffBookingsController.cs) là các API lưu trú.

### 3.5. Buồng phòng và sự cố

Trạng thái phòng trong API là `Available` (sạch), `Dirty` (cần dọn), `Cleaning` (đang dọn), `Occupied` (đang ở), `Maintenance` (bảo trì/sự cố chặn phòng). Giao diện buồng phòng chia nhóm nổi bật theo các trạng thái này.

- Sau check-out, phòng chuyển `Dirty`. Booking online sắp đến giờ nhận phòng cũng có thể khiến phòng chuyển `Dirty` như mục 3.3.
- Buồng phòng xem `GET /api/housekeeping/rooms`, cập nhật bằng `PUT /api/housekeeping/rooms/{id}/status`, rồi đánh dấu `Available` khi đã dọn xong.
- Nút **Báo cáo sự cố** trên từng phòng gọi `POST /api/staff/rooms/{id}/incidents`. Sự cố chặn phòng chuyển phòng sang `Maintenance`; sự cố không chặn phòng vẫn được ghi nhận.
- Lễ tân và quản trị xem `GET /api/staff/incidents`, xử lý bằng `POST /api/staff/incidents/{id}/resolve`.

FE: `staff/housekeeping.js` dựng nhóm phòng/nút/modal; [`handlers/click/operations.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/click/operations.js) xử lý nút Đã dọn và xử lý sự cố; [`handlers/forms/incidents.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/handlers/forms/incidents.js) gửi báo cáo.

### 3.6. Kế toán và hóa đơn

Trang `accounting.html` tra cứu `GET /api/accounting/bookings/{code}/bill`, lập hóa đơn `POST /api/accounting/bookings/{code}/invoice`, điều chỉnh tiền phòng `PUT /api/accounting/invoices/{id}/adjust`, ghi dịch vụ `POST /api/accounting/bookings/{code}/services` và ghi thanh toán tại quầy `POST /api/accounting/bookings/{code}/payments`. Trang `accounting-revenue.html` gọi `GET /api/accounting/revenue`; trang `accounting-reconciliation.html` gọi `GET /api/accounting/reconciliation`.

Nút **Tải hóa đơn PDF** lấy dữ liệu hóa đơn từ API rồi tạo và tải file trong trình duyệt bằng [`accounting-pdf.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/accounting-pdf.js); không có trang in hóa đơn riêng. Các API nằm trong [`Controllers/Accounting/`](../ASPHotelM2631.Web/Controllers/Accounting/).

### 3.7. Quản trị danh mục và nhân viên

Trang `admin.html` quản lý loại phòng, phòng và dịch vụ qua các API `/api/admin/room-types`, `/api/admin/rooms`, `/api/admin/services`. Phần Nhân viên cho Admin cấp tài khoản, chọn vai trò và đặt lại mật khẩu; Manager không thấy phần quản lý nhân viên. Màn hình nằm trong `admin/views.js`, thao tác nằm trong [`admin/actions.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/admin/actions.js) và các handler admin; API nằm trong [`Controllers/Admin/`](../ASPHotelM2631.Web/Controllers/Admin/).

## 4. Cách đọc và sửa FE

| Muốn sửa | Mở file nào trước |
| --- | --- |
| Đổi tiêu đề trang, file CSS/JS được tải, `data-role` | File tương ứng trong `wwwroot/aurora/pages/` |
| Đổi thanh điều hướng, header, footer hoặc cách chuyển `#hash` | [`js/app.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/app.js), [`js/core/config.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/config.js) |
| Đổi chữ, bảng, nút, form trên màn hình | `js/customer/`, `js/staff/`, `js/admin/views.js` hoặc `js/accounting.js` theo bảng ở mục 2 |
| Đổi màu, khoảng cách, responsive | `css/base.css` (chung), `css/customer.css`, `css/staff.css`, `css/accounting.css` (theo vai trò) |
| Đổi hành động khi bấm nút | `js/handlers/click-actions.js` rồi file trong `js/handlers/click/` |
| Đổi hành động khi gửi form | `js/handlers/form-actions.js` rồi file trong `js/handlers/forms/` |
| Đổi URL API, body request, xử lý lỗi/đăng nhập | Nơi gọi `api(...)`, [`js/core/api.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/api.js) |
| Đổi cách FE đọc tên trường/trạng thái từ API | [`js/core/store.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/store.js) |
| Đổi mẫu PDF | `js/accounting-pdf.js` |

**Ví dụ tìm một nút:** mở màn hình cần sửa, tìm nguyên văn chữ trên nút bằng VS Code (`Ctrl+Shift+F`) hoặc `rg -n 'Báo cáo sự cố' ASPHotelM2631.Web/wwwroot/aurora`. Trong HTML được dựng, nút thường có `data-click="..."`; form có `data-action="..."`. Tra tên đó ở `click-actions.js` hoặc `form-actions.js`, rồi theo hàm được import đến file xử lý. Tìm `api("/api/...`) trong handler để biết controller nào nhận request. Nếu chỉ đổi chữ/bố cục, sửa file dựng màn hình và CSS tương ứng; nếu đổi hành vi, kiểm tra cả handler, API và dữ liệu trả về.

**Ví dụ cụ thể:** muốn đổi dòng mô tả nhóm “Phòng cần dọn”, sửa mảng `groups` trong `staff/housekeeping.js`. Muốn đổi màu nhóm này, sửa `.housekeeping-group--dirty` trong `css/staff.css`. Muốn đổi hành động nút “Đã dọn”, xem `handlers/click/operations.js` và `RoomOperationsController`.

Khi kiểm tra thay đổi, tải lại đúng URL ở mục 2; mở DevTools (`F12`) để xem **Console** nếu JS lỗi và **Network** nếu API trả lỗi. `401` thường là phiên hết hạn/chưa đăng nhập, `403` là sai vai trò, `404` có thể do sai đường dẫn hoặc ID. Nếu trang trắng, kiểm tra thẻ `<script type="module">`, `data-role`, phần tử `id="app"`, import JS và lỗi trong Console.
