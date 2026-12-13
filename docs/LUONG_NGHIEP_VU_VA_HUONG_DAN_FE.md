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

## 5. Bắt đầu từ thứ đang nhìn thấy trên giao diện

Phần này dành cho lúc bạn chỉ muốn sửa **chữ, vị trí, bố cục, màu hoặc kích thước**. Bước đầu tiên là tìm nơi tạo ra phần nhìn thấy; chưa cần đọc controller hay handler.

### 5.1. Quy trình tìm trong VS Code

1. Nhìn thanh địa chỉ trình duyệt và ghi lại tên file HTML cùng số sau dấu `#`. Ví dụ `customer.html#1` là màn hình **Tìm phòng**; `housekeeping.html#2` là **Danh sách cần dọn**. Ba màn hình kế toán dùng ba file HTML riêng.
2. Tra bảng ở mục 2 để biết file JS dựng nội dung và file CSS của màn hình. Nếu chỉ đổi chữ trên một nút hoặc tiêu đề, mở file JS dựng nội dung trước.
3. Nhấn `Ctrl+Shift+F` trong VS Code, nhập **đúng dòng chữ đang nhìn thấy** (ví dụ `Áp dụng`). Đặt phạm vi tìm kiếm là `ASPHotelM2631.Web/wwwroot/aurora` nếu kết quả có nhiều file tài liệu hoặc test. Chọn kết quả trong `js/customer`, `js/staff`, `js/admin` hoặc `js/accounting.js`.
4. Đọc vài dòng bao quanh kết quả. Chuỗi HTML có thẻ `<div>`, `<section>`, `<button>` là chỗ dựng bố cục. Nếu chỉ thấy `btn("...")` hoặc `form(..., "Nhãn nút")`, đó là chỗ **truyền chữ và vị trí**; hàm `btn()`/`form()` trong `js/core/ui.js` tạo thẻ HTML cuối cùng.
5. Muốn đổi màu, viền, khoảng cách: tìm `class="..."` trong đoạn HTML vừa thấy; dùng `Ctrl+Shift+F` tìm tên class (có dấu chấm ở đầu, ví dụ `.results`) trong `css/`. Thử `base.css` cho thành phần chung, rồi CSS theo vai trò.
6. Sửa và tải lại đúng URL. Nếu nội dung chưa đổi, nhấn `Ctrl+F5` để làm mới file JS/CSS đã được trình duyệt lưu đệm. Mở `F12 → Elements` để kiểm tra class và `F12 → Console` nếu trang trống.

**Mẹo phân biệt kết quả tìm kiếm:** file trong `docs/` chỉ giải thích, file trong `tests/` chỉ kiểm tra. Phần giao diện đang chạy nằm dưới `ASPHotelM2631.Web/wwwroot/aurora/`. Kết quả có chữ trùng trong tài liệu không phải nơi sửa giao diện.

### 5.2. Ví dụ 1: nút “Áp dụng” trong bộ lọc Tìm phòng

Mở `http://localhost:5160/aurora/pages/customer.html#1`. Ở cột **Bộ lọc**, nút **Áp dụng** được đặt trong nhánh `if (page === 1)` của [`js/customer/room-pages.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/room-pages.js). Tìm chữ `Áp dụng` sẽ thấy lệnh `form(..., "filter", "Áp dụng")`. Tại đây sửa nhãn nút, thứ tự trường **Giá tối đa** / **Sắp xếp**, hoặc bố cục `<aside>` và `<section>`.

Hàm [`form()` trong `js/core/ui.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/core/ui.js) sinh thẻ `<form data-action="filter">` và `<button>` chung. Chỉ mở file này nếu muốn đổi cấu trúc của **mọi form** dùng helper đó. CSS của vùng danh sách và bộ lọc nằm ở [`css/customer.css`](../ASPHotelM2631.Web/wwwroot/aurora/css/customer.css) và phần dùng chung ở [`css/base.css`](../ASPHotelM2631.Web/wwwroot/aurora/css/base.css). Tìm `.results`, `.searchbox`, `.formgrid` và quy tắc `button`.

