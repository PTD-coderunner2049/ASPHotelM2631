import { db, money, esc } from "../core/store.js";
import { panel, form, field, select, btn } from "../core/ui.js";
import { container, photo, roomCard, searchForm } from "./shared.js";

export function renderRoomPage(page, ctx) {
  if (page === 0) {
    return `<section class="hero"><span class="hero-eyebrow">Aurora Hotel · Stay Your Way</span>
      <h1>Kỳ nghỉ đáng nhớ bắt đầu từ đây</h1>
      <p class="hero-sub">Khám phá phòng trống và giá phòng từ dữ liệu khách sạn.</p></section>
      <div class="searchbox">${searchForm(ctx)}</div>
      ${container(`<div class="sectionhead"><div><h2>Phòng nghỉ nổi bật</h2>
        <p class="muted">Lựa chọn cho kỳ nghỉ của bạn</p></div>${btn("Xem tất cả", "go", 1)}</div>
        <div class="grid">${db.rooms.slice(0, 6).map(roomCard).join("")}</div>`)}`;
  }

  if (page === 1) {
    const rooms = [...db.rooms].sort((a, b) =>
      ctx.sort === "Giá giảm dần" ? b.price - a.price : a.price - b.price,
    );
    return container(`${panel("Tìm phòng", searchForm(ctx))}
      <div class="results"><aside>${panel(
        "Bộ lọc",
        form(
          field(
            "maxPrice",
            "Giá tối đa",
            "number",
            ctx.maxPrice || 3000000,
            'min="0"',
          ) +
            select(
              "sort",
              "Sắp xếp",
              ["Giá tăng dần", "Giá giảm dần"],
              ctx.sort,
            ),
          "filter",
          "Áp dụng",
        ),
      )}</aside><section>
        <div class="sectionhead"><h2>${rooms.length} phòng phù hợp</h2></div>
        ${rooms.map(roomCard).join("") || panel("Không có phòng phù hợp", "Hãy thử ngày hoặc bộ lọc khác.")}
      </section></div>`);
  }

  if (page === 2) {
    const room = db.rooms.find((item) => item.id === ctx.room) || db.rooms[0];
    if (!room)
      return container(panel("Chưa có phòng", btn("Tìm phòng", "go", 1)));
    const type = db.types.find((item) => item.id === room.roomTypeId);
    return container(`${btn("← Kết quả tìm kiếm", "go", 1)}<div class="spacer"></div>
      ${panel(
        esc(room.name),
        `<img class="detailphoto" src="${esc(photo(room))}" alt="Phòng ${esc(room.number)}">
        <div class="detail-summary"><div><h3>Phòng ${esc(room.number)} · Tầng ${room.floor}</h3>
        <p class="muted">${esc(type?.description)} · ${esc(type?.amenities)}</p>
        <p>Tối đa ${room.capacity} khách</p></div>
        <div class="actions"><strong class="price">${money(room.price)}</strong>
        ${btn("Đặt phòng", "go", 3, "accent")}</div></div>`,
      )}`);
  }

  return null;
}
