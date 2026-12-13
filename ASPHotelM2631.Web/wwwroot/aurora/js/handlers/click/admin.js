import { api } from "../../core/api.js";

export function editAdminItem(id, dependencies) {
  dependencies.ctx.edit = id;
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
  const result = await api(`/api/admin/staff/${encodeURIComponent(id)}/reset-password`, {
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
  if (!confirm("Xóa dữ liệu này khỏi database?")) return;

  await api(`/api/admin/${route}/${encodeURIComponent(itemId)}`, {
    method: "DELETE",
    auth: true,
  });

  await dependencies.reload("Đã xóa dữ liệu.");
}
