import { getSession } from "../core/api.js";
import { db, esc, money } from "../core/store.js";
import { field, select, panel, form, table, pill, btn } from "../core/ui.js";
import { wrap, dashboard, incidentPanel } from "../staff/shared.js";

const roleOptions = [
  { value: "LeTan", label: "Lễ tân" },
  { value: "BuongPhong", label: "Buồng phòng" },
  { value: "KeToan", label: "Kế toán" },
  { value: "Manager", label: "Quản lý" },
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
    field("email", "Email", "email", record?.email, record ? "readonly" : "") +
    field("phone", "Số điện thoại", "tel", record?.phone, "", false) +
    select("role", "Vai trò", roleOptions, record?.role)
  );
}

export function admin(page, ctx) {
  if (page === 0) return wrap(dashboard("admin"));
  if (page === 5) return wrap(incidentPanel());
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
          ? [
              esc(item.id),
              esc(item.name),
              esc(item.email),
              esc(roleOptions.find((role) => role.value === item.role)?.label || item.role),
            ]
          : [
              esc(item.id),
              esc(item.name),
              money(item.price),
              item.isActive ? "Hoạt động" : "Đã khóa",
            ];
    return [
      ...values,
      `<div class="actions">${btn("Sửa", "edit", item.id)}
      ${key === "employees" ? btn("Đặt lại mật khẩu", "resetStaffPassword", item.id) : ""}
      ${btn("Xóa", "delete", `${key}:${item.id}`, "danger")}</div>`,
    ];
  });

  return wrap(
    (key === "employees" && ctx.issuedStaff
      ? panel(
          "Tài khoản vừa cấp",
          `<p>Email: <strong>${esc(ctx.issuedStaff.staff.email)}</strong></p>
          <p>Mật khẩu tạm: <code class="issued-password">${esc(ctx.issuedStaff.temporaryPassword)}</code></p>
          <p class="muted">Hãy lưu mật khẩu để bàn giao cho nhân viên. Mật khẩu chỉ hiển thị lần này.</p>
          ${btn("Đóng thông tin", "dismissStaffPassword")}`,
        )
      : "") +
    panel(
      `Quản lý ${title.toLowerCase()}`,
      form(
        adminForm(key, record) +
          `<input type="hidden" name="collection" value="${key}">`,
        "crud",
        record ? "Cập nhật" : key === "employees" ? "Cấp tài khoản" : "Thêm mới",
      ) +
        (record ? btn("Hủy chỉnh sửa", "cancelEdit") : "") +
        `<div class="spacer"></div>${table([...columns, "Thao tác"], rows)}`,
    ),
  );
}
