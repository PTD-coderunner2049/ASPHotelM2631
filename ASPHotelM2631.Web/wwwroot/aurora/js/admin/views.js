import { getSession } from "../core/api.js";
import { db, esc, money } from "../core/store.js";
import { panel, table, pill } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { wrap, dashboard, incidentPanel } from "../staff/shared.js";

function issueModal(ctx) {
  if (!ctx.issueRoomId) return "";
  const room = db.rooms.find(
    (item) => String(item.id) === String(ctx.issueRoomId),
  );
  const issue = db.issues.find((item) => String(item.id) === String(ctx.issueEditId));
  return room ? renderTemplate("staff-issue-modal", {
    number: esc(room.number),
    id: esc(room.id),
    formAction: issue ? "update-issue" : "issue",
    description: esc(issue?.description),
    blockingSelected: issue?.blocksRoom ? "selected" : "",
    notBlockingSelected: issue && !issue.blocksRoom ? "selected" : "",
  }) : "";
}

const roleOptions = [
  { value: "LeTan", label: "Lễ tân" },
  { value: "BuongPhong", label: "Buồng phòng" },
  { value: "KeToan", label: "Kế toán" },
  { value: "Manager", label: "Quản lý" },
];

function adminForm(key, record) {
  if (key === "types")
    return renderTemplate("admin-form-types", {
      name: esc(record?.name),
      description: esc(record?.description),
      amenities: esc(record?.amenities),
      capacity: esc(record?.capacity || 2),
      price: esc(record?.price || 0),
      img: esc(record?.img || ""),
    });
  if (key === "rooms")
    return renderTemplate("admin-form-rooms", {
      number: esc(record?.number),
      floor: esc(record?.floor || 1),
      roomTypeOptions: db.types.map((type) =>
        `<option value="${esc(type.id)}" ${String(type.id) === String(record?.roomTypeId) ? "selected" : ""}>${esc(type.name)}</option>`,
      ).join(""),
    });
  if (key === "services")
    return renderTemplate("admin-form-services", {
      name: esc(record?.name),
      description: esc(record?.description),
      price: esc(record?.price || 0),
    });
  return renderTemplate("admin-form-employees", {
    name: esc(record?.name),
    email: esc(record?.email),
    phone: esc(record?.phone),
    emailReadonly: record ? "readonly" : "",
    selectedLeTan: record?.role === "LeTan" ? "selected" : "",
    selectedBuongPhong: record?.role === "BuongPhong" ? "selected" : "",
    selectedKeToan: record?.role === "KeToan" ? "selected" : "",
    selectedManager: record?.role === "Manager" ? "selected" : "",
  });
}

export function admin(page, ctx) {
  if (page === 0) return wrap(dashboard("admin"));
  if (page === 5) return wrap(`${incidentPanel(ctx)}${issueModal(ctx)}`);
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
      renderTemplate("admin-item-actions", {
        id: esc(item.id),
        incidentButton: key === "rooms"
          ? '<button type="button" class="secondary" data-click="openIssueModal" data-id="' + esc(item.id) + '">Báo sự cố</button>'
          : "",
        resetButton: key === "employees"
          ? renderTemplate("admin-reset-button", { id: esc(item.id) })
          : "",
        deleteId: esc(`${key}:${item.id}`),
      }),
    ];
  });

  return renderTemplate("admin-catalog", {
    issued: key === "employees" && ctx.issuedStaff
      ? renderTemplate("admin-issued-staff", {
          email: esc(ctx.issuedStaff.staff.email),
          password: esc(ctx.issuedStaff.temporaryPassword),
        })
      : "",
    title: esc(title.toLowerCase()),
    fields: adminForm(key, record),
    collection: esc(key),
    saveLabel: record ? "Cập nhật" : key === "employees" ? "Cấp tài khoản" : "Thêm mới",
    cancelButton: record ? renderTemplate("admin-cancel-edit") : "",
    table: table([...columns, "Thao tác"], rows),
  }) + issueModal(ctx);
}
