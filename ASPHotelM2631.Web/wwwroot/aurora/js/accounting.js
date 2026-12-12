import { api, clearSession, getSession, query } from "./core/api.js";
import { esc, money } from "./core/store.js";
import { table, pill, toast } from "./core/ui.js";
import { downloadInvoicePdf } from "./accounting-pdf.js";

const app = document.getElementById("app");
const session = getSession();
const page = document.body.dataset.accountingPage || "invoices";
const codeState = { code: "", bill: null, services: [] };
const today = new Date().toISOString().slice(0, 10);

function layout(content) {
  const name = session?.user?.fullName || "Kế toán";
  app.innerHTML = `<div class="shell">
    <aside class="sidebar">
      <span class="brand">aurora<span>hotel.</span></span>
      <p class="sidebar-subtitle">Kế toán</p>
      <nav>
        <a href="accounting.html" class="${page === "invoices" ? "active" : ""}">Hóa đơn</a>
        <a href="accounting-revenue.html" class="${page === "revenue" ? "active" : ""}">Doanh thu</a>
        <a href="accounting-reconciliation.html" class="${page === "reconciliation" ? "active" : ""}">Đối soát Stripe</a>
      </nav>
    </aside>
    <main class="main">
      <header class="top"><strong>Quản lý tài chính</strong>
        <div class="actions"><span>${esc(name)}</span>
          <button type="button" id="logout">Đăng xuất</button></div></header>
      <div class="container"><h1>${esc({
        invoices: "Hóa đơn và thanh toán",
        revenue: "Báo cáo doanh thu",
        reconciliation: "Đối soát giao dịch Stripe",
      }[page] || "Kế toán")}</h1>${content}</div>
    </main>
  </div>`;
  document.getElementById("logout").addEventListener("click", async () => {
    try {
      await api("/api/sessions/current", { method: "DELETE", auth: true });
    } finally {
      clearSession();
      location.href = "account.html#0";
    }
  });
}

function section(id, title, body) {
  return `<section id="${id}" class="panel"><h2>${title}</h2>${body}</section>`;
}

function invoiceRows(items) {
  return table(
    ["Booking", "Khách", "Tiền phòng", "Dịch vụ", "Tổng", "Trạng thái", "Ngày lập"],
    items.map((item) => [
      `<button type="button" class="secondary invoice-code" data-code="${esc(item.code)}">${esc(item.code)}</button>`,
      esc(item.guest),
      money(item.roomAmount),
      money(item.serviceAmount),
      money(item.totalAmount),
      pill(item.status === "Paid" ? "Đã thanh toán" : "Chưa thanh toán"),
      esc(new Date(item.issuedAt).toLocaleDateString("vi-VN")),
    ]),
  );
}

function billView(bill) {
  if (!bill) return '<p class="muted">Nhập mã booking để xem tiền phòng, dịch vụ và thanh toán.</p>';
  const services = table(
    ["Dịch vụ", "Số lượng", "Đơn giá", "Thành tiền", "Trạng thái"],
    bill.services.map((item) => [
      esc(item.name),
      esc(item.quantity),
      money(item.unitPrice),
      money(item.quantity * item.unitPrice),
      item.isVoided ? "Đã hủy" : "Đã ghi nhận",
    ]),
  );
  const payments = table(
    ["Mã giao dịch", "Phương thức", "Số tiền", "Trạng thái"],
    bill.payments.map((item) => [
      esc(item.txnRef),
      esc(item.method),
      money(item.amount),
      esc(item.status),
    ]),
  );
  return `<div class="invoice-summary">
    <h3>Hóa đơn · ${esc(bill.code)}</h3>
    <p>Khách: ${esc(bill.guest)} · Booking: ${esc(bill.bookingStatus)}</p>
    <div class="accounting-totals">
      <div><small>Tiền phòng</small><strong>${money(bill.roomAmount)}</strong></div>
      <div><small>Dịch vụ</small><strong>${money(bill.serviceAmount)}</strong></div>
      <div><small>Tổng hóa đơn</small><strong>${money(bill.totalAmount)}</strong></div>
      <div><small>Đã thu</small><strong>${money(bill.paidAmount)}</strong></div>
      <div><small>Còn phải thu</small><strong>${money(bill.balance)}</strong></div>
    </div>
    <h3>Dịch vụ sử dụng</h3>${services}
    <h3>Thanh toán</h3>${payments}
  </div>
  <div class="accounting-actions">
    ${bill.invoiceId ? `<button type="button" id="download-invoice">Tải hóa đơn PDF</button>` : `<button type="button" id="issue-invoice">Lập hóa đơn</button>`}
  </div>
  ${bill.invoiceId ? `<form id="adjust-form" class="accounting-form">
    <h3>Điều chỉnh tiền phòng</h3>
    <label>Tiền phòng mới<input name="roomAmount" type="number" min="0" value="${bill.roomAmount}" required /></label>
    <label>Lý do<input name="reason" maxlength="200" required /></label>
    <button>Cập nhật hóa đơn</button>
  </form>` : ""}
  ${bill.bookingStatus === "CheckedIn" ? `<form id="service-form" class="accounting-form">
    <h3>Ghi dịch vụ</h3>
    <label>Dịch vụ<select name="serviceId">${codeState.services.map((item) =>
      `<option value="${item.serviceId}">${esc(item.name)} · ${money(item.unitPrice)}</option>`).join("")}</select></label>
    <label>Số lượng<input name="quantity" type="number" min="1" max="100" value="1" required /></label>
    <button>Thêm dịch vụ</button>
  </form>` : ""}
  ${bill.invoiceId && bill.balance > 0 ? `<form id="payment-form" class="accounting-form">
    <h3>Ghi nhận thanh toán tại quầy</h3>
    <label>Số tiền<input name="amount" type="number" min="1" max="${bill.balance}" value="${bill.balance}" required /></label>
    <label>Phương thức<select name="method"><option value="Cash">Tiền mặt</option><option value="Transfer">Chuyển khoản</option></select></label>
    <input name="reference" type="hidden" value="${crypto.randomUUID()}" />
    <button>Ghi nhận</button>
  </form>` : ""}`;
}

