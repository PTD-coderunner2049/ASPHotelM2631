import { api } from "../../core/api.js";
import { toast } from "../../core/ui.js";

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

export function startRoomCleaning(id, dependencies) {
  return updateRoomStatus(id, "Cleaning", dependencies);
}

export function openIssueModal(id, dependencies) {
  dependencies.ctx.issueRoomId = id;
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
