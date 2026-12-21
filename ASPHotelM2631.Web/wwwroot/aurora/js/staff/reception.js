import { db, esc, money, date } from "../core/store.js";
import { pill } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { wrap, roomOptions, bookingTable, dashboard, incidentPanel } from "./shared.js";

function optionsForRooms(rooms) {
  return rooms.map((room) =>
    `<option value="${esc(room.value)}">${esc(room.label)}</option>`,
  ).join("");
}

function issueModal(ctx) {
  if (!ctx.issueRoomId) return "";
  const room = db.rooms.find(
    (item) => String(item.id) === String(ctx.issueRoomId),
  );
  const issue = db.issues.find((item) => String(item.id) === String(ctx.issueEditId));
  return room ? renderTemplate("staff-issue-modal", {
    number: esc(room.number),
    id: esc(room.id),
    formAction: issue ? "update-issue" : "issue",
    description: esc(issue?.description),
    blockingSelected: issue?.blocksRoom ? "selected" : "",
    notBlockingSelected: issue && !issue.blocksRoom ? "selected" : "",
  }) : "";
}

function moveModal(booking, ctx) {
  if (ctx.modal !== "move") return "";
  const rooms = ctx.moveRooms ?? roomOptions(String(booking.roomId));
  const body = rooms.length
    ? renderTemplate("reception-move-form", { options: optionsForRooms(rooms) })
    : '<p class="muted">Không có phòng nào khác đang hoạt động phù hợp.</p>';

  return renderTemplate("reception-move-modal", {
    code: esc(booking.id),
    room: esc(booking.room),
    start: esc(booking.start),
    end: esc(booking.end),
    body,
  });
}

function bookingDetailView(booking, ctx) {
  const canEdit = !["CheckedOut", "Cancelled"].includes(booking.rawStatus);
  const statusForm = canEdit ? renderTemplate("reception-change-status", {
    selectedConfirmed: booking.rawStatus === "Confirmed" ? "selected" : "",
    selectedCheckedIn: booking.rawStatus === "CheckedIn" ? "selected" : "",
    selectedCheckedOut: booking.rawStatus === "CheckedOut" ? "selected" : "",
    selectedCancelled: booking.rawStatus === "Cancelled" ? "selected" : "",
  }) : "";

  return renderTemplate("reception-booking-detail", {
    code: esc(booking.id),
    guest: esc(booking.guest),
    room: esc(booking.room),
    start: esc(booking.start),
    end: esc(booking.end),
    total: money(booking.total),
    status: pill(booking.status),
    moveButton: canEdit
      ? renderTemplate("reception-move-button", { code: esc(booking.id) })
      : "",
    statusForm,
    moveModal: moveModal(booking, ctx),
  });
}

export function reception(page, ctx) {
  if (page === 3) return wrap(`${incidentPanel(ctx)}${issueModal(ctx)}`);
  if (page === 1) return renderTemplate("reception-walkin", {
    roomOptions: optionsForRooms(roomOptions()),
    start: date(),
    end: date(1),
  });

  const booking = db.bookings.find((item) => item.id === ctx.booking);
  if (ctx.modal && booking) return bookingDetailView(booking, ctx);
  if (page === 0) return wrap(dashboard("reception"));
  return renderTemplate("reception-booking-list", { table: bookingTable() });
}
