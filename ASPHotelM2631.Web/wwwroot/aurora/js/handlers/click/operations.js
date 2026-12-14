import { api } from "../../core/api.js";
import { toast } from "../../core/ui.js";

async function updateRoomStatus(id, status, dependencies) {
  // Cả hai nút dùng một API; backend mới quyết định chuyển trạng thái có hợp lệ không.
  await api(`/api/housekeeping/rooms/${id}/status`, {
    method: "PUT",
    auth: true,
    body: { status },
  });

  await dependencies.reload("Đã cập nhật trạng thái phòng.");
}

export function markRoomClean(id, dependencies) {
  // Nút "Đã dọn": Cleaning -> Available, đồng thời đặt lại mốc tính 3 ngày.
  return updateRoomStatus(id, "Available", dependencies);
}

export function startRoomCleaning(id, dependencies) {
  // Nút "Bắt đầu dọn": Dirty -> Cleaning.
  return updateRoomStatus(id, "Cleaning", dependencies);
}

export async function openIssueModal(id, dependencies) {
  // Lấy phiếu mới nhất để biết phòng đã có yêu cầu đang mở hay chưa.
  await dependencies.reload();
  dependencies.ctx.issueRoomId = id;
  dependencies.render();
}

export function closeIssueModal(id, dependencies) {
  delete dependencies.ctx.issueRoomId;
  delete dependencies.ctx.lastReportedIncidentId;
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
