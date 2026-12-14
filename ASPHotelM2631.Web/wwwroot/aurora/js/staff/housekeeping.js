import { db, esc } from "../core/store.js";
import { pill } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { wrap, dashboard } from "./shared.js";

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
  return room ? renderTemplate("housekeeping-issue-modal", {
    number: esc(room.number),
    id: esc(room.id),
  }) : "";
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
    issueModal: issueModal(ctx),
  });
}
