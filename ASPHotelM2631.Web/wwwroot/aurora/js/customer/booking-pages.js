import { getSession } from "../core/api.js";
import { db, money, esc, date } from "../core/store.js";
import { field, select, panel, form, table, pill, btn } from "../core/ui.js";
import { container } from "./shared.js";

export function renderBookingPage(page, ctx) {
  const room = db.rooms.find((item) => item.id === ctx.room) || db.rooms[0];
  const booking = db.bookings.find((item) => item.id === ctx.booking);

  if (page === 3) {
    if (!room)
      return container(panel("Chưa có phòng", btn("Tìm phòng", "go", 1)));
    if (getSession()?.user?.role !== "KhachHang") {
      return container(
        panel(
          "Đăng nhập để đặt phòng",
          '<a class="btn-link" href="account.html#0">Đăng nhập tài khoản khách hàng</a>',
        ),
      );
    }
    return container(
      panel(
        "Thông tin đặt phòng",
        `<p>${esc(room.name)} · ${money(room.price)} / đêm</p>
      ${form(
        field(
          "start",
          "Nhận phòng",
          "date",
          ctx.start || date(),
          `min="${date()}"`,
        ) +
          field("end", "Trả phòng", "date", ctx.end || date(1)) +
          select(
            "guests",
            "Số khách",
            Array.from({ length: room.capacity }, (_, i) => i + 1),
            ctx.guests || 2,
          ),
        "book",
        "Xác nhận đặt phòng",
      )}`,
      ),
    );
  }

  if (page === 4) {
    if (getSession()?.user?.role !== "KhachHang") {
      return container(
        panel(
          "Đặt phòng của tôi",
          '<a class="btn-link" href="account.html#0">Đăng nhập để xem booking</a>',
        ),
      );
    }
    return container(
      panel(
        "Đặt phòng của tôi",
        table(
          ["Mã", "Loại phòng", "Nhận", "Trả", "Trạng thái", ""],
          db.bookings.map((item) => [
            esc(item.id),
            esc(item.room),
            esc(item.start),
            esc(item.end),
            pill(item.status),
            btn("Chi tiết", "booking", item.id),
          ]),
        ),
      ),
    );
  }

  if (!booking)
    return container(panel("Chọn booking", btn("Danh sách booking", "go", 4)));

  if (page === 5) {
    const canCancel = ["Held", "Pending", "Confirmed"].includes(
      booking.rawStatus,
    );
    const canRequestMove = ["Pending", "Confirmed", "CheckedIn"].includes(
      booking.rawStatus,
    );
    return container(
      panel(
        `Chi tiết ${esc(booking.id)}`,
        `<div class="booking-meta">
      <div><strong>Khách:</strong> ${esc(booking.guest)}</div>
      <div><strong>Loại phòng:</strong> ${esc(booking.room)}</div>
      <div><strong>Check-in:</strong> ${esc(booking.start)}</div>
      <div><strong>Check-out:</strong> ${esc(booking.end)}</div>
      <div><strong>Tổng tiền:</strong> ${money(booking.total)}</div>
      <div>${pill(booking.status)}</div></div>
      <div class="actions">${canCancel ? btn("Thanh toán", "go", 6, "primary") : ""}
      ${canRequestMove ? btn("Yêu cầu đổi phòng", "requestRoomChange", booking.id, "secondary") : ""}
      ${canCancel ? btn("Hủy booking", "cancelBooking", booking.id, "danger") : ""}</div>`,
      ),
    );
  }

  if (page === 6) {
    return container(
      panel(
        "Thanh toán",
        `<p>Booking ${esc(booking.id)} · ${money(booking.total)}</p>
      <p>Bạn sẽ được chuyển đến cổng thanh toán Stripe.</p>
      ${btn("Tiếp tục thanh toán", "pay", booking.id, "primary")}`,
      ),
    );
  }

  const paymentStatus = new URLSearchParams(location.search).get("status");
  return container(
    panel(
      "Kết quả thanh toán",
      `<p>Mã booking: ${esc(booking.id)}</p>
    <p>Trạng thái: ${esc(paymentStatus || booking.status)}</p>
    ${btn("Về đặt phòng của tôi", "go", 4)}`,
    ),
  );
}
