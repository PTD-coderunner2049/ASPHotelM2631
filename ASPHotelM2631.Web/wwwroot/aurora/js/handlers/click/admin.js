import { api } from "../../core/api.js";

export function editAdminItem(id, dependencies) {
  dependencies.ctx.edit = id;
  delete dependencies.ctx.roomCreateConfirmed;
  dependencies.render();
}

export async function showUserActivity(id, dependencies) {
  dependencies.ctx.userActivityId = id;
  dependencies.ctx.activityLogs = [];
  dependencies.render();
  const logs = await api(`/api/admin/activity-logs?userId=${encodeURIComponent(id)}`, { auth: true });
  dependencies.ctx.activityLogs = Array.isArray(logs) ? logs : [];
  dependencies.render();
}

export function closeUserActivity(id, dependencies) {
  delete dependencies.ctx.userActivityId;
  dependencies.render();
}

export async function refreshUserActivity(id, dependencies) {
  const userId = dependencies.ctx.userActivityId;
  if (!userId) return;
  const logs = await api(`/api/admin/activity-logs?userId=${encodeURIComponent(userId)}`, { auth: true });
  dependencies.ctx.activityLogs = Array.isArray(logs) ? logs : [];
  dependencies.render();
}

export function openRoomCreateWarning(id, dependencies) {
  dependencies.ctx.adminWarning = true;
  dependencies.ctx.adminWarningAction = "create";
  dependencies.ctx.adminWarningCollection = id;
  dependencies.render();
}

export function openAdminCreateWarning(id, dependencies) {
  dependencies.ctx.adminWarning = true;
  dependencies.ctx.adminWarningAction = "create";
  dependencies.ctx.adminWarningCollection = id;
  dependencies.render();
}

export function closeRoomCreateWarning(id, dependencies) {
  delete dependencies.ctx.roomCreateWarning;
  delete dependencies.ctx.adminWarning;
  dependencies.render();
}

export function closeAdminWarning(id, dependencies) {
  delete dependencies.ctx.adminWarning;
  delete dependencies.ctx.adminWarningAction;
  dependencies.render();
}

export function openDeleteWarning(id, dependencies) {
  dependencies.ctx.pendingDelete = id;
  dependencies.ctx.adminWarning = true;
  dependencies.ctx.adminWarningAction = "delete";
  dependencies.render();
}

export function cancelAdminEdit(id, dependencies) {
  delete dependencies.ctx.edit;
  dependencies.render();
}

export function dismissStaffPassword(id, dependencies) {
  delete dependencies.ctx.issuedStaff;
  dependencies.render();
}

export async function resetStaffPassword(id, dependencies) {
  if (!confirm("Đặt lại mật khẩu cho nhân viên này?")) return;
  const collection = dependencies.ctx.adminCollection || "employees";
  const route = collection === "users" ? "users" : "staff";
  const result = await api(`/api/admin/${route}/${encodeURIComponent(id)}/reset-password`, {
    method: "POST",
    auth: true,
  });
  dependencies.ctx.issuedStaff = result;
  dependencies.render();
}

export async function deleteAdminItem(id, dependencies) {
  const [key, itemId] = id.split(":");
  const route = {
    types: "room-types",
    rooms: "rooms",
    services: "services",
    employees: "staff",
  }[key];

  if (!route) throw new Error("Danh mục không hợp lệ.");
  if (key === "rooms" || key === "types") {
    openDeleteWarning(id, dependencies);
    return;
  }
  if (!confirm("Xóa dữ liệu này khỏi database?")) return;

  await api(`/api/admin/${route}/${encodeURIComponent(itemId)}`, {
    method: "DELETE",
    auth: true,
  });

  await dependencies.reload("Đã xóa dữ liệu.");
}

export async function deactivateUser(id, dependencies) {
  if (!confirm("Tạm khóa tài khoản này?")) return;
  await api(`/api/admin/users/${encodeURIComponent(id)}/status`, { method: "PATCH", body: { isActive: false }, auth: true });
  await dependencies.reload("Đã tạm khóa tài khoản.");
}

export async function reactivateUser(id, dependencies) {
  if (!confirm("Kích hoạt lại tài khoản này?")) return;
  await api(`/api/admin/users/${encodeURIComponent(id)}/status`, { method: "PATCH", body: { isActive: true }, auth: true });
  await dependencies.reload("Đã kích hoạt lại tài khoản.");
}

export async function deactivateRoom(id, dependencies) {
  if (!confirm("Tạm thời vô hiệu hóa phòng này? Phòng sẽ không được cung cấp để đặt.")) return;
  await api(`/api/admin/rooms/${encodeURIComponent(id)}/active`, {
    method: "PATCH",
    body: { isActive: false },
    auth: true,
  });
  await dependencies.reload("Đã tạm thời vô hiệu hóa phòng.");
}

export async function reactivateRoom(id, dependencies) {
  if (!confirm("Kích hoạt lại phòng này để có thể được cung cấp và đặt phòng?")) return;
  await api(`/api/admin/rooms/${encodeURIComponent(id)}/active`, {
    method: "PATCH",
    body: { isActive: true },
    auth: true,
  });
  await dependencies.reload("Đã kích hoạt lại phòng.");
}
