# Dữ liệu mẫu Development

Khi chạy ứng dụng ở môi trường `Development`, ứng dụng áp dụng migration rồi tạo dữ liệu mẫu. Seed có thể chạy lại: các bản ghi dùng mã cố định và không ghi đè các thay đổi đã có. Môi trường khác không tạo dữ liệu mẫu.

## Dữ liệu nền

- 9 tầng, mỗi tầng 5 phòng (`101`–`905`), tổng cộng 45 phòng.
- 4 loại phòng: Standard, Deluxe, Suite và Retired (ngừng hoạt động).
- 10 dịch vụ, 3 mức giá theo mùa.
- 6 tài khoản thử cho các vai trò Khách hàng, Lễ tân, Buồng phòng, Kế toán, Quản lý và Admin do `IdentitySeeder` tạo.

## Tình huống đặt phòng

| Mã | Tình huống |
| --- | --- |
| `BKSCN00001` | Online đang chờ, chưa xếp phòng |
| `BKSCN00002` | Online giữ chỗ, thanh toán VNPay đang chờ |
| `BKSCN00003` | Online đã xác nhận, phòng gần ngày check-in cần dọn, đã đặt cọc Stripe |
| `BKSCN00004` | Online đã xác nhận cho kỳ nghỉ tương lai, đặt cọc chuyển khoản |
| `BKSCN00005` | Khách tại quầy đã check-in, nhiều dịch vụ, một dịch vụ bị hủy, hóa đơn đã trả đủ |
| `BKSCN00006` | Khách đặt qua điện thoại đã check-in, nhiều dịch vụ, hóa đơn còn dư nợ |
| `BKSCN00007` | Online đã check-out, phòng cần dọn, hóa đơn trả đủ qua VNPay |
| `BKSCN00008` | Khách tại quầy đã check-out, hóa đơn trả đủ bằng tiền mặt |
| `BKSCN00009` | Online đã hủy, có đặt cọc và hoàn tiền |
| `BKSCN00010` | Đặt qua điện thoại đang chờ, lễ tân đã chọn phòng sẵn sàng |
| `BKSCN00011` | Khách tại quầy đã xác nhận cho ngày tiếp theo, đã đặt cọc |
| `BKSCN00012` | Online đang chờ sau giao dịch Stripe thất bại |
| `BKSCN00013` | Online giữ chỗ đã hết hạn, giao dịch Momo vẫn đang chờ |

Ngoài ra còn có 5 booking mẫu `BKDEMO...` đã có từ seed cũ. Các sự cố mẫu gồm một sự cố chặn phòng, một sự cố chưa xử lý không chặn phòng và một sự cố đã xử lý.

Các ngày trong booking mới được tính từ ngày seed lần đầu theo giờ khách sạn (UTC+7). Seed không tự đẩy ngày về tương lai ở các lần chạy sau, để giữ nguyên các booking và giao dịch đã tạo.
