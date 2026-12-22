import { api, clearSession, getSession, query } from "./core/api.js";
import { esc, money } from "./core/store.js";
import { table, pill, toast } from "./core/ui.js";
import { loadTemplates, renderTemplate } from "./core/templates.js";
import { downloadInvoicePdf } from "./accounting-pdf.js";

const app = document.getElementById("app");
const session = getSession();
const page = document.body.dataset.accountingPage || "invoices";
const codeState = { code: "", bill: null, services: [] };
const today = new Date().toISOString().slice(0, 10);
let revenueRequest = null;
let lastRevenueQuery = null;
let lastRevenueLoadedAt = 0;

function layout(content) {
  const name = session?.user?.fullName || "Kế toán";
  document.getElementById("accounting-name").textContent = name;
  document.getElementById("accounting-title").textContent = {
    invoices: "Hóa đơn và thanh toán",
    revenue: "Báo cáo doanh thu",
    reconciliation: "Đối soát giao dịch Stripe",
  }[page] || "Kế toán";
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
  const requestQuery = query(values);
  // Gộp request đang chạy và bỏ các lần bấm lặp trong 3 giây. Sau đó vẫn cho
  // tải lại cùng khoảng ngày để kế toán thấy doanh thu mới phát sinh.
  if (revenueRequest) return revenueRequest;
  if (requestQuery === lastRevenueQuery && Date.now() - lastRevenueLoadedAt < 3_000) return;
  const button = form.querySelector("button");
  button.disabled = true;
  revenueRequest = (async () => {
    const report = await api(`/api/accounting/revenue${requestQuery}`, { auth: true });
    document.getElementById("revenue-result").innerHTML =
      `<p><strong>Tổng thu: ${money(report.total)}</strong> · ${report.transactionCount} giao dịch</p>` +
      table(["Ngày", "Doanh thu"], report.daily.map((item) => [esc(item.date), money(item.amount)]));
    lastRevenueQuery = requestQuery;
    lastRevenueLoadedAt = Date.now();
  })();
  try {
    await revenueRequest;
  } finally {
    revenueRequest = null;
    button.disabled = false;
  }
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
  await loadTemplates("accounting");
  if (!session || !["KeToan", "Admin"].includes(session.user?.role)) {
    layout(renderTemplate("accounting-login"));
    return;
  }
  if (page === "invoices") {
    layout(renderTemplate("accounting-invoices", { emptyBill: billView(null) }));
    codeState.services = await api("/api/services");
    await refreshInvoices();
    return;
  }

  if (page === "revenue") {
    layout(renderTemplate("accounting-revenue", { today }));
    const from = new Date();
    from.setDate(from.getDate() - 30);
    document.querySelector('[name="from"]').value = from.toISOString().slice(0, 10);
    await refreshRevenue();
    return;
  }

  layout(renderTemplate("accounting-reconciliation"));
}

app.addEventListener("click", async (event) => {
  const button = event.target.closest("button");
  if (!button) return;
  try {
    if (button.classList.contains("invoice-code")) await loadBill(button.dataset.code);
    else if (button.id === "revenue-report") await refreshRevenue();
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
