import { db, esc } from "../core/store.js";
import { select, panel, form, pill, btn } from "../core/ui.js";
import { wrap, dashboard } from "./shared.js";

function roomTile(room) {
  const statusClass =
    room.status === "Sạch"
      ? "clean"
      : room.status === "Đang dọn"
        ? "cleaning"
      : room.status === "Sự cố"
        ? "issue"
        : room.status === "Đang ở"
          ? "occupied"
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

  const title = page === 1 ? "Sơ đồ phòng" : "Danh sách cần dọn";
  const groups = [
    {
      status: "Cần dọn",
      title: "Phòng cần dọn",
      description: "Ưu tiên dọn trước khi đón khách hoặc sau khi khách trả phòng.",
      tone: "dirty",
    },
    {
      status: "Đang dọn",
      title: "Phòng đang dọn",
      description: "Đánh dấu đã dọn khi phòng sẵn sàng sử dụng.",
      tone: "cleaning",
    },
    {
      status: "Sự cố",
      title: "Phòng có sự cố",
      description: "Theo dõi phòng cần xử lý; gửi báo cáo cho lễ tân và quản trị.",
      tone: "issue",
    },
    ...(page === 1
      ? [
          {
            status: "Sạch",
            title: "Phòng sạch",
            description: "Phòng đã sẵn sàng.",
            tone: "clean",
          },
          {
            status: "Đang ở",
            title: "Phòng đang ở",
            description: "Phòng hiện có khách lưu trú.",
            tone: "occupied",
          },
        ]
      : []),
  ];
  const sections = groups
    .map(({ status, title: groupTitle, description, tone }) => {
      const rooms = db.rooms.filter((room) => room.status === status);
      return `<section class="housekeeping-group housekeeping-group--${tone}" aria-label="${esc(groupTitle)}">
        <div class="housekeeping-group-header">
          <div><h3>${esc(groupTitle)}</h3><p>${esc(description)}</p></div>
          <strong class="housekeeping-count" aria-label="${rooms.length} phòng">${rooms.length} phòng</strong>
        </div>
        ${rooms.length ? `<div class="grid">${rooms.map(roomTile).join("")}</div>` : '<p class="housekeeping-empty">Không có phòng trong nhóm này.</p>'}
      </section>`;
    })
    .join("");
  return wrap(
    panel(title, `<div class="housekeeping-groups">${sections}</div>`) + issueModal(ctx),
  );
}
