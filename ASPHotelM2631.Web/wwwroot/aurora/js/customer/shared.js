import { db, money, esc, date } from "../core/store.js";
import { renderTemplate } from "../core/templates.js";

const fallbackPhoto =
  "https://images.unsplash.com/photo-1611892440504-42a792e24d32?auto=format&fit=crop&w=900&q=80";

export const container = (body) => `<div class="container">${body}</div>`;
export const photo = (room) => room.img || fallbackPhoto;

export function roomCard(room) {
  return renderTemplate("customer-room-card", {
    photo: esc(photo(room)),
    number: esc(room.number),
    name: esc(room.name),
    floor: esc(room.floor),
    capacity: esc(room.capacity),
    price: money(room.price),
    id: esc(room.id),
  });
}

export function searchForm(ctx) {
  const guests = Number(ctx.guests || 2);
  const selectedType = String(ctx.roomTypeId || "");
  const guestOptions = [1, 2, 3, 4]
    .map((value) => `<option value="${value}" ${value === guests ? "selected" : ""}>${value}</option>`)
    .join("");
  const typeOptions = db.types
    .map((type) => `<option value="${esc(type.id)}" ${String(type.id) === selectedType ? "selected" : ""}>${esc(type.name)}</option>`)
    .join("");
  return renderTemplate("customer-search-form", {
    start: esc(ctx.start || date()),
    end: esc(ctx.end || date(1)),
    minStart: date(),
    minEnd: date(1),
    guestOptions,
    typeOptions,
    allSelected: selectedType ? "" : "selected",
  });
}
