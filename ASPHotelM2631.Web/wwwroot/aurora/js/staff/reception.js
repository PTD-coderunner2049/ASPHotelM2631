import { db, esc, money, date } from "../core/store.js";
import { field, select, panel, form, pill, btn } from "../core/ui.js";
import {
  wrap,
  roomOptions,
  bookingTable,
  dashboard,
  incidentPanel,
} from "./shared.js";

function moveModal(booking, ctx) {
  if (ctx.modal !== "move") return "";
  const rooms = ctx.moveRooms ?? roomOptions(String(booking.roomId));
  const body = rooms.length
    ? form(
        select("roomId", "Phòng mới (còn hoạt động)", rooms),
        "move",
        "Xác nhận đổi phòng",
      )
    : '<p class="muted">Không có phòng nào khác đang hoạt động phù hợp.</p>';

  return `<div class="modal-backdrop">
    <div class="modal-card" role="dialog" aria-modal="true">
      <div class="modal-head">
        <h2>Đổi phòng · ${esc(booking.id)}</h2>
        <button type="button" class="modal-close" data-click="staffBooking" data-id="${esc(booking.id)}" aria-label="Đóng">✕</button>
      </div>
      <p class="muted">Phòng hiện tại: <strong>${esc(booking.room)}</strong> · ${esc(booking.start)} → ${esc(booking.end)}</p>
      ${body}
      <div class="spacer"></div>
      <div class="actions">
        ${btn("← Quay lại chi tiết", "staffBooking", booking.id, "secondary")}
      </div>
    </div>
  </div>`;
}

function bookingDetailView(booking, ctx) {
  const statusOptions = [
    { value: "Confirmed", label: "Đã xác nhận" },
    { value: "CheckedIn", label: "Đang lưu trú" },
    { value: "CheckedOut", label: "Hoàn tất" },
    { value: "Cancelled", label: "Đã hủy" },
  ];

  return wrap(
    `${btn("← Quay lại", "closeModal", "", "secondary")}<div class="spacer"></div>
    ${panel(
      `Chi tiết booking · ${esc(booking.id)}`,
      `<div class="tablewrap detail-table">
        <table>
          <tbody>
            <tr><th>Khách</th><td>${esc(booking.guest)}</td></tr>
            <tr><th>Phòng</th><td>${esc(booking.room)}</td></tr>
            <tr><th>Check-in</th><td>${esc(booking.start)}</td></tr>
            <tr><th>Check-out</th><td>${esc(booking.end)}</td></tr>
            <tr><th>Tổng tiền</th><td><strong>${money(booking.total)}</strong></td></tr>
            <tr><th>Trạng thái</th><td>${pill(booking.status)}</td></tr>
          </tbody>
        </table>
      </div>
      <div class="actions">
        ${
          !["CheckedOut", "Cancelled"].includes(booking.rawStatus)
            ? btn("Đổi phòng", "openMoveModal", booking.id, "primary")
            : ""
        }
      </div>
      ${
        !["CheckedOut", "Cancelled"].includes(booking.rawStatus)
          ? `<div class="spacer"></div>${form(
              select(
                "status",
                "Thay đổi trạng thái",
                statusOptions,
                booking.rawStatus,
              ),
              "changeStatus",
              "Cập nhật trạng thái",
            )}`
          : ""
      }`,
    )}${moveModal(booking, ctx)}`,
  );
}

export function reception(page, ctx) {
  if (page === 3) return wrap(incidentPanel());
  if (page === 1) {
    return wrap(
      panel(
        "Đặt phòng tại quầy",
        form(
          field(
            "guestName",
            "Tên khách hàng",
            "text",
            "",
            'placeholder="Nguyễn Văn A"',
          ) +
            field(
              "guestCccd",
              "CCCD",
              "text",
              "",
              'pattern="[0-9]{9,12}" maxlength="12" placeholder="Nhập số CCCD"',
            ) +
            field(
              "guestPhone",
              "Số điện thoại",
              "tel",
              "",
              'placeholder="0901234567"',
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

  const booking = db.bookings.find((item) => item.id === ctx.booking);
  if (ctx.modal && booking) {
    return bookingDetailView(booking, ctx);
  }

  if (page === 0) return wrap(dashboard("reception"));
  return wrap(panel("Danh sách booking", bookingTable()));
}