Ví dụ: chỉ đổi chữ **Áp dụng** thành **Lọc phòng** thì sửa chuỗi cuối của lệnh `form()` trong `room-pages.js`. Chỉ muốn bộ lọc rộng hơn thì tìm `.results` trong CSS. Không cần mở `handlers/forms/customer.js` cho hai thay đổi này.

### 5.3. Ví dụ 2: các nhóm phòng và nút “Báo cáo sự cố”

Mở `housekeeping.html#1` hoặc `#2`. Trong [`js/staff/housekeeping.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/staff/housekeeping.js), mảng `groups` giữ tiêu đề và mô tả của các khối **Phòng cần dọn**, **Phòng đang dọn**, **Phòng có sự cố**. Hàm `roomTile(room)` tạo từng thẻ phòng và đặt nút **Đã dọn** / **Báo cáo sự cố**. Hàm `issueModal(ctx)` dựng cửa sổ báo cáo hiện lên sau khi bấm.

Muốn đổi câu mô tả hoặc thứ tự nhóm thì sửa `groups`. Muốn đổi chữ/vị trí nút thì sửa `roomTile()`. Muốn đổi lời hướng dẫn trong cửa sổ báo cáo thì sửa `issueModal()`. Màu và đường viền nhóm nằm ở [`css/staff.css`](../ASPHotelM2631.Web/wwwroot/aurora/css/staff.css): tìm `.housekeeping-group--dirty`, `.housekeeping-group--cleaning`, `.housekeeping-group--issue`. Màu thẻ phòng tìm `.roomtile`.

### 5.4. Ví dụ 3: nút “Đổi phòng” của lễ tân

Mở `reception.html#2` và chọn một booking. Tìm `Đổi phòng` trong [`js/staff/reception.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/staff/reception.js). Nút có `btn("Đổi phòng", "openMoveModal", ...)`; hộp thoại đổi phòng ở `moveModal(...)` cùng file. Nếu chỉ đổi chữ, vị trí hoặc các nhãn trong hộp thoại thì sửa tại đây. Phần trình bày dùng `css/staff.css` và `css/base.css`. Khi muốn thay đổi việc chọn/phê duyệt phòng mới, lúc đó mới theo `openMoveModal` trong handler và API `POST /api/staff/bookings/{code}/change-room`.

### 5.5. Ví dụ 4: màn hình đăng nhập và ba trang kế toán

Mở `account.html#0`: khối chào mừng, hai tab và form đăng nhập nằm trong [`js/customer/account.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/customer/account.js). Mở `account.html#1` hoặc `#2` để xem cùng file ở nhánh trang khác. Thanh trên cùng và nút **Đăng xuất** được `js/app.js` dựng chung; phần style ở `css/customer.css`/`css/base.css`.

Với kế toán, `accounting.html`, `accounting-revenue.html`, `accounting-reconciliation.html` là **ba file HTML riêng**; mỗi file khai báo `data-accounting-page` khác nhau. [`js/accounting.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/accounting.js) đọc thuộc tính đó để dựng sidebar và nội dung đúng trang. Sửa chữ, bảng, ô nhập ở `accounting.js`; sửa kiểu trình bày ở [`css/accounting.css`](../ASPHotelM2631.Web/wwwroot/aurora/css/accounting.css). Sửa bố cục file hóa đơn PDF ở [`js/accounting-pdf.js`](../ASPHotelM2631.Web/wwwroot/aurora/js/accounting-pdf.js).

## 6. Từ file HTML đến phần nhìn thấy: bản đồ đường đi

```text
Trình duyệt mở /aurora/pages/customer.html#1
  → customer.html nạp base.css, customer.css, tạo <div id="app">
  → customer.html nạp js/app.js
  → app.js đọc <body data-role="customer"> và #1
  → core/config.js cho biết #1 là "Tìm phòng"
  → customer/views.js chọn renderRoomPage(1, ctx)
  → customer/room-pages.js trả về HTML của bộ lọc và danh sách phòng
  → core/ui.js tạo thẻ form/nút dùng chung; customer/shared.js tạo thẻ phòng
  → app.js gắn kết quả vào #app; trình duyệt áp dụng CSS
```

`data-role` là thuộc tính HTML do dự án tự khai báo, trình duyệt cho JS đọc qua `document.body.dataset.role`; nó không tự cấp quyền. Backend xác thực token và vai trò qua `Program.cs` và `[Authorize]` trên API. `#app` là một phần tử rỗng để JS chèn giao diện. `#1` là số thứ tự trong mảng trang ở `core/config.js`, bắt đầu từ 0; nó không phải số phòng, ID database hay số trang phân trang của API.

`ctx` trong `app.js` là bộ nhớ tạm của giao diện hiện tại: trang đang xem, phòng/booking đang chọn, bộ lọc, hộp thoại đang mở. Khi tải lại trang, dữ liệu tạm này có thể mất. Dữ liệu khách sạn thực được lấy bằng API rồi đưa vào `db` của `core/store.js` để màn hình dùng. Vì vậy, sửa nhãn hoặc bố cục ở file dựng màn hình; sửa tên/trạng thái dữ liệu hiển thị nếu do ánh xạ API ở `core/store.js`.

**Chỗ nào trong file HTML?** Thư mục [`wwwroot/aurora/pages/`](../ASPHotelM2631.Web/wwwroot/aurora/pages/) chứa các thẻ `<link rel="stylesheet">`, `<body data-role="...">`, `<div id="app"></div>` và `<script type="module" src="../js/app.js">` (trang kế toán dùng `../js/accounting.js`). HTML ở đây là vỏ trang; các bảng, thẻ phòng, form và nút bạn nhìn thấy phần lớn được ghép trong file JS. CSS được tải bởi `<link>` khi trang mở; không phải JS gọi CSS sau khi chạy.

## 7. Khi cần lần tiếp xuống API và database

Sau khi xác định file dựng giao diện, chỉ theo các bước dưới đây nếu bạn muốn đổi **hành động hoặc dữ liệu**, ví dụ bấm nút mà không lưu, trường giá hiển thị sai, API trả lỗi.

```text
Chữ/nút trong JS dựng màn hình
  → data-click="tên" hoặc form data-action="tên"
  → js/handlers/click-actions.js hoặc js/handlers/form-actions.js
  → file con trong handlers/click/ hoặc handlers/forms/
  → api("/api/...") qua js/core/api.js
  → Controllers/.../*.cs tìm [Route] và [HttpGet/Post/Put/Delete]
  → Application/... service, Infrastructure/... store, database
  → js/core/store.js refresh dữ liệu và app.js render lại
```

| Điều nhìn thấy | Nơi sửa giao diện trước | API / controller cần xem nếu đổi hành vi |
| --- | --- | --- |
| Đăng ký / đăng nhập | `customer/account.js` | `POST /api/users`, `POST /api/sessions` → `Authorization/AuthController.cs` |
| Bộ lọc và thẻ phòng | `customer/room-pages.js`, `customer/shared.js` | `GET /api/rooms`, `GET /api/room-types` → `Rooms/RoomsController.cs` |
| Chi tiết phòng | `customer/room-pages.js` | `GET /api/rooms/{id}` → `Rooms/RoomsController.cs` |
| Tạo booking online | `customer/booking-pages.js` | `POST /api/bookings` → `Bookings/BookingsController.cs` |
| Thanh toán Stripe | `customer/booking-pages.js` | `POST /api/bookings/{code}/payments` → `Payment/PaymentsController.cs` |
| Đặt phòng tại quầy | `staff/reception.js` | `POST /api/reception/bookings` → `Controllers/ReceptionController.cs` |
| Đổi phòng, check-in, check-out | `staff/reception.js` | `POST /api/staff/bookings/{code}/...` → `Stays/StaffBookingsController.cs` |
| Sơ đồ phòng, báo cáo sự cố | `staff/housekeeping.js` | `/api/housekeeping/rooms`, `/api/staff/rooms/{id}/incidents` → `Rooms/RoomOperationsController.cs` |
| Hóa đơn, doanh thu, đối soát | `accounting.js`, `accounting-pdf.js` | `/api/accounting/...` → các controller trong `Controllers/Accounting/` |
| Danh mục và tài khoản nhân viên | `admin/views.js` | `/api/admin/...` → các controller trong `Controllers/Admin/` |

Để tìm controller chính xác, tìm **đoạn route** như `change-room` bằng `Ctrl+Shift+F` trong `ASPHotelM2631.Web/Controllers/`. `GET` đọc dữ liệu, `POST` tạo/thực hiện thao tác, `PUT` cập nhật, `DELETE` hủy/xóa tùy endpoint. Trong DevTools → Network, chọn request để xem URL, HTTP method, request body, status và response; việc này giúp nối nút trên màn hình với route thực tế.

**Lưu ý về phòng:** `GET /api/rooms/1` dùng ID bằng 1 trong database, không phải "phòng số 1". Số hiển thị trên thẻ phòng nằm ở thuộc tính `number`; muốn biết ID của phòng mang số nào, xem dữ liệu trả về từ `GET /api/rooms` hoặc Network.

## 8. Các luồng API theo thứ tự thao tác

### 8.1. Tài khoản và quyền

`account.html#1` → `POST /api/users` → nhận mã email (`POST /api/email-verifications`, `POST /api/email-verifications/confirm`) → `account.html#0` → `POST /api/sessions` → FE giữ token trong `sessionStorage` → gọi API có `Authorization: Bearer ...`. `GET /api/sessions/current` xem phiên; `DELETE /api/sessions/current` đăng xuất. Các API vai trò trong `RoleAccessController.cs` chỉ cho đúng vai trò vào. `401` là token thiếu/sai/hết hạn; `403` là vai trò không đủ quyền.

### 8.2. Tìm phòng → booking online → Stripe

`customer.html#1` → `GET /api/rooms` và `GET /api/room-types` → chọn loại phòng, ngày ở, số khách → `POST /api/bookings` với `roomTypeId` → trạng thái Held → `POST /api/bookings/{code}/payments` → trang Stripe → `GET /api/payments/stripe/return` → nếu thanh toán thành công booking Confirmed → `GET /api/bookings/{code}` và `GET /api/bookings/{code}/payments` để xem kết quả. Có thể xem danh sách ở `GET /api/bookings` và hủy booking hợp lệ ở `DELETE /api/bookings/{code}`. Booking online không chọn phòng vật lý ngay khi tạo.

### 8.3. Phòng sắp check-in online → buồng phòng

`RoomPreparationWorker.cs` chạy định kỳ; gần giờ check-in (cấu hình mặc định trước 2 giờ) nó gọi `OnlineArrivalPreparationJob.cs` để gán phòng phù hợp nếu cần và đánh dấu `Dirty`. `housekeeping.html#2` đọc `GET /api/housekeeping/rooms`, hiển thị nhóm **Phòng cần dọn**. Sau khi dọn, buồng phòng dùng `PUT /api/housekeeping/rooms/{id}/status` để chuyển `Available`. Booking lễ tân tạo tại quầy dùng phòng đã sẵn sàng do lễ tân chọn, không đi qua bước tự gán này.

### 8.4. Lễ tân đặt tại quầy → khách ở → trả phòng

`reception.html#1` → `GET /api/reception/rooms/availability` → `POST /api/reception/guests` → `POST /api/reception/bookings` gửi `roomId` → `POST /api/reception/bookings/{id}/confirm` → `PUT /api/staff/bookings/{code}/guest` để ghi giấy tờ → `POST /api/staff/bookings/{code}/check-in` → nếu cần, `POST .../change-room` hoặc `POST .../extend` → `POST .../check-out`. Sau check-out, phòng trở thành `Dirty`; hóa đơn và thanh toán được ghi theo số tiền thực phải thu. Danh sách/chi tiết nhân viên ở `GET /api/staff/bookings` và `GET /api/staff/bookings/{code}`.

### 8.5. Sự cố phòng → lễ tân/quản trị xử lý

Từ thẻ phòng ở `housekeeping.html`, bấm **Báo cáo sự cố** → điền mô tả và chọn có khóa phòng hay không → `POST /api/staff/rooms/{id}/incidents`. Lễ tân và quản trị xem `GET /api/staff/incidents`, rồi xử lý bằng `POST /api/staff/incidents/{id}/resolve`. Nếu sự cố chặn phòng, trạng thái phòng là `Maintenance`; nhóm **Phòng có sự cố** trên giao diện buồng phòng phản ánh trạng thái này.

### 8.6. Kế toán → hóa đơn PDF, doanh thu và đối soát

`accounting.html` dùng `GET /api/accounting/invoices` và `GET /api/accounting/bookings/{code}/bill` → có thể thêm dịch vụ bằng `POST /api/accounting/bookings/{code}/services`, hủy mục dịch vụ bằng `DELETE /api/accounting/services/{id}`, lập hóa đơn bằng `POST /api/accounting/bookings/{code}/invoice`, điều chỉnh bằng `PUT /api/accounting/invoices/{id}/adjust`, ghi thanh toán bằng `POST /api/accounting/bookings/{code}/payments`. Nút tải PDF dùng `accounting-pdf.js` tạo file ở trình duyệt từ dữ liệu hóa đơn. `accounting-revenue.html` gọi `GET /api/accounting/revenue`; `accounting-reconciliation.html` gọi `GET /api/accounting/reconciliation`.

## 9. Danh sách file cần nhớ

| Việc cần làm | File/thư mục mở trước |
| --- | --- |
| Xem HTML bắt đầu ở đâu, CSS/JS được nạp thế nào | `ASPHotelM2631.Web/wwwroot/aurora/pages/*.html` |
| Tìm thứ tự `#0`, `#1` và tên trang | `ASPHotelM2631.Web/wwwroot/aurora/js/core/config.js` |
| Sửa header/sidebar chung, cách ghép màn hình | `ASPHotelM2631.Web/wwwroot/aurora/js/app.js` |
| Sửa màn hình khách: phòng/booking/tài khoản | `ASPHotelM2631.Web/wwwroot/aurora/js/customer/` |
| Sửa màn hình lễ tân/buồng phòng | `ASPHotelM2631.Web/wwwroot/aurora/js/staff/` |
| Sửa màn hình quản trị | `ASPHotelM2631.Web/wwwroot/aurora/js/admin/views.js` |
| Sửa màn hình kế toán và file PDF | `ASPHotelM2631.Web/wwwroot/aurora/js/accounting.js`, `accounting-pdf.js` |
| Sửa màu, kích thước, khoảng cách | `ASPHotelM2631.Web/wwwroot/aurora/css/` |
| Sửa thẻ form, nút, bảng dùng chung | `ASPHotelM2631.Web/wwwroot/aurora/js/core/ui.js` |
| Theo dữ liệu API lên giao diện | `ASPHotelM2631.Web/wwwroot/aurora/js/core/store.js` |
| Theo thao tác nhấp/gửi form | `ASPHotelM2631.Web/wwwroot/aurora/js/handlers/` |
| Theo route backend và quyền | `ASPHotelM2631.Web/Controllers/`, `ASPHotelM2631.Web/Program.cs` |

**Cách nhớ ngắn:** thấy chữ hay khối trên màn hình → tìm đúng file JS dựng màn hình → nhìn `class` để tìm CSS. Chỉ khi cần sửa dữ liệu hoặc hành động mới theo `data-click`/`data-action` xuống handler, API và controller.
