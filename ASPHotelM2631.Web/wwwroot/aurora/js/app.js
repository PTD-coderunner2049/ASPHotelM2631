import { roles } from "./config.js";
import { api, clearSession, getSession, query, setSession } from "./api.js";
import { db, esc, refresh, searchRooms } from "./store.js";
import { customer, account } from "./customer.js";
import { reception, housekeeping, admin } from "./staff.js";
import { toast } from "./ui.js";

const role = document.body.dataset.role;
const app = document.getElementById("app");
const [roleName, pages] = roles[role];
const ctx = {};
let page = 0;

const roleRoutes = {
  KhachHang: "customer",
  LeTan: "reception",
  BuongPhong: "housekeeping",
  Manager: "admin",
  Admin: "admin",
  KeToan: "account",
};

function canOpenRole() {
  if (["customer", "account"].includes(role)) return true;
  const current = getSession()?.user?.role;
  return role === "reception"
    ? current === "LeTan"
    : role === "housekeeping"
      ? ["BuongPhong", "Manager", "Admin"].includes(current)
      : ["Manager", "Admin"].includes(current);
}

function nav(indices) {
  return indices
    .map(
      (index) =>
        `<a href="#${index}" class="${page === index ? "active" : ""}">${esc(pages[index])}</a>`,
    )
    .join("");
}

function render() {
  const session = getSession();
  const brand =
    '<a class="brand" href="customer.html">aurora<span>hotel.</span></a>';
  const identity = session
    ? `<span>${esc(session.user.fullName)} (${esc(session.user.role)})</span>
       <button type="button" data-click="logout">Đăng xuất</button>`
    : '<a class="btn-link" href="account.html#0">Đăng nhập</a>';
  const body = !canOpenRole()
    ? '<div class="container"><section class="panel"><h2>Cần đăng nhập đúng vai trò</h2><a class="btn-link" href="account.html#0">Đăng nhập</a></section></div>'
    : { customer, account, reception, housekeeping, admin }[role](page, ctx);

  app.innerHTML = ["customer", "account"].includes(role)
    ? `<header class="top">${brand}<nav class="nav">${nav(role === "customer" ? [0, 1, 4] : [0, 1, 2])}</nav>
       <div class="actions">${identity}</div></header>${body}
       <footer>Aurora Hotel · Dữ liệu từ hệ thống quản lý khách sạn</footer>`
    : `<div class="shell"><aside class="sidebar">${brand}<p class="sidebar-subtitle">Hotel Operations</p>
       <nav>${nav(
         pages
           .map((_, index) => index)
           .filter(
             (index) =>
               !(
                 role === "admin" &&
                 index === 4 &&
                 session?.user?.role !== "Admin"
               ),
           ),
       )}</nav></aside>
       <main class="main"><header class="top"><div class="breadcrumb"><span>${esc(roleName)}</span>
       <span>/</span><strong>${esc(pages[page])}</strong></div><div class="actions">${identity}</div></header>${body}</main></div>`;
}

function go(index) {
  page = Math.max(0, Math.min(pages.length - 1, Number(index) || 0));
  if (location.hash !== `#${page}`) location.hash = page;
  render();
  if (role === "reception" && page === 2) {
    loadWalkinAvailability().catch((error) => toast(error.message));
  }
  scrollTo(0, 0);
}

async function loadWalkinAvailability() {
  const form = app.querySelector('form[data-action="walkin"]');
  if (!form) return;
  const checkIn = form.elements.start.value;
  const checkOut = form.elements.end.value;
  if (!checkIn || !checkOut || checkOut <= checkIn) return;
  const rooms = await api(
    `/api/reception/rooms/availability${query({ checkIn, checkOut })}`,
    {
      auth: true,
    },
  );
  const select = form.elements.roomId;
  const selected = select.value;
  select.innerHTML = rooms
    .map(
      (room) =>
        `<option value="${room.id}">${esc(room.number)} · ${esc(room.roomType)}</option>`,
    )
    .join("");
  if (rooms.some((room) => String(room.id) === selected))
    select.value = selected;
}

app.addEventListener("change", (event) => {
  if (
    event.target.closest('form[data-action="walkin"]') &&
    ["start", "end"].includes(event.target.name)
  ) {
    loadWalkinAvailability().catch((error) => toast(error.message));
  }
});

async function reload(message) {
  await refresh(role);
  delete ctx.edit;
  render();
  if (message) toast(message);
}

