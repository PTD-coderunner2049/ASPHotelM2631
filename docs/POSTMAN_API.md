# Kiểm thử API bằng Postman

Import hai file trong thư mục `postman/`:

1. `ASPHotelM2631.collection.json`
2. `ASPHotelM2631.local.postman_environment.json`

Chọn environment **ASPHotelM2631 Local Development**, chạy ứng dụng ở `Development`, kiểm tra `baseUrl` đúng với cổng đang dùng (mặc định `http://localhost:5160`). Database Development sẽ được seed tự động.

## Thứ tự chạy

1. Chạy folder **01 Authorization - smoke** để đăng nhập sáu vai trò và lưu JWT vào environment.
2. Chạy các folder **02 Rooms - smoke**, **03 Bookings - smoke**, **04 Stays - smoke**, **05 Payment - smoke**. Chúng chỉ đọc dữ liệu, ngoài hai request kiểm tra đăng nhập sai và đăng ký trùng ở folder Authorization; hai request đó không tạo dữ liệu.
3. Các folder **Manual** chứa thao tác ghi dữ liệu. Chạy từng request trên database thử. Trong folder Rooms, dọn phòng 105 trước khi chạy check-in `BKSCN00003`. Sau đó có thể thử đổi phòng, gia hạn, check-out, báo cáo và xử lý sự cố.

Folder **Manual - Stripe** có request tạo Checkout thật. Chỉ chạy khi cấu hình **Stripe test key**. Không chạy request này sau thao tác giả lập thanh toán hoặc hủy cùng booking.

Collection dùng các booking mẫu từ [DEMO_SEED.md](DEMO_SEED.md). Script trong collection tự tạo ngày theo giờ khách sạn UTC+7, lưu token sau đăng nhập, và lấy ID phòng, khách, booking từ các response. Các biến token nằm trong environment của Postman sau khi chạy; không commit environment đã xuất ra nếu nó chứa token thật.

Nếu sửa danh sách request, cập nhật `tools/generate-postman.mjs` rồi chạy:

```powershell
node tools/generate-postman.mjs
```
