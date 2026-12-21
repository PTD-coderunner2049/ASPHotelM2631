import { db, esc } from "../core/store.js";
import { pill } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";

export const wrap = (body) => `<div class="container">${body}</div>`;

export const roomOptions = (exclude) =>
  db.rooms
    .filter((room) => room.id !== exclude && room.status !== "Sự cố")
    .map((room) => ({
      value: room.id,
      label: `${room.number} · ${room.name}`,
    }));

export function incidentPanel(readOnly = false) {
  const rows = db.issues.map((issue) => renderTemplate("staff-incident-row", {
    id: esc(issue.id),
    room: esc(issue.room),
    createdAt: esc(new Date(issue.createdAt).toLocaleString("vi-VN")),
    blocksRoom: issue.blocksRoom ? "Có" : "Không",
    category: esc(issue.category || "Khác"),
    description: esc(issue.description),
    descriptionHidden: issue.description ? "" : "hidden",
    resolution: esc(issue.resolution),
    resolutionHidden: issue.resolution ? "" : "hidden",
    status: pill(issue.status),
    action: !readOnly && issue.status === "Mở"
      ? renderTemplate("staff-incident-action", { id: esc(issue.id) })
      : "—",
  })).join("");
  return renderTemplate("staff-incident-panel", {
    rows: rows || '<tr><td colspan="5">Chưa có dữ liệu</td></tr>',
  });
}

export function bookingTable() {
  const rows = db.bookings.map((booking) => renderTemplate("staff-booking-row", {
    code: esc(booking.id),
    guest: esc(booking.guest),
    room: esc(booking.room),
    dates: `${esc(booking.start)} ${esc(booking.checkInTime)} / ${esc(booking.end)} ${esc(booking.checkOutTime)}`,
    status: pill(booking.status),
  })).join("");
  return renderTemplate("staff-booking-table", {
    rows: rows || '<tr><td colspan="6">Chưa có dữ liệu</td></tr>',
  });
}

export function dashboard(role) {
  const clean = db.rooms.filter((room) => room.status === "Sạch").length;
  const dirty = db.rooms.filter((room) => room.status === "Cần dọn").length;
  const open = db.issues.filter((issue) => issue.status === "Mở").length;
  const metrics =
    role === "housekeeping"
      ? [
          ["Phòng sạch", clean],
          ["Cần dọn", dirty],
          ["Sự cố mở", open],
          ["Tổng phòng", db.rooms.length],
        ]
      : [
          ["Tổng phòng", db.rooms.length],
          ["Booking", db.bookings.length],
          [
            "Đang lưu trú",
            db.bookings.filter((booking) => booking.rawStatus === "CheckedIn")
              .length,
          ],
          ["Sự cố mở", open],
        ];
  return renderTemplate("staff-dashboard", {
    roleName: role === "admin" ? "quản trị" : role === "reception" ? "lễ tân" : "buồng phòng",
    metrics: metrics.map(([name, value]) => renderTemplate("staff-metric", {
      name: esc(name),
      value: esc(value),
    })).join(""),
    recent: role === "housekeeping" ? "" : renderTemplate("staff-recent-bookings", {
      bookings: bookingTable(),
    }),
  });
}
