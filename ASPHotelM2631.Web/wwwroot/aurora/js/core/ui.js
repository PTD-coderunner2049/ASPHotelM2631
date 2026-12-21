import { esc } from "./store.js";
export const field = (
  name,
  label,
  type = "text",
  value = "",
  extra = "",
  required = true,
) =>
  `<label>${label}<input name="${name}" type="${type}" value="${esc(value)}" ${required ? "required" : ""} ${extra}></label>`;
export const select = (name, label, options, value = "") =>
  `<label>${label}<select name="${name}">${options
    .map((option) => {
      const item =
        typeof option === "object" ? option : { value: option, label: option };
      return `<option value="${esc(item.value)}" ${String(item.value) === String(value) ? "selected" : ""}>${esc(item.label)}</option>`;
    })
    .join("")}</select></label>`;
export const panel = (title, body) =>
  `<section class="panel"><h2>${title}</h2>${body}</section>`;
export const form = (body, action, label = "Lưu thông tin") =>
  `<form data-action="${action}"><div class="formgrid">${body}</div><button>${label}</button></form>`;
export const table = (headers, rows) =>
  `<div class="tablewrap"><table><thead><tr>${headers.map((h) => `<th>${h}</th>`).join("")}</tr></thead><tbody>${rows.map((row) => { const cells = Array.isArray(row) ? row : row.cells; const className = Array.isArray(row) ? "" : ` class="${row.className || ""}"`; return `<tr${className}>${cells.map((c) => `<td>${c}</td>`).join("")}</tr>`; }).join("") || `<tr><td colspan="${headers.length}">Chưa có dữ liệu</td></tr>`}</tbody></table></div>`;
export const pill = (s) =>
  `<span class="pill ${["Sạch", "Hoàn tất", "Đã thanh toán", "Đã xác nhận"].includes(s) ? "good" : ["Bảo dưỡng", "Tạm thời khóa", "Đã hủy"].includes(s) ? "bad" : "warn"}">${esc(s)}</span>`;
export const btn = (label, action, id = "", cls = "secondary") =>
  `<button type="button" class="${cls}" data-click="${action}" data-id="${esc(id)}">${label}</button>`;
export function toast(msg) {
  document.querySelector(".toast")?.remove();
  let el = document.createElement("div");
  el.className = "toast";
  el.setAttribute("role", "status");
  el.textContent = msg;
  document.body.append(el);
  setTimeout(() => el.remove(), 3500);
}
