import { getSession } from "./api.js";
import { db, esc, money, date } from "./store.js";
import { field, select, panel, form, table, pill, btn } from "./ui.js";

const wrap = (body) => `<div class="container">${body}</div>`;
const roomOptions = (exclude) =>
  db.rooms
    .filter((room) => room.id !== exclude && room.status !== "Sự cố")
    .map((room) => ({
      value: room.id,
      label: `${room.number} · ${room.name}`,
    }));

function bookingTable() {
  return table(
    ["Mã", "Khách", "Phòng", "Nhận / trả", "Trạng thái", ""],
    db.bookings.map((booking) => [
      esc(booking.id),
      esc(booking.guest),
      esc(booking.room),
      `${esc(booking.start)} / ${esc(booking.end)}`,
      pill(booking.status),
      btn("Chi tiết", "staffBooking", booking.id),
    ]),
  );
}

function dashboard(role) {
  const clean = db.rooms.filter((room) => room.status === "Sạch").length;
  const dirty = db.rooms.filter((room) => room.status === "Cần dọn").length;
  const open = db.issues.filter((issue) => issue.status === "Mở").length;
  const metrics =
    role === "housekeeping"
      ? [
          ["Phòng sạch", clean],
          ["Cần dọn", dirty],
          ["Sự cố mở", open],
          ["Tổng phòng", db.rooms.length],
        ]
      : [
          ["Tổng phòng", db.rooms.length],
          ["Booking", db.bookings.length],
          [
            "Đang lưu trú",
            db.bookings.filter((booking) => booking.rawStatus === "CheckedIn")
              .length,
          ],
          ["Sự cố mở", open],
        ];
  return `<h1 class="staff-title">Tổng quan ${role === "admin" ? "quản trị" : role === "reception" ? "lễ tân" : "buồng phòng"}</h1>
    <div class="grid">${metrics
      .map(
        ([name, value]) =>
          `<div class="metric"><small>${name}</small><strong>${value}</strong></div>`,
      )
      .join("")}</div>
    ${role === "housekeeping" ? "" : panel("Booking gần đây", bookingTable())}`;
}

export function reception(page, ctx) {
  if (page === 0) return wrap(dashboard("reception"));

  if (page === 1) {
    const guests = db.guests.map((guest) => [
      esc(guest.id),
      esc(guest.name),
      esc(guest.phone),
      esc(guest.email),
    ]);
    return wrap(
      panel(
        "Quản lý khách",
        form(
          field("name", "Họ tên") +
            field("phone", "Số điện thoại", "tel") +
            field("email", "Email", "email"),
          "guest",
          "Thêm khách",
        ) +
          `<div class="spacer"></div>${table(["Mã", "Họ tên", "Số điện thoại", "Email"], guests)}`,
      ),
    );
  }

  if (page === 2) {
    return wrap(
      panel(
        "Đặt phòng tại quầy",
        form(
          select(
            "guestId",
            "Khách",
            db.guests.map((guest) => ({
              value: guest.id,
              label: `${guest.name} (${guest.phone})`,
            })),
          ) +
            select("roomId", "Phòng", roomOptions()) +
            field("start", "Nhận phòng", "date", date()) +
            field("end", "Trả phòng", "date", date(1)) +
            select("guestCount", "Số khách", [1, 2, 3, 4]),
          "walkin",
          "Tạo booking",
        ),
      ),
    );
  }

  if (page === 3) return wrap(panel("Danh sách booking", bookingTable()));
  const booking = db.bookings.find((item) => item.id === ctx.booking);
  if (!booking) return wrap(panel("Chọn booking để thao tác", bookingTable()));

  if (page === 4) {
    return wrap(
      panel(
        `Chi tiết ${esc(booking.id)}`,
        `<div class="booking-meta">
      <div><strong>Khách:</strong> ${esc(booking.guest)}</div>
      <div><strong>Phòng:</strong> ${esc(booking.room)}</div>
      <div><strong>Thời gian:</strong> ${esc(booking.start)} → ${esc(booking.end)}</div>
      <div><strong>Tổng tiền:</strong> ${money(booking.total)}</div>
      <div>${pill(booking.status)}</div></div>
      <div class="actions">${[5, 6, 7, 8]
        .map((target, index) =>
          btn(
            ["Check-in", "Check-out", "Gia hạn", "Đổi phòng"][index],
            "go",
            target,
            index === 0 ? "primary" : "secondary",
          ),
        )
        .join("")}
        ${
          booking.apiId && booking.rawStatus === "Pending"
            ? btn("Xác nhận", "confirmBooking", booking.id, "primary")
            : ""
        }
      </div>`,
      ),
    );
  }

  const labels = ["Check-in", "Check-out", "Gia hạn", "Đổi phòng"];
  let inputs = "<p>Xác nhận thao tác với booking này.</p>";
  if (page === 5)
    inputs = select(
      "roomId",
      "Phòng nhận",
      [{ value: "", label: "Tự chọn phòng phù hợp" }, ...roomOptions()],
      booking.roomId || "",
    );
  if (page === 6)
    inputs =
      field(
        "collectedAmount",
        "Số tiền thu thêm",
        "number",
        0,
        'min="0" step="0.01"',
      ) + select("method", "Phương thức", ["Cash", "Card", "Transfer"]);
  if (page === 7)
    inputs = field("newCheckOut", "Ngày trả mới", "date", booking.end);
  if (page === 8)
    inputs = select("roomId", "Phòng mới", roomOptions(String(booking.roomId)));
  return wrap(
    panel(
      `${labels[page - 5]} · ${esc(booking.id)}`,
      form(
        inputs,
        ["checkin", "checkout", "extend", "move"][page - 5],
        "Xác nhận",
      ),
    ),
  );
}

