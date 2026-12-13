export function renderTemplate(id, values = {}) {
  const template = document.getElementById(id);
  if (!(template instanceof HTMLTemplateElement)) {
    throw new Error(`Không tìm thấy mẫu giao diện: ${id}`);
  }

  return template.innerHTML.replace(/\{\{(\w+)\}\}/g, (match, key) =>
    Object.hasOwn(values, key) ? String(values[key] ?? "") : match,
  );
}
