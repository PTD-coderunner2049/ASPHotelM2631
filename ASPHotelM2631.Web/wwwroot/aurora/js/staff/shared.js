import { db, esc, money } from "../core/store.js";
import { panel, table, pill, btn } from "../core/ui.js";

export const wrap = (body) => `<div class="container">${body}</div>`;

export const roomOptions = (exclude) =>
  db.rooms
    .filter((room) => room.id !== exclude && room.status !== "Sự cố")
    .map((room) => ({
      value: room.id,
      label: `${room.number} · ${room.name}`,
    }));

export function incidentPanel() {
  return panel(
    "Sự cố phòng",
    table(
      ["Mã", "Phòng", "Mô tả", "Trạng thái", "Xử lý"],
      db.issues.map((issue) => [
        esc(issue.id),
        esc(issue.room),
        esc(issue.description),
        pill(issue.status),
        issue.status === "Mở"
          ? btn("Xử lý", "resolve", issue.id, "primary")
          : "—",
      ]),
    ),
  );
}

export function bookingTable() {
  return table(
    ["Mã", "Khách", "Phòng", "Nhận / trả", "Trạng thái", ""],
    db.bookings.map((booking) => [
      esc(booking.id),
      esc(booking.guest),
      esc(booking.room),
      `${esc(booking.start)} / ${esc(booking.end)}`,
      pill(booking.status),
      btn("Chi tiết", "staffBooking", booking.id),
    ]),
  );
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
  return `<h1 class="staff-title">Tổng quan ${role === "admin" ? "quản trị" : role === "reception" ? "lễ tân" : "buồng phòng"}</h1>
    <div class="grid">${metrics
      .map(
        ([name, value]) =>
          `<div class="metric"><small>${name}</small><strong>${value}</strong></div>`,
      )
      .join("")}</div>
    ${role === "housekeeping" ? "" : panel("Booking gần đây", bookingTable())}`;
}
