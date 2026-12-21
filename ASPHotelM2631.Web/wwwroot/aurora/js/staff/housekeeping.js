import { db, esc } from "../core/store.js";
import { pill } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { wrap, dashboard, incidentPanel } from "./shared.js";

const roomClasses = {
  "Sạch": "clean",
  "Đang dọn": "cleaning",
  "Sự cố": "issue",
  "Đang ở": "occupied",
};

function roomTile(room) {
  // API trả trạng thái hiện tại; chỉ phòng "Cần dọn" mới có nút bắt đầu,
  // còn phòng "Đang dọn" mới có nút hoàn tất.
  return renderTemplate("housekeeping-room-tile", {
    statusClass: roomClasses[room.status] || "dirty",
    number: esc(room.number),
    status: pill(room.status),
    name: esc(room.name),
    floor: esc(room.floor),
    timing: room.arrivalTime
      ? `<p class="muted">Khách dự kiến đến lúc ${esc(room.arrivalTime)}</p>`
      : room.departureTime && room.status === "Đang ở"
        ? `<p class="muted">Khách dự kiến trả lúc ${esc(room.departureTime)}</p>`
        : "",
    id: esc(room.id),
    cleanButton: room.status === "Cần dọn"
      ? renderTemplate("housekeeping-clean-button", {
          id: esc(room.id), action: "startCleaning", label: "Bắt đầu dọn",
        })
      : room.status === "Đang dọn"
        ? renderTemplate("housekeeping-clean-button", {
            id: esc(room.id), action: "clean", label: "Đã dọn",
          })
        : "",
  });
}

function issueModal(ctx) {
  if (!ctx.issueRoomId) return "";
  const room = db.rooms.find((item) => item.id === ctx.issueRoomId);
  if (!room) return "";
  const reports = db.issues.filter((issue) => String(issue.roomId) === room.id);
  const openReport = reports.find((issue) => issue.status === "Mở");
  const reportCards = reports.map((issue) => renderTemplate("housekeeping-issue-report", {
    id: esc(issue.id),
    createdAt: esc(new Date(issue.createdAt).toLocaleString("vi-VN")),
    status: esc(issue.status),
    category: esc(issue.category || "Khác"),
    description: esc(issue.description),
    descriptionHidden: issue.description ? "" : "hidden",
    blocksRoom: issue.blocksRoom ? "Có" : "Không",
    resolution: esc(issue.resolution),
    resolutionHidden: issue.resolution ? "" : "hidden",
  })).join("");
  return renderTemplate("housekeeping-issue-modal", {
    number: esc(room.number),
    id: esc(room.id),
    receiptId: esc(ctx.lastReportedIncidentId),
    receiptHidden: reports.some((issue) => issue.id === ctx.lastReportedIncidentId) ? "" : "hidden",
    reports: reportCards,
    historyHidden: reportCards ? "" : "hidden",
    openId: esc(openReport?.id),
    lockHidden: openReport ? "" : "hidden",
    formHidden: openReport ? "hidden" : "",
  });
}

function roomGroup(status, template) {
  // Nhóm phòng theo trạng thái từ DB, nên sau khi reload phòng tự chuyển sang nhóm mới.
  const rooms = db.rooms.filter((room) => room.status === status);
  return renderTemplate(`housekeeping-group-${template}`, {
    count: rooms.length,
    rooms: rooms.length
      ? `<div class="grid">${rooms.map(roomTile).join("")}</div>`
      : '<p class="housekeeping-empty">Không có phòng trong nhóm này.</p>',
  });
}

export function housekeeping(page, ctx = {}) {
  if (page === 0) return wrap(dashboard("housekeeping"));

  const groups = [
    roomGroup("Cần dọn", "dirty"),
    roomGroup("Đang dọn", "cleaning"),
    roomGroup("Sự cố", "issue"),
  ];
  if (page === 1) {
    groups.push(roomGroup("Sạch", "clean"), roomGroup("Đang ở", "occupied"));
  }
  return renderTemplate(page === 1 ? "housekeeping-board-map" : "housekeeping-board-cleaning", {
    groups: groups.join(""),
    reportArchive: incidentPanel(true),
    issueModal: issueModal(ctx),
  });
}
