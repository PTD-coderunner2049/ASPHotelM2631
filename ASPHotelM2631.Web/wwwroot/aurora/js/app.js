import { roles } from "./core/config.js";
import { api, getSession, query } from "./core/api.js";
import { db, esc, refresh, searchRooms } from "./core/store.js";
import { customer, account } from "./customer/views.js";
import { reception, housekeeping } from "./staff/views.js";
import { toast } from "./core/ui.js";
import { saveAdmin } from "./admin/actions.js";
import { admin } from "./admin/views.js";
import { handleClick } from "./handlers/click-actions.js";
import { handleSubmit } from "./handlers/form-actions.js";

const role = document.body.dataset.role;
const app = document.getElementById("app");
const [roleName, pages] = roles[role];
const ctx = {};
let page = 0;
let liveRefreshPending = false;

const roleRoutes = {
  KhachHang: "customer",
  LeTan: "reception",
  BuongPhong: "housekeeping",
  Manager: "admin",
  Admin: "admin",
  KeToan: "accounting",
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
  const isPublic = ["customer", "account"].includes(role);
  const brand = isPublic
    ? '<a class="brand" href="customer.html">aurora<span>hotel.</span></a>'
    : '<span class="brand">aurora<span>hotel.</span></span>';
  const identity = session
    ? `<span>${esc(session.user.fullName)} (${esc(session.user.role)})</span>
       <button type="button" data-click="logout">Đăng xuất</button>`
    : role === "account"
      ? ""
      : `<div class="auth-nav"><a class="btn-link secondary" href="account.html#1">Đăng ký</a><a class="btn-link" href="account.html#0">Đăng nhập</a></div>`;
  const body = !canOpenRole()
    ? '<div class="container"><section class="panel"><h2>Cần đăng nhập đúng vai trò</h2><a class="btn-link" href="account.html#0">Đăng nhập</a></section></div>'
    : { customer, account, reception, housekeeping, admin }[role](page, ctx);

  app.innerHTML = ["customer", "account"].includes(role)
    ? `<header class="top">${brand}${role === "customer" ? `<nav class="nav">${nav([0, 1, 4])}</nav>` : ""}
       ${identity ? `<div class="actions">${identity}</div>` : ""}</header>${body}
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

function isLiveOperationsPage() {
  if (role === "housekeeping") return page <= 2 && !ctx.issueRoomId;
  if (role === "reception") return page === 3;
  if (role === "admin") return page === 5;
  return false;
}

async function refreshLiveOperations() {
  if (!isLiveOperationsPage() || liveRefreshPending || !canOpenRole()) return;
  liveRefreshPending = true;
  try {
    await refresh(role);
    if (isLiveOperationsPage()) render();
  } catch (error) {
    toast(error.message);
  } finally {
    liveRefreshPending = false;
  }
}

function go(index) {
  delete ctx.modal;
  delete ctx.moveRooms;
  delete ctx.issueRoomId;
  page = Math.max(0, Math.min(pages.length - 1, Number(index) || 0));
  if (role === "admin" && page !== 4) delete ctx.issuedStaff;
  if (location.hash !== `#${page}`) location.hash = page;
  render();
  if (isLiveOperationsPage()) void refreshLiveOperations();
  if (role === "reception" && page === 1) {
    loadWalkinAvailability().catch((error) => toast(error.message));
  }
  scrollTo(0, 0);
}

setInterval(() => {
  if (document.visibilityState === "visible")
    void refreshLiveOperations();
}, 30_000);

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

const actionDependencies = {
  ctx,
  go,
  render,
  reload,
  role,
  roleRoutes,
  requireBooking,
  saveAdmin,
  filterRooms,
  start,
};

app.addEventListener("click", (event) =>
  handleClick(event, actionDependencies),
);
app.addEventListener("submit", (event) =>
  handleSubmit(event, actionDependencies),
);

window.addEventListener("hashchange", () => {
  const target = Number(location.hash.slice(1));
  if (Number.isInteger(target) && target >= 0 && target < pages.length) {
    page = target;
    if (role === "admin" && page !== 4) delete ctx.issuedStaff;
    render();
  }
});

async function start() {
  if (role === "account") {
    const destination = roleRoutes[getSession()?.user?.role];
    if (destination) {
      location.replace(`${destination}.html`);
      return;
    }
  }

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
