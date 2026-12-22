import { roles } from "./core/config.js";
import { api, getSession, query } from "./core/api.js";
import { db, esc, refresh, searchRooms } from "./core/store.js";
import { customer, account } from "./customer/views.js";
import { reception, housekeeping } from "./staff/views.js";
import { toast } from "./core/ui.js";
import { loadTemplates } from "./core/templates.js";
import { saveAdmin } from "./admin/actions.js";
import { admin } from "./admin/views.js";
import { handleClick } from "./handlers/click-actions.js";
import { handleSubmit } from "./handlers/form-actions.js";

const role = document.body.dataset.role;
const app = document.getElementById("app");
const [, pages] = roles[role];
const ctx = {};
let page = 0;
let liveRefreshPending = false;
let activityRefreshPending = false;
let templatesReady = false;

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

function render() {
  const session = getSession();
  const identity = session
    ? `<span>${esc(session.user.fullName)} (${esc(session.user.role)})</span>
       <button type="button" data-click="logout">Đăng xuất</button>`
    : role === "account"
      ? ""
      : `<div class="auth-nav"><a class="btn-link secondary" href="account.html#1">Đăng ký</a><a class="btn-link" href="account.html#0">Đăng nhập</a></div>`;
  const body = !canOpenRole()
    ? '<div class="container"><section class="panel"><h2>Cần đăng nhập đúng vai trò</h2><a class="btn-link" href="account.html#0">Đăng nhập</a></section></div>'
    : { customer, account, reception, housekeeping, admin }[role](page, ctx);
  document.getElementById("identity").innerHTML = identity;
  document.getElementById("current-page")?.replaceChildren(document.createTextNode(pages[page]));
  document.querySelectorAll("[data-page]").forEach((link) => {
    link.classList.toggle("active", Number(link.dataset.page) === page);
    if (role === "admin" && ["4", "5"].includes(link.dataset.page)) {
      link.hidden = session?.user?.role !== "Admin";
    }
  });
  app.innerHTML = body;
}

function isLiveOperationsPage() {
  if (role === "housekeeping") return page <= 2 && !ctx.issueRoomId;
  if (role === "reception") return page === 3;
  if (role === "admin") return page === 6;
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

async function refreshUserActivity() {
  if (role !== "admin" || page !== 5 || !ctx.userActivityId || activityRefreshPending || !canOpenRole()) return;
  activityRefreshPending = true;
  try {
    const logs = await api(`/api/admin/activity-logs?userId=${encodeURIComponent(ctx.userActivityId)}`, { auth: true });
    if (page === 5 && ctx.userActivityId) {
      ctx.activityLogs = Array.isArray(logs) ? logs : [];
      render();
    }
  } catch (error) {
    toast(error.message);
  } finally {
    activityRefreshPending = false;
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
  if (document.visibilityState === "visible") {
    void refreshLiveOperations();
    void refreshUserActivity();
  }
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
        `<option value="${room.id}">${esc(room.number)} · ${esc(room.roomType)} · tối đa ${room.maxGuests} khách</option>`,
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
  // Sau khi tạo/hủy booking, tải lại đúng khoảng ngày khách vừa tìm thay vì
  // quay về danh sách phòng trống cho đêm mặc định.
  await refresh(role, role === "customer" ? {
    checkIn: ctx.start, checkOut: ctx.end, guests: ctx.guests,
    roomTypeId: ctx.roomTypeId, maxPrice: ctx.maxPrice,
  } : {});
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

document.addEventListener("click", (event) =>
  handleClick(event, actionDependencies),
);
app.addEventListener("submit", (event) =>
  handleSubmit(event, actionDependencies),
);

window.addEventListener("hashchange", () => {
  if (!templatesReady) return;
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
    await loadTemplates(role);
    templatesReady = true;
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
