import { api } from "../core/api.js";
import { db } from "../core/store.js";

export async function confirmRoomCreate(values, { ctx, render }) {
  await api("/api/admin/verify-password", {
    method: "POST",
    body: { password: values.password },
    auth: true,
  });
  delete ctx.roomCreateWarning;
  ctx.roomCreateConfirmed = true;
  render();
}

export async function confirmAdminWarning(values, { ctx, render, reload }) {
  await api("/api/admin/verify-password", {
    method: "POST", body: { password: values.password }, auth: true,
  });
  if (ctx.adminWarningAction === "create") {
    delete ctx.adminWarningAction;
    if (ctx.adminWarningCollection === "rooms") ctx.roomCreateConfirmed = true;
    if (ctx.adminWarningCollection === "types") ctx.typeCreateConfirmed = true;
    delete ctx.adminWarning;
    render();
    return;
  }
  if (ctx.adminWarningAction === "delete") {
    const [key, itemId] = ctx.pendingDelete.split(":");
    const route = { types: "room-types", rooms: "rooms" }[key];
    await api(`/api/admin/${route}/${encodeURIComponent(itemId)}`, { method: "DELETE", auth: true });
    delete ctx.adminWarning;
    delete ctx.pendingDelete;
    await reload("Đã xóa dữ liệu.");
  }
}

export async function saveAdmin(values, { ctx, reload }) {
  const key = values.collection;
  const routes = {
    types: "/api/admin/room-types",
    rooms: "/api/admin/rooms",
    services: "/api/admin/services",
    employees: "/api/admin/staff",
    users: "/api/admin/users",
  };
  const route = routes[key];
  if (!route) throw new Error("Danh mục không hợp lệ.");
  const editing = ctx.edit !== undefined;
  const path = editing ? `${route}/${encodeURIComponent(ctx.edit)}` : route;
  let body;
  if (key === "types") {
    body = {
      name: values.name,
      description: values.description,
      amenities: values.amenities
        .split(",")
        .map((item) => item.trim())
        .filter(Boolean),
      imageUrl: values.img || null,
      basePrice: Number(values.price),
    };
  } else if (key === "rooms") {
    body = {
      roomNumber: values.number,
      floor: Number(values.floor),
      roomTypeId: Number(values.roomTypeId),
      maxGuests: Number(values.capacity),
      status: values.status,
    };
  } else if (key === "services") {
    body = {
      name: values.name,
      description: values.description,
      unitPrice: Number(values.price),
    };
  } else if (key === "employees") {
    body = editing
      ? { fullName: values.name, phone: values.phone }
      : {
          fullName: values.name,
          email: values.email,
          phone: values.phone,
          role: values.role,
        };
  } else {
    body = { fullName: values.name, email: values.email, phoneNumber: values.phone };
  }
  const result = await api(path, {
    method: editing ? "PUT" : "POST",
    body,
    auth: true,
  });
  delete ctx.roomCreateConfirmed;
  delete ctx.typeCreateConfirmed;
  if (key === "employees" && !editing && result?.temporaryPassword) {
    ctx.issuedStaff = result;
  }
  if (key === "employees" && editing) {
    const old = db.employees.find((item) => item.id === ctx.edit);
    if (old && old.role !== values.role) {
      await api(`${route}/${encodeURIComponent(ctx.edit)}/role`, {
        method: "PUT",
        body: { role: values.role },
        auth: true,
      });
    }
  }
  await reload("Đã lưu vào database.");
}
