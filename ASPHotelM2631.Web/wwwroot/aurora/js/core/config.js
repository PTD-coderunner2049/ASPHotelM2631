export const roles = {
  customer: [
    "Khách hàng",
    [
      "Trang chủ",
      "Tìm phòng",
      "Chi tiết phòng",
      "Đặt phòng",
      "Đặt phòng của tôi",
      "Chi tiết booking",
      "Thanh toán",
      "Kết quả thanh toán",
    ],
  ],
  account: ["Tài khoản", ["Đăng nhập", "Đăng ký", "Xác thực OTP", "Quên mật khẩu"]],
  accounting: ["Kế toán", ["Hóa đơn và thanh toán", "Báo cáo doanh thu", "Đối soát giao dịch Stripe"]],
  reception: [
    "Lễ tân",
    ["Tổng quan", "Đặt phòng tại quầy", "Danh sách booking", "Sự cố phòng"],
  ],
  housekeeping: [
    "Buồng phòng",
    ["Tổng quan", "Sơ đồ phòng", "Danh sách cần dọn"],
  ],
  admin: [
    "Quản trị",
    ["Tổng quan", "Loại phòng", "Phòng", "Dịch vụ", "Nhân viên", "Sự cố phòng"],
  ],
};
