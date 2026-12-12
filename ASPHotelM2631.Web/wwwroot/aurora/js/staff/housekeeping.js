import { db, esc } from "../core/store.js";
import { select, panel, form, pill, btn } from "../core/ui.js";
import { wrap, dashboard } from "./shared.js";

function roomTile(room) {
  const statusClass =
    room.status === "Sạch"
      ? "clean"
      : room.status === "Sự cố"
        ? "issue"
        : "dirty";
  const canFinishCleaning = ["Cần dọn", "Đang dọn"].includes(room.status);

  return `<article class="roomtile ${statusClass}">
    <div class="roomtile-head"><h3>${esc(room.number)}</h3>${pill(room.status)}</div>
    <p class="muted">${esc(room.name)} · Tầng ${room.floor}</p>
    <div class="actions">
      ${canFinishCleaning ? btn("Đã dọn", "clean", room.id, "primary") : ""}
      ${btn("Báo cáo sự cố", "openIssueModal", room.id)}
    </div>
  </article>`;
}

function issueModal(ctx) {
  if (!ctx.issueRoomId) return "";
  const room = db.rooms.find((item) => item.id === ctx.issueRoomId);
  if (!room) return "";

  const fields = `<input type="hidden" name="roomId" value="${esc(room.id)}">
    <label>Mô tả sự cố
      <textarea name="description" rows="4" maxlength="500" required></textarea>
    </label>
    ${select("blocksRoom", "Cần khóa phòng để xử lý?", [
      { value: "false", label: "Không" },
      { value: "true", label: "Có" },
    ])}`;

  return `<div class="modal-backdrop">
    <div class="modal-card" role="dialog" aria-modal="true" aria-labelledby="issue-title">
      <div class="modal-head">
        <h2 id="issue-title">Báo cáo sự cố · phòng ${esc(room.number)}</h2>
        ${btn("Đóng", "closeIssueModal", "", "secondary")}
      </div>
      <p class="muted">Báo cáo sẽ được gửi đến lễ tân và quản trị.</p>
      ${form(fields, "issue", "Gửi báo cáo")}
    </div>
  </div>`;
}

export function housekeeping(page, ctx = {}) {
  if (page === 0) return wrap(dashboard("housekeeping"));

  const rooms = db.rooms.filter(
    (room) => page === 1 || ["Cần dọn", "Đang dọn"].includes(room.status),
  );
  const title = page === 1 ? "Sơ đồ phòng" : "Danh sách cần dọn";
  const tiles =
    rooms.map(roomTile).join("") || "<p>Không có phòng phù hợp.</p>";
  return wrap(
    panel(title, `<div class="grid">${tiles}</div>`) + issueModal(ctx),
  );
}
