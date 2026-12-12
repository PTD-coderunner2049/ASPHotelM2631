import { db, money, esc, date } from "../core/store.js";
import { field, select, btn } from "../core/ui.js";

const fallbackPhoto =
  "https://images.unsplash.com/photo-1611892440504-42a792e24d32?auto=format&fit=crop&w=900&q=80";

export const container = (body) => `<div class="container">${body}</div>`;
export const photo = (room) => room.img || fallbackPhoto;

export function roomCard(room) {
  return `<article class="roomcard">
    <div class="roomcard-media"><img src="${esc(photo(room))}" alt="Phòng ${esc(room.number)}"></div>
    <div class="info"><span class="pill good">Phòng ${esc(room.number)}</span>
      <h3>${esc(room.name)}</h3>
      <p class="muted">Tầng ${room.floor} · Tối đa ${room.capacity} khách</p>
      <div class="room-footer"><div><div class="price">${money(room.price)}</div>
        <span class="price-unit">mỗi đêm</span></div>
        ${btn("Xem phòng", "room", room.id, "primary")}</div>
    </div>
  </article>`;
}

export function searchForm(ctx) {
  const typeOptions = [
    { value: "", label: "Tất cả" },
    ...db.types.map((type) => ({ value: type.id, label: type.name })),
  ];
  return `<form class="formgrid" data-action="search">
    ${field("start", "Nhận phòng", "date", ctx.start || date(), `min="${date()}"`)}
    ${field("end", "Trả phòng", "date", ctx.end || date(1), `min="${date(1)}"`)}
    ${select("guests", "Số khách", [1, 2, 3, 4], ctx.guests || 2)}
    ${select("roomTypeId", "Loại phòng", typeOptions, ctx.roomTypeId || "")}
    <button>Tìm phòng</button>
  </form>`;
}
