import { api } from "../../core/api.js";
import { toast } from "../../core/ui.js";
import { db } from "../../core/store.js";

async function updateRoomStatus(id, status, dependencies) {
  await api(`/api/housekeeping/rooms/${id}/status`, {
    method: "PUT",
    auth: true,
    body: { status },
  });

  await dependencies.reload("Đã cập nhật trạng thái phòng.");
}

export function markRoomClean(id, dependencies) {
  return updateRoomStatus(id, "Available", dependencies);
}

export function openIssueModal(id, dependencies) {
  dependencies.ctx.issueRoomId = id;
  delete dependencies.ctx.issueEditId;
  dependencies.render();
}

export function editIncident(id, dependencies) {
  const issue = db.issues.find((item) => String(item.id) === String(id));
  if (!issue) throw new Error("Không tìm thấy sự cố.");
  dependencies.ctx.issueRoomId = issue.roomId;
  dependencies.ctx.issueEditId = issue.id;
  dependencies.render();
}

export function openIssueChooser(id, dependencies) {
  dependencies.ctx.issueChooser = true;
  dependencies.render();
}

export function closeIssueChooser(id, dependencies) {
  delete dependencies.ctx.issueChooser;
  dependencies.render();
}

export function closeIssueModal(id, dependencies) {
  delete dependencies.ctx.issueRoomId;
  dependencies.render();
}

export async function resolveIncident(id, dependencies) {
  const resolution = prompt("Cách xử lý sự cố:");
  if (!resolution || resolution.trim() === "") return;

  await api(`/api/staff/incidents/${id}/resolve`, {
    method: "POST",
    auth: true,
    body: { resolution },
  });

  await dependencies.reload("Đã xử lý sự cố.");
}
