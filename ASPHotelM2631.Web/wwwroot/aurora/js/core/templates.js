const files = {
  account: ["shell", "aside", "tabs", "login", "register", "otp", "forgot"],
  customer: [
    "search-form", "filter-form", "room-card", "home", "results", "room-detail",
    "booking-create", "booking-list",
    "booking-detail", "booking-payment", "booking-payment-result",
  ],
  staff: [
    "dashboard", "metric", "recent-bookings", "booking-table", "booking-row",
    "incident-panel", "incident-row", "incident-action",
  ],
  reception: [
    "walkin", "booking-list", "booking-detail", "move-modal", "move-form",
    "change-status", "move-button",
  ],
  housekeeping: [
    "board-map", "board-cleaning", "group-dirty", "group-cleaning",
    "group-issue", "group-clean", "group-occupied", "room-tile", "issue-modal",
    "clean-button", "issue-report",
  ],
  admin: [
    "catalog", "issued-staff", "form-types", "form-rooms", "form-services",
    "form-employees", "item-actions", "reset-button", "cancel-edit",
  ],
  accounting: [
    "login", "invoices", "revenue", "reconciliation", "empty-bill", "bill",
    "adjust-form", "service-form", "payment-form", "issue-action", "download-action",
  ],
};
const templates = new Map();

export async function loadTemplates(role) {
  const bundles = ["reception", "housekeeping", "admin"].includes(role)
    ? ["staff", role]
    : [role];
  const requested = bundles.flatMap((bundle) =>
    (files[bundle] || []).map((name) => ({ bundle, name })),
  );
  const entries = await Promise.all(
    requested.map(async ({ bundle, name }) => {
      const url = new URL(`../../templates/${bundle}/${name}.html`, import.meta.url);
      const response = await fetch(url);
      if (!response.ok) throw new Error(`Không tải được giao diện: ${url.pathname}`);
      return [`${bundle}-${name}`, await response.text()];
    }),
  );
  for (const [id, markup] of entries) templates.set(id, markup);
}

export function renderTemplate(id, values = {}) {
  const markup = templates.get(id);
  if (markup === undefined) throw new Error(`Không tìm thấy mẫu giao diện: ${id}`);
  return markup.replace(/\{\{(\w+)\}\}/g, (match, key) =>
    Object.hasOwn(values, key) ? String(values[key] ?? "") : match,
  );
}
