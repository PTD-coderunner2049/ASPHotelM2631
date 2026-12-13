const files = {
  account: ["shell", "aside", "tabs", "login", "register", "otp"],
  customer: ["search-form", "filter-form", "room-card", "home", "results", "room-detail"],
};
const templates = new Map();

export async function loadTemplates(role) {
  const entries = await Promise.all(
    (files[role] || []).map(async (name) => {
      const url = new URL(`../../templates/${role}/${name}.html`, import.meta.url);
      const response = await fetch(url);
      if (!response.ok) throw new Error(`Không tải được giao diện: ${url.pathname}`);
      return [`${role}-${name}`, await response.text()];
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