async function filterRooms() {
  await searchRooms({
    checkIn: ctx.start,
    checkOut: ctx.end,
    guests: ctx.guests,
    roomTypeId: ctx.roomTypeId,
    maxPrice: ctx.maxPrice,
  });
  go(1);
}

function requireBooking() {
  const booking = db.bookings.find((item) => item.id === ctx.booking);
  if (!booking) throw new Error("Vui lòng chọn booking trước.");
  return booking;
}

async function saveAdmin(values) {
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

app.addEventListener("click", async (event) => {
  const element = event.target.closest("[data-click]");
  if (!element) return;
  const action = element.dataset.click;
  const id = element.dataset.id;
  element.disabled = true;
  try {
    if (action === "go") go(id);
    else if (action === "room") {
      ctx.room = id;
      go(2);
    } else if (action === "booking") {
      ctx.booking = id;
      go(5);
    } else if (action === "staffBooking") {
      ctx.booking = id;
      go(4);
    } else if (action === "logout") {
      try {
        await api("/api/sessions/current", { method: "DELETE", auth: true });
      } finally {
        clearSession();
        location.href = "customer.html";
      }
    } else if (action === "clean" || action === "dirty") {
      await api(`/api/housekeeping/rooms/${id}/status`, {
        method: "PUT",
        body: { status: action === "clean" ? "Available" : "Dirty" },
        auth: true,
      });
      await reload("Đã cập nhật trạng thái phòng.");
    } else if (action === "resolve") {
      const resolution = prompt("Cách xử lý sự cố:");
      if (resolution?.trim()) {
        await api(`/api/staff/incidents/${id}/resolve`, {
          method: "POST",
          body: { resolution },
          auth: true,
        });
        await reload("Đã xử lý sự cố.");
      }
    } else if (action === "edit") {
      ctx.edit = id;
      render();
    } else if (action === "cancelEdit") {
      delete ctx.edit;
      render();
    } else if (action === "delete") {
      const [key, itemId] = id.split(":");
      const route = {
        types: "room-types",
        rooms: "rooms",
        services: "services",
        employees: "staff",
      }[key];
      if (!route) throw new Error("Danh mục không hợp lệ.");
      if (confirm("Xóa dữ liệu này khỏi database?")) {
        await api(`/api/admin/${route}/${encodeURIComponent(itemId)}`, {
          method: "DELETE",
          auth: true,
        });
        await reload("Đã xóa dữ liệu.");
      }
    } else if (action === "cancelBooking") {
      if (confirm("Hủy booking này?")) {
        await api(`/api/bookings/${encodeURIComponent(id)}`, {
          method: "DELETE",
          auth: true,
        });
        await reload("Đã hủy booking.");
        go(4);
      }
    } else if (action === "confirmBooking") {
      const booking = requireBooking();
      await api(`/api/reception/bookings/${booking.apiId}/confirm`, {
        method: "POST",
        body: { paidAmount: 0 },
        auth: true,
      });
      await reload("Đã xác nhận booking.");
    } else if (action === "pay") {
      const link = await api(
        `/api/bookings/${encodeURIComponent(id)}/payments`,
        {
          method: "POST",
          auth: true,
        },
      );
      location.href = link.paymentUrl;
    } else if (action === "resendOtp") {
      const email =
        ctx.email || document.querySelector('[name="email"]')?.value?.trim();
      if (!email) throw new Error("Hãy nhập email trên biểu mẫu xác thực.");
      await api("/api/email-verifications", {
        method: "POST",
        body: { identifier: email },
      });
      ctx.email = email;
      toast("Đã yêu cầu gửi lại mã OTP.");
    } else if (action === "retry") {
      await start();
    }
  } catch (error) {
    toast(error.message);
  } finally {
    element.disabled = false;
  }
});

app.addEventListener("submit", async (event) => {
  const form = event.target.closest("form[data-action]");
  if (!form) return;
  event.preventDefault();
  const values = Object.fromEntries(new FormData(form));
  const action = form.dataset.action;
  const submit = form.querySelector(
    'button[type="submit"], button:not([type])',
  );
  if (submit) submit.disabled = true;
  try {
    if (action === "search" || action === "filter") {
      if (action === "search" && values.end <= values.start) {
        throw new Error("Ngày trả phải sau ngày nhận.");
      }
      Object.assign(ctx, values);
      await filterRooms();
    } else if (action === "book") {
      const room = db.rooms.find((item) => item.id === ctx.room);
      if (!room) throw new Error("Vui lòng chọn phòng.");
      const result = await api("/api/bookings", {
        method: "POST",
        auth: true,
        body: {
          roomTypeId: room.roomTypeId,
          checkIn: values.start,
          checkOut: values.end,
          guests: Number(values.guests),
        },
      });
      await reload();
      ctx.booking = result.code;
      go(5);
      toast("Đã tạo booking trong database.");
    } else if (action === "walkin") {
      const result = await api("/api/reception/bookings", {
        method: "POST",
        auth: true,
        body: {
          guestId: Number(values.guestId),
          roomId: Number(values.roomId),
          checkIn: values.start,
          checkOut: values.end,
          guestCount: Number(values.guestCount),
          channel: "WalkIn",
        },
      });
      await reload();
      ctx.booking = result.code;
      go(4);
      toast("Đã tạo booking tại quầy.");
    } else if (action === "login") {
      const result = await api("/api/sessions", {
        method: "POST",
        body: { identifier: values.email, password: values.password },
      });
      setSession({
        token: result.token,
        expiresAt: result.expiresAt,
        user: result.user,
      });
      location.href = `${roleRoutes[result.user.role] || "customer"}.html`;
    } else if (action === "register") {
      if (values.password !== values.confirmPassword) {
        throw new Error("Hai mật khẩu không khớp.");
      }
      await api("/api/users", {
        method: "POST",
        body: {
          fullName: values.name,
          identifier: values.email,
          password: values.password,
        },
      });
      ctx.email = values.email;
      go(2);
      toast("Đã gửi mã OTP tới email đăng ký.");
    } else if (action === "otp") {
      await api("/api/email-verifications/confirm", {
        method: "POST",
        body: { identifier: values.email, code: values.otp },
      });
      go(0);
      toast("Xác thực thành công. Hãy đăng nhập.");
    } else if (action === "guest") {
      await api("/api/reception/guests", {
        method: "POST",
        auth: true,
        body: {
          fullName: values.name,
          phone: values.phone,
          email: values.email,
        },
      });
      await reload("Đã thêm khách vào database.");
    } else if (["checkin", "checkout", "extend", "move"].includes(action)) {
      const booking = requireBooking();
      const suffix = {
        checkin: "check-in",
        checkout: "check-out",
        extend: "extend",
        move: "change-room",
      }[action];
      const body =
        action === "checkin"
          ? { roomId: values.roomId ? Number(values.roomId) : null }
          : action === "checkout"
            ? {
                collectedAmount: Number(values.collectedAmount),
                method: values.method,
              }
            : action === "extend"
              ? { newCheckOut: values.newCheckOut }
              : { roomId: Number(values.roomId) };
      await api(
        `/api/staff/bookings/${encodeURIComponent(booking.id)}/${suffix}`,
        {
          method: "POST",
          body,
          auth: true,
        },
      );
      await reload("Đã cập nhật booking.");
      go(4);
    } else if (action === "issue") {
      await api(`/api/staff/rooms/${values.roomId}/incidents`, {
        method: "POST",
        auth: true,
        body: {
          description: values.description,
          blocksRoom: values.blocksRoom === "true",
        },
      });
      await reload("Đã ghi nhận sự cố.");
      go(4);
    } else if (action === "crud") {
      await saveAdmin(values);
    }
  } catch (error) {
    toast(error.message);
  } finally {
    if (submit) submit.disabled = false;
  }
});

window.addEventListener("hashchange", () => {
  const target = Number(location.hash.slice(1));
  if (Number.isInteger(target) && target >= 0 && target < pages.length) {
    page = target;
    render();
  }
});

async function start() {
  app.innerHTML =
    '<div class="container"><p>Đang tải dữ liệu từ database...</p></div>';
  try {
    if (canOpenRole()) await refresh(role);
    const paymentCode = new URLSearchParams(location.search).get("code");
    if (paymentCode) {
      ctx.booking = paymentCode;
      go(7);
    } else {
      go(Number(location.hash.slice(1)) || 0);
    }
  } catch (error) {
    app.innerHTML = `<div class="container"><section class="panel"><h2>Không tải được dữ liệu</h2><p>${esc(error.message)}</p>
      <button type="button" data-click="retry">Thử lại</button></section></div>`;
    toast(error.message);
  }
}

start();
