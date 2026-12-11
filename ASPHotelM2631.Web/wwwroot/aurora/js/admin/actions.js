import { api } from "../core/api.js";
import { db } from "../core/store.js";

export async function saveAdmin(values, { ctx, reload }) {
  const key = values.collection;
  const routes = {
    types: "/api/admin/room-types",
    rooms: "/api/admin/rooms",
    services: "/api/admin/services",
    employees: "/api/admin/staff",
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
      maxGuests: Number(values.capacity),
      basePrice: Number(values.price),
    };
  } else if (key === "rooms") {
    body = {
      roomNumber: values.number,
      floor: Number(values.floor),
      roomTypeId: Number(values.roomTypeId),
    };
  } else if (key === "services") {
    body = {
      name: values.name,
      description: values.description,
      unitPrice: Number(values.price),
    };
  } else {
    body = editing
      ? { fullName: values.name, email: values.email, phone: values.phone }
      : {
          fullName: values.name,
          email: values.email,
          phone: values.phone,
          role: values.role,
        };
  }
  const result = await api(path, {
    method: editing ? "PUT" : "POST",
    body,
    auth: true,
  });
  if (key === "employees" && !editing && result?.temporaryPassword) {
    alert(
      `Mật khẩu tạm của ${result.staff.email}: ${result.temporaryPassword}\nHãy lưu lại để bàn giao cho nhân viên.`,
    );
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
