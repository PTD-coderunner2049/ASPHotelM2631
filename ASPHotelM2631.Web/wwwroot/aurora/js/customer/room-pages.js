import { db, money, esc } from "../core/store.js";
import { panel, btn } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { container, photo, roomCard, searchForm } from "./shared.js";

export function renderRoomPage(page, ctx) {
  if (page === 0) {
    return renderTemplate("customer-home", {
      search: searchForm(ctx),
      rooms: db.rooms.slice(0, 6).map(roomCard).join(""),
    });
  }

  if (page === 1) {
    const rooms = [...db.rooms].sort((a, b) =>
      ctx.sort === "Giá giảm dần" ? b.price - a.price : a.price - b.price,
    );
    const filter = renderTemplate("customer-filter-form", {
      maxPrice: esc(ctx.maxPrice || 3000000),
      ascending: ctx.sort === "Giá giảm dần" ? "" : "selected",
      descending: ctx.sort === "Giá giảm dần" ? "selected" : "",
    });
    return renderTemplate("customer-results", {
      search: searchForm(ctx),
      filter,
      count: rooms.length,
      rooms: rooms.map(roomCard).join("") || panel("Không có phòng phù hợp", "Hãy thử ngày hoặc bộ lọc khác."),
    });
  }

  if (page === 2) {
    const room = db.rooms.find((item) => item.id === ctx.room) || db.rooms[0];
    if (!room)
      return container(panel("Chưa có phòng", btn("Tìm phòng", "go", 1)));
    const type = db.types.find((item) => item.id === room.roomTypeId);
    return renderTemplate("customer-room-detail", {
      name: esc(room.name),
      photo: esc(photo(room)),
      number: esc(room.number),
      floor: esc(room.floor),
      description: esc(type?.description),
      amenities: esc(type?.amenities),
      capacity: esc(room.capacity),
      price: money(room.price),
    });
  }

  return null;
}
