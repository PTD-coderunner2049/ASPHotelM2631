import { api, clearSession, getSession, query } from "./core/api.js";
import { esc, money } from "./core/store.js";
import { table, pill, toast } from "./core/ui.js";
import { loadTemplates, renderTemplate } from "./core/templates.js";
import { roles } from "./core/config.js";
import { downloadInvoicePdf } from "./accounting-pdf.js";

const app = document.getElementById("app");
const session = getSession();
const codeState = { code: "", bill: null, services: [] };
const today = new Date().toISOString().slice(0, 10);
let templatesReady = false;

function currentPageIndex() {
  const index = Number(location.hash.slice(1));
  return Number.isInteger(index) && index >= 0 && index < roles.accounting[1].length ? index : 0;
}

function layout(content, pageIndex = currentPageIndex()) {
  const name = session?.user?.fullName || "Kế toán";
  document.getElementById("accounting-name").textContent = name;
  document.getElementById("accounting-title").textContent = roles.accounting[1][pageIndex];
  document.querySelectorAll("[data-page]").forEach((link) => {
    link.classList.toggle("active", Number(link.dataset.page) === pageIndex);
  });
  app.innerHTML = content;
}

document.getElementById("logout").addEventListener("click", async () => {
  try {
    await api("/api/sessions/current", { method: "DELETE", auth: true });
  } finally {
    clearSession();
    location.href = "account.html#0";
  }
});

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
  if (!bill) return renderTemplate("accounting-empty-bill");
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
  const serviceOptions = codeState.services.map((item) =>
    `<option value="${esc(item.serviceId)}">${esc(item.name)} · ${money(item.unitPrice)}</option>`,
  ).join("");
  return renderTemplate("accounting-bill", {
    code: esc(bill.code),
    guest: esc(bill.guest),
    bookingStatus: esc(bill.bookingStatus),
    roomAmount: money(bill.roomAmount),
    serviceAmount: money(bill.serviceAmount),
    totalAmount: money(bill.totalAmount),
    paidAmount: money(bill.paidAmount),
    balance: money(bill.balance),
    services,
    payments,
    invoiceAction: renderTemplate(bill.invoiceId ? "accounting-download-action" : "accounting-issue-action"),
    adjustForm: bill.invoiceId
      ? renderTemplate("accounting-adjust-form", { roomAmount: esc(bill.roomAmount) })
      : "",
    serviceForm: bill.bookingStatus === "CheckedIn"
      ? renderTemplate("accounting-service-form", { serviceOptions })
      : "",
    paymentForm: bill.invoiceId && bill.balance > 0
      ? renderTemplate("accounting-payment-form", {
          balance: esc(bill.balance),
          reference: crypto.randomUUID(),
        })
      : "",
  });
}

async function loadBill(code) {
  codeState.code = code.trim().toUpperCase();
  codeState.bill = await api(`/api/accounting/bookings/${encodeURIComponent(codeState.code)}/bill`, { auth: true });
  const bill = document.getElementById("bill");
  if (!bill) return;
  bill.innerHTML = billView(codeState.bill);
  document.getElementById("booking-code").value = codeState.code;
}

async function refreshInvoices() {
  const items = await api("/api/accounting/invoices", { auth: true });
  const list = document.getElementById("invoice-list");
  if (list) list.innerHTML = invoiceRows(items);
}

async function refreshRevenue() {
  const form = document.getElementById("revenue-form");
  const values = Object.fromEntries(new FormData(form));
  const report = await api(`/api/accounting/revenue${query(values)}`, { auth: true });
  const result = document.getElementById("revenue-result");
  if (!result) return;
  result.hidden = false;
  document.getElementById("revenue-total").textContent = money(report.total);
  document.getElementById("revenue-count").textContent = report.transactionCount;
  document.getElementById("revenue-table").innerHTML =
    table(["Ngày", "Doanh thu"], report.daily.map((item) => [esc(item.date), money(item.amount)]));
}

async function refreshReconciliation() {
  const rows = await api("/api/accounting/reconciliation", { auth: true });
  const result = document.getElementById("reconciliation-result");
  if (!result) return;
  result.innerHTML = table(
    ["Booking", "Mã giao dịch", "Mã Stripe", "Số tiền", "Trạng thái", "Đối soát"],
    rows.map((item) => [
      esc(item.code), esc(item.txnRef), esc(item.gatewayRef || "—"),
      money(item.amount), esc(item.status), esc(item.reconciliationStatus),
    ]),
  );
}

async function showPage() {
  const pageIndex = currentPageIndex();
  if (!session || !["KeToan", "Admin"].includes(session.user?.role)) {
    layout(renderTemplate("accounting-login"), pageIndex);
    return;
  }
  if (pageIndex === 0) {
    layout(renderTemplate("accounting-invoices", { emptyBill: billView(null) }), pageIndex);
    codeState.services = await api("/api/services");
    if (currentPageIndex() !== pageIndex) return;
    await refreshInvoices();
    if (codeState.code) await loadBill(codeState.code);
    return;
  }

  if (pageIndex === 1) {
    layout(renderTemplate("accounting-revenue", { today }), pageIndex);
    const from = new Date();
    from.setDate(from.getDate() - 30);
    document.querySelector('[name="from"]').value = from.toISOString().slice(0, 10);
    await refreshRevenue();
    return;
  }

  layout(renderTemplate("accounting-reconciliation"), pageIndex);
}

async function start() {
  await loadTemplates("accounting");
  templatesReady = true;
  await showPage();
}

window.addEventListener("hashchange", () => {
  if (templatesReady) showPage().catch((error) => toast(error.message));
});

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
