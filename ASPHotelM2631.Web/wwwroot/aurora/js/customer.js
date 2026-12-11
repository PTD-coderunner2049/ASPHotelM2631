import { getSession } from "./api.js";
import { db, money, esc, date } from "./store.js";
import { field, select, panel, form, table, pill, btn } from "./ui.js";

const container = (body) => `<div class="container">${body}</div>`;
const fallbackPhoto =
  "https://images.unsplash.com/photo-1611892440504-42a792e24d32?auto=format&fit=crop&w=900&q=80";
const photo = (room) => room.img || fallbackPhoto;

function card(room) {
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

function searchForm(ctx) {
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

export function customer(page, ctx) {
  const room = db.rooms.find((item) => item.id === ctx.room) || db.rooms[0];
  const booking = db.bookings.find((item) => item.id === ctx.booking);

  if (page === 0) {
    return `<section class="hero"><span class="hero-eyebrow">Aurora Hotel · Stay Your Way</span>
      <h1>Kỳ nghỉ đáng nhớ bắt đầu từ đây</h1>
      <p class="hero-sub">Khám phá phòng trống và giá phòng từ dữ liệu khách sạn.</p></section>
      <div class="searchbox">${searchForm(ctx)}</div>
      ${container(`<div class="sectionhead"><div><h2>Phòng nghỉ nổi bật</h2>
        <p class="muted">Lựa chọn cho kỳ nghỉ của bạn</p></div>${btn("Xem tất cả", "go", 1)}</div>
        <div class="grid">${db.rooms.slice(0, 6).map(card).join("")}</div>`)}`;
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
        ${rooms.map(card).join("") || panel("Không có phòng phù hợp", "Hãy thử ngày hoặc bộ lọc khác.")}
      </section></div>`);
  }

  if (!room && [2, 3].includes(page)) {
    return container(panel("Chưa có phòng", btn("Tìm phòng", "go", 1)));
  }

  if (page === 2) {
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

  if (page === 3) {
    if (getSession()?.user?.role !== "KhachHang") {
      return container(
        panel(
          "Đăng nhập để đặt phòng",
          '<a class="btn-link" href="account.html#0">Đăng nhập tài khoản khách hàng</a>',
        ),
      );
    }
    return container(
      panel(
        "Thông tin đặt phòng",
        `<p>${esc(room.name)} · ${money(room.price)} / đêm</p>
      ${form(
        field(
          "start",
          "Nhận phòng",
          "date",
          ctx.start || date(),
          `min="${date()}"`,
        ) +
          field("end", "Trả phòng", "date", ctx.end || date(1)) +
          select(
            "guests",
            "Số khách",
            Array.from({ length: room.capacity }, (_, i) => i + 1),
            ctx.guests || 2,
          ),
        "book",
        "Xác nhận đặt phòng",
      )}`,
      ),
    );
  }

  if (page === 4) {
    if (getSession()?.user?.role !== "KhachHang") {
      return container(
        panel(
          "Đặt phòng của tôi",
          '<a class="btn-link" href="account.html#0">Đăng nhập để xem booking</a>',
        ),
      );
    }
    return container(
      panel(
        "Đặt phòng của tôi",
        table(
          ["Mã", "Loại phòng", "Nhận", "Trả", "Trạng thái", ""],
          db.bookings.map((item) => [
            esc(item.id),
            esc(item.room),
            esc(item.start),
            esc(item.end),
            pill(item.status),
            btn("Chi tiết", "booking", item.id),
          ]),
        ),
      ),
    );
  }

  if (!booking)
    return container(panel("Chọn booking", btn("Danh sách booking", "go", 4)));

  if (page === 5) {
    const canCancel = ["Held", "Pending", "Confirmed"].includes(
      booking.rawStatus,
    );
    return container(
      panel(
        `Chi tiết ${esc(booking.id)}`,
        `<div class="booking-meta">
      <div><strong>Khách:</strong> ${esc(booking.guest)}</div>
      <div><strong>Loại phòng:</strong> ${esc(booking.room)}</div>
      <div><strong>Lưu trú:</strong> ${esc(booking.start)} → ${esc(booking.end)}</div>
      <div><strong>Tổng tiền:</strong> ${money(booking.total)}</div>
      <div>${pill(booking.status)}</div></div>
      <div class="actions">${canCancel ? btn("Thanh toán", "go", 6, "primary") : ""}
      ${canCancel ? btn("Hủy booking", "cancelBooking", booking.id, "danger") : ""}</div>`,
      ),
    );
  }

  if (page === 6) {
    return container(
      panel(
        "Thanh toán",
        `<p>Booking ${esc(booking.id)} · ${money(booking.total)}</p>
      <p>Bạn sẽ được chuyển đến cổng thanh toán Stripe.</p>
      ${btn("Tiếp tục thanh toán", "pay", booking.id, "primary")}`,
      ),
    );
  }

  const paymentStatus = new URLSearchParams(location.search).get("status");
  return container(
    panel(
      "Kết quả thanh toán",
      `<p>Mã booking: ${esc(booking.id)}</p>
    <p>Trạng thái: ${esc(paymentStatus || booking.status)}</p>
    ${btn("Về đặt phòng của tôi", "go", 4)}`,
    ),
  );
}

export function account(page, ctx) {
  const title = ["Đăng nhập", "Tạo tài khoản", "Xác thực email"][page];
  const aside = `<aside class="auth-aside"><a class="brand" href="customer.html">aurora<span>hotel.</span></a>
    <div class="auth-aside-copy"><span class="auth-aside-eyebrow">Aurora Member Club</span>
    <h2>Chào mừng đến Aurora Hotel</h2><p>Đặt phòng và quản lý kỳ nghỉ của bạn.</p></div></aside>`;
  const tabs =
    page === 2
      ? ""
      : `<div class="auth-tabs">
    ${btn("Đăng nhập", "go", 0)} ${btn("Đăng ký", "go", 1)}</div>`;
  const fields =
    page === 1
      ? field("name", "Họ tên") +
        field("email", "Email", "email") +
        field("password", "Mật khẩu", "password", "", 'minlength="8"') +
        field(
          "confirmPassword",
          "Nhập lại mật khẩu",
          "password",
          "",
          'minlength="8"',
        )
      : page === 2
        ? field("email", "Email", "email", ctx.email || "") +
          field("otp", "Mã OTP", "text", "", 'pattern="[0-9]{6}" maxlength="6"')
        : field("email", "Email", "email") +
          field("password", "Mật khẩu", "password");
  const content = `<div class="auth-head"><h1>${title}</h1></div>
    ${form(fields, ["login", "register", "otp"][page], title)}
    ${page === 2 ? btn("Gửi lại mã", "resendOtp") : ""}`;
  return `<div class="auth-page"><div class="auth-shell">${aside}
    <div class="auth-main">${tabs}${content}</div></div></div>`;
}