export function housekeeping(page) {
  if (page === 0) return wrap(dashboard("housekeeping"));

  if (page === 1 || page === 2) {
    const rooms = db.rooms.filter(
      (room) => page === 1 || room.status === "Cần dọn",
    );
    return wrap(
      panel(
        page === 1 ? "Sơ đồ phòng" : "Danh sách cần dọn",
        `<div class="grid">${
          rooms
            .map(
              (
                room,
              ) => `<article class="roomtile ${room.status === "Sạch" ? "clean" : room.status === "Sự cố" ? "issue" : "dirty"}">
        <div class="roomtile-head"><h3>${esc(room.number)}</h3>${pill(room.status)}</div>
        <p class="muted">${esc(room.name)} · Tầng ${room.floor}</p>
        <div class="actions">${btn("Đã dọn", "clean", room.id, "primary")}
          ${btn("Cần dọn", "dirty", room.id)}</div></article>`,
            )
            .join("") || "<p>Không có phòng phù hợp.</p>"
        }</div>`,
      ),
    );
  }

  if (page === 3) {
    return wrap(
      panel(
        "Báo cáo sự cố",
        form(
          select("roomId", "Phòng", roomOptions()) +
            field("description", "Mô tả sự cố") +
            select("blocksRoom", "Chặn phòng", [
              { value: "true", label: "Có" },
              { value: "false", label: "Không" },
            ]),
          "issue",
          "Gửi báo cáo",
        ),
      ),
    );
  }

  const canResolve = ["Admin", "Manager"].includes(getSession()?.user?.role);
  return wrap(
    panel(
      "Sự cố phòng",
      table(
        ["Mã", "Phòng", "Mô tả", "Trạng thái", ""],
        db.issues.map((issue) => [
          esc(issue.id),
          esc(issue.room),
          esc(issue.description),
          pill(issue.status),
          canResolve && issue.status === "Mở"
            ? btn("Hoàn tất", "resolve", issue.id, "primary")
            : "—",
        ]),
      ),
    ),
  );
}

const roleOptions = [
  { value: "LeTan", label: "Lễ tân" },
  { value: "BuongPhong", label: "Buồng phòng" },
  { value: "KeToan", label: "Kế toán" },
  { value: "Manager", label: "Quản lý" },
  { value: "Admin", label: "Quản trị" },
];

function adminForm(key, record) {
  if (key === "types")
    return (
      field("name", "Tên loại phòng", "text", record?.name) +
      field("description", "Mô tả", "text", record?.description, "", false) +
      field(
        "amenities",
        "Tiện nghi, cách nhau bằng dấu phẩy",
        "text",
        record?.amenities,
      ) +
      field(
        "capacity",
        "Sức chứa",
        "number",
        record?.capacity || 2,
        'min="1"',
      ) +
      field("price", "Giá / đêm", "number", record?.price || 0, 'min="0"') +
      field("img", "URL ảnh", "url", record?.img || "", "", false)
    );
  if (key === "rooms")
    return (
      field("number", "Số phòng", "text", record?.number) +
      field("floor", "Tầng", "number", record?.floor || 1, 'min="0"') +
      select(
        "roomTypeId",
        "Loại phòng",
        db.types.map((type) => ({
          value: type.id,
          label: type.name,
        })),
        record?.roomTypeId,
      )
    );
  if (key === "services")
    return (
      field("name", "Tên dịch vụ", "text", record?.name) +
      field("description", "Mô tả", "text", record?.description, "", false) +
      field("price", "Đơn giá", "number", record?.price || 0, 'min="0"')
    );
  return (
    field("name", "Họ tên", "text", record?.name) +
    field("email", "Email", "email", record?.email) +
    field("phone", "Số điện thoại", "tel", record?.phone, "", false) +
    select("role", "Vai trò", roleOptions, record?.role)
  );
}

export function admin(page, ctx) {
  if (page === 0) return wrap(dashboard("admin"));
  if (page === 4 && getSession()?.user?.role !== "Admin") {
    return wrap(
      panel("Không có quyền", "Chỉ quản trị viên được quản lý nhân viên."),
    );
  }

  const key = ["", "types", "rooms", "services", "employees"][page];
  const title = ["", "Loại phòng", "Phòng", "Dịch vụ", "Nhân viên"][page];
  const record = db[key].find((item) => String(item.id) === String(ctx.edit));
  const columns =
    key === "rooms"
      ? ["Số phòng", "Loại", "Tầng", "Trạng thái"]
      : key === "employees"
        ? ["Mã", "Họ tên", "Email", "Vai trò"]
        : ["Mã", "Tên", "Giá", "Trạng thái"];
  const rows = db[key].map((item) => {
    const values =
      key === "rooms"
        ? [esc(item.number), esc(item.name), esc(item.floor), pill(item.status)]
        : key === "employees"
          ? [esc(item.id), esc(item.name), esc(item.email), esc(item.role)]
          : [
              esc(item.id),
              esc(item.name),
              money(item.price),
              item.isActive ? "Hoạt động" : "Đã khóa",
            ];
    return [
      ...values,
      `<div class="actions">${btn("Sửa", "edit", item.id)}
      ${btn("Xóa", "delete", `${key}:${item.id}`, "danger")}</div>`,
    ];
  });

  return wrap(
    panel(
      `Quản lý ${title.toLowerCase()}`,
      form(
        adminForm(key, record) +
          `<input type="hidden" name="collection" value="${key}">`,
        "crud",
        record ? "Cập nhật" : "Thêm mới",
      ) +
        (record ? btn("Hủy chỉnh sửa", "cancelEdit") : "") +
        `<div class="spacer"></div>${table([...columns, "Thao tác"], rows)}`,
    ),
  );
}
