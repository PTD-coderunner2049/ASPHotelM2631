import { getSession } from "../core/api.js";
import { db, money, esc, date } from "../core/store.js";
import { panel, table, pill, btn } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { container } from "./shared.js";

export function renderBookingPage(page, ctx) {
  const room = db.rooms.find((item) => item.id === ctx.room) || db.rooms[0];
  const booking = db.bookings.find((item) => item.id === ctx.booking);

  if (page === 3) {
    if (!room)
      return container(panel("Chưa có phòng", btn("Tìm phòng", "go", 1)));
    if (getSession()?.user?.role !== "KhachHang") {
      return container(panel(
        "Đăng nhập để đặt phòng",
        '<a class="btn-link" href="account.html#0">Đăng nhập tài khoản khách hàng</a>',
      ));
    }
    const selectedGuests = ctx.guests || 2;
    const guestOptions = Array.from({ length: room.capacity }, (_, index) => index + 1)
      .map((value) => `<option value="${value}" ${String(value) === String(selectedGuests) ? "selected" : ""}>${value}</option>`)
      .join("");
    return renderTemplate("customer-booking-create", {
      roomName: esc(room.name),
      price: money(room.price),
      start: esc(ctx.start || date()),
      minStart: date(),
      end: esc(ctx.end || date(1)),
      checkInTime: esc(ctx.checkInTime || "14:00"),
      checkOutTime: esc(ctx.checkOutTime || "12:00"),
      guestOptions,
    });
  }

  if (page === 4) {
    if (getSession()?.user?.role !== "KhachHang") {
      return container(panel(
        "Đặt phòng của tôi",
        '<a class="btn-link" href="account.html#0">Đăng nhập để xem booking</a>',
      ));
    }
    return renderTemplate("customer-booking-list", {
      table: table(
        ["Mã", "Loại phòng", "Nhận", "Trả", "Trạng thái", ""],
        db.bookings.map((item) => [
          esc(item.id), esc(item.room), `${esc(item.start)} ${esc(item.checkInTime)}`,
          `${esc(item.end)} ${esc(item.checkOutTime)}`,
          pill(item.status), btn("Chi tiết", "booking", item.id),
        ]),
      ),
    });
  }

  if (!booking)
    return container(panel("Chọn booking", btn("Danh sách booking", "go", 4)));

  if (page === 5) {
    const canCancel = ["Held", "Pending", "Confirmed"].includes(booking.rawStatus);
    const canRequestMove = ["Pending", "Confirmed", "CheckedIn"].includes(booking.rawStatus);
    return renderTemplate("customer-booking-detail", {
      code: esc(booking.id),
      guest: esc(booking.guest),
      room: esc(booking.room),
      start: esc(booking.start),
      end: esc(booking.end),
      checkInTime: esc(booking.checkInTime),
      checkOutTime: esc(booking.checkOutTime),
      total: money(booking.total),
      status: pill(booking.status),
      paymentAction: canCancel ? btn("Thanh toán", "go", 6, "primary") : "",
      moveAction: canRequestMove ? btn("Yêu cầu đổi phòng", "requestRoomChange", booking.id) : "",
      cancelAction: canCancel ? btn("Hủy booking", "cancelBooking", booking.id, "danger") : "",
    });
  }

  if (page === 6) {
    return renderTemplate("customer-booking-payment", {
      code: esc(booking.id), total: money(booking.total),
    });
  }

  const paymentStatus = new URLSearchParams(location.search).get("status");
  return renderTemplate("customer-booking-payment-result", {
    code: esc(booking.id), status: esc(paymentStatus || booking.status),
  });
}
