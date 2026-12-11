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

export function markRoomDirty(id, dependencies) {
  return updateRoomStatus(id, "Dirty", dependencies);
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