async function loadBill(code) {
  codeState.code = code.trim().toUpperCase();
  codeState.bill = await api(`/api/accounting/bookings/${encodeURIComponent(codeState.code)}/bill`, { auth: true });
  document.getElementById("bill").innerHTML = billView(codeState.bill);
  document.getElementById("booking-code").value = codeState.code;
}

async function refreshInvoices() {
  const items = await api("/api/accounting/invoices", { auth: true });
  document.getElementById("invoice-list").innerHTML = invoiceRows(items);
}

async function refreshRevenue() {
  const form = document.getElementById("revenue-form");
  const values = Object.fromEntries(new FormData(form));
  const report = await api(`/api/accounting/revenue${query(values)}`, { auth: true });
  document.getElementById("revenue-result").innerHTML =
    `<p><strong>Tổng thu: ${money(report.total)}</strong> · ${report.transactionCount} giao dịch</p>` +
    table(["Ngày", "Doanh thu"], report.daily.map((item) => [esc(item.date), money(item.amount)]));
}

async function refreshReconciliation() {
  const rows = await api("/api/accounting/reconciliation", { auth: true });
  document.getElementById("reconciliation-result").innerHTML = table(
    ["Booking", "Mã giao dịch", "Mã Stripe", "Số tiền", "Trạng thái", "Đối soát"],
    rows.map((item) => [
      esc(item.code), esc(item.txnRef), esc(item.gatewayRef || "—"),
      money(item.amount), esc(item.status), esc(item.reconciliationStatus),
    ]),
  );
}

async function start() {
  if (!session || !["KeToan", "Admin"].includes(session.user?.role)) {
    layout(section("login", "Cần đăng nhập đúng vai trò",
      '<a class="btn-link" href="account.html#0">Đăng nhập</a>'));
    return;
  }
  if (page === "invoices") {
    layout(section("invoices", "Tra cứu hóa đơn",
      `<form id="lookup-form" class="accounting-form">
        <label>Mã booking<input id="booking-code" name="code" placeholder="Nhập mã booking" required /></label>
        <button>Tra cứu</button></form>
      <div id="bill">${billView(null)}</div>
      <h3>Hóa đơn gần đây</h3><div id="invoice-list">Đang tải...</div>`));
    codeState.services = await api("/api/services");
    await refreshInvoices();
    return;
  }

  if (page === "revenue") {
    layout(section("revenue", "Doanh thu theo ngày",
      `<form id="revenue-form" class="accounting-form">
        <label>Từ ngày<input name="from" type="date" required /></label>
        <label>Đến ngày<input name="to" type="date" value="${today}" required /></label>
        <button>Xem báo cáo</button></form><div id="revenue-result"></div>`));
    const from = new Date();
    from.setDate(from.getDate() - 30);
    document.querySelector('[name="from"]').value = from.toISOString().slice(0, 10);
    await refreshRevenue();
    return;
  }

  layout(section("reconciliation", "Giao dịch qua Stripe",
    '<p>So sánh trạng thái và số tiền thanh toán với cổng Stripe.</p><button type="button" id="reconcile">Đối soát</button><div id="reconciliation-result"></div>'));
}

app.addEventListener("click", async (event) => {
  const button = event.target.closest("button");
  if (!button) return;
  try {
    if (button.classList.contains("invoice-code")) await loadBill(button.dataset.code);
    else if (button.id === "issue-invoice") {
      await api(`/api/accounting/bookings/${encodeURIComponent(codeState.code)}/invoice`,
        { method: "POST", auth: true });
      await Promise.all([loadBill(codeState.code), refreshInvoices()]);
    } else if (button.id === "download-invoice") await downloadInvoicePdf(codeState.bill);
    else if (button.id === "reconcile") await refreshReconciliation();
  } catch (error) {
    toast(error.message);
  }
});

app.addEventListener("submit", async (event) => {
  const form = event.target.closest("form");
  if (!form) return;
  event.preventDefault();
  const values = Object.fromEntries(new FormData(form));
  try {
    if (form.id === "lookup-form") await loadBill(values.code);
    else if (form.id === "revenue-form") await refreshRevenue();
    else if (form.id === "adjust-form") {
      await api(`/api/accounting/invoices/${codeState.bill.invoiceId}/adjust`,
        { method: "PUT", auth: true, body: { roomAmount: Number(values.roomAmount), reason: values.reason } });
      await Promise.all([loadBill(codeState.code), refreshInvoices()]);
    } else if (form.id === "service-form") {
      await api(`/api/accounting/bookings/${encodeURIComponent(codeState.code)}/services`,
        { method: "POST", auth: true, body: { serviceId: Number(values.serviceId), quantity: Number(values.quantity) } });
      await loadBill(codeState.code);
    } else if (form.id === "payment-form") {
      await api(`/api/accounting/bookings/${encodeURIComponent(codeState.code)}/payments`,
        { method: "POST", auth: true, body: { amount: Number(values.amount), method: values.method, reference: values.reference } });
      await Promise.all([loadBill(codeState.code), refreshInvoices()]);
    }
  } catch (error) {
    toast(error.message);
  }
});

start().catch((error) => toast(error.message));
