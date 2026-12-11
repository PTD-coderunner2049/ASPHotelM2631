import { db, esc, money, date } from "../core/store.js";
import { field, select, panel, form, table, pill, btn } from "../core/ui.js";
import { wrap, roomOptions, bookingTable, dashboard } from "./shared.js";

export function reception(page, ctx) {
  if (page === 0) return wrap(dashboard("reception"));

  if (page === 1) {
    const guests = db.guests.map((guest) => [
      esc(guest.id),
      esc(guest.name),
      esc(guest.phone),
      esc(guest.email),
    ]);
    return wrap(
      panel(
        "Quản lý khách",
        form(
          field("name", "Họ tên") +
            field("phone", "Số điện thoại", "tel") +
            field("email", "Email", "email"),
          "guest",
          "Thêm khách",
        ) +
          `<div class="spacer"></div>${table(["Mã", "Họ tên", "Số điện thoại", "Email"], guests)}`,
      ),
    );
  }

  if (page === 2) {
    return wrap(
      panel(
        "Đặt phòng tại quầy",
        form(
          select(
            "guestId",
            "Khách",
            db.guests.map((guest) => ({
              value: guest.id,
              label: `${guest.name} (${guest.phone})`,
            })),
          ) +
            select("roomId", "Phòng", roomOptions()) +
            field("start", "Nhận phòng", "date", date()) +
            field("end", "Trả phòng", "date", date(1)) +
            select("guestCount", "Số khách", [1, 2, 3, 4]),
          "walkin",
          "Tạo booking",
        ),
      ),
    );
  }

  if (page === 3) return wrap(panel("Danh sách booking", bookingTable()));
  const booking = db.bookings.find((item) => item.id === ctx.booking);
  if (!booking) return wrap(panel("Chọn booking để thao tác", bookingTable()));

  if (page === 4) {
    return wrap(
      panel(
        `Chi tiết ${esc(booking.id)}`,
        `<div class="booking-meta">
      <div><strong>Khách:</strong> ${esc(booking.guest)}</div>
      <div><strong>Phòng:</strong> ${esc(booking.room)}</div>
      <div><strong>Thời gian:</strong> ${esc(booking.start)} → ${esc(booking.end)}</div>
      <div><strong>Tổng tiền:</strong> ${money(booking.total)}</div>
      <div>${pill(booking.status)}</div></div>
      <div class="actions">${[5, 6, 7, 8]
        .map((target, index) =>
          btn(
            ["Check-in", "Check-out", "Gia hạn", "Đổi phòng"][index],
            "go",
            target,
            index === 0 ? "primary" : "secondary",
          ),
        )
        .join("")}
        ${
          booking.apiId && booking.rawStatus === "Pending"
            ? btn("Xác nhận", "confirmBooking", booking.id, "primary")
            : ""
        }
      </div>`,
      ),
    );
  }

  const labels = ["Check-in", "Check-out", "Gia hạn", "Đổi phòng"];
  let inputs = "<p>Xác nhận thao tác với booking này.</p>";
  if (page === 5)
    inputs = select(
      "roomId",
      "Phòng nhận",
      [{ value: "", label: "Tự chọn phòng phù hợp" }, ...roomOptions()],
      booking.roomId || "",
    );
  if (page === 6)
    inputs =
      field(
        "collectedAmount",
        "Số tiền thu thêm",
        "number",
        0,
        'min="0" step="0.01"',
      ) + select("method", "Phương thức", ["Cash", "Card", "Transfer"]);
  if (page === 7)
    inputs = field("newCheckOut", "Ngày trả mới", "date", booking.end);
  if (page === 8)
    inputs = select("roomId", "Phòng mới", roomOptions(String(booking.roomId)));
  return wrap(
    panel(
      `${labels[page - 5]} · ${esc(booking.id)}`,
      form(
        inputs,
        ["checkin", "checkout", "extend", "move"][page - 5],
        "Xác nhận",
      ),
    ),
  );
}
