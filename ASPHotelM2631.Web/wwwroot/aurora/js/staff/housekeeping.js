import { getSession } from "../core/api.js";
import { db, esc } from "../core/store.js";
import { select, field, panel, form, table, pill, btn } from "../core/ui.js";
import { wrap, roomOptions, dashboard } from "./shared.js";

export function housekeeping(page) {
  if (page === 0) return wrap(dashboard("housekeeping"));

  if (page === 1 || page === 2) {
    const rooms = db.rooms.filter(
      (room) => page === 1 || room.status === "Cần dọn",
    );
    return wrap(
      panel(
        page === 1 ? "Sơ đồ phòng" : "Danh sách cần dọn",
        `<div class="grid">${
          rooms
            .map(
              (
                room,
              ) => `<article class="roomtile ${room.status === "Sạch" ? "clean" : room.status === "Sự cố" ? "issue" : "dirty"}">
        <div class="roomtile-head"><h3>${esc(room.number)}</h3>${pill(room.status)}</div>
        <p class="muted">${esc(room.name)} · Tầng ${room.floor}</p>
        <div class="actions">${btn("Đã dọn", "clean", room.id, "primary")}
          ${btn("Cần dọn", "dirty", room.id)}</div></article>`,
            )
            .join("") || "<p>Không có phòng phù hợp.</p>"
        }</div>`,
      ),
    );
  }

  if (page === 3) {
    return wrap(
      panel(
        "Báo cáo sự cố",
        form(
          select("roomId", "Phòng", roomOptions()) +
            field("description", "Mô tả sự cố") +
            select("blocksRoom", "Chặn phòng", [
              { value: "true", label: "Có" },
              { value: "false", label: "Không" },
            ]),
          "issue",
          "Gửi báo cáo",
        ),
      ),
    );
  }

  const canResolve = ["Admin", "Manager"].includes(getSession()?.user?.role);
  return wrap(
    panel(
      "Sự cố phòng",
      table(
        ["Mã", "Phòng", "Mô tả", "Trạng thái", ""],
        db.issues.map((issue) => [
          esc(issue.id),
          esc(issue.room),
          esc(issue.description),
          pill(issue.status),
          canResolve && issue.status === "Mở"
            ? btn("Hoàn tất", "resolve", issue.id, "primary")
            : "—",
        ]),
      ),
    ),
  );
}
