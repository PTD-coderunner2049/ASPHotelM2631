import { getSession } from "../core/api.js";
import { db, esc, money } from "../core/store.js";
import { panel, table, pill, btn } from "../core/ui.js";
import { renderTemplate } from "../core/templates.js";
import { wrap, dashboard, incidentPanel } from "../staff/shared.js";
import { bookingDetailView } from "../staff/reception.js";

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

function adminForm(key, record, roomFormActive = false) {
  if (key === "types")
    return renderTemplate("admin-form-types", {
      name: esc(record?.name),
      description: esc(record?.description),
      amenities: esc(record?.amenities),
      price: esc(record?.price || 0),
      img: esc(record?.img || ""),
      formDisabled: roomFormActive ? "" : "disabled",
    });
  if (key === "rooms")
    return renderTemplate("admin-form-rooms", {
      number: esc(record?.number),
      floor: esc(record?.floor || 1),
      roomTypeOptions: db.types.map((type) =>
        `<option value="${esc(type.id)}" ${String(type.id) === String(record?.roomTypeId) ? "selected" : ""}>${esc(type.name)}</option>`,
      ).join(""),
      capacity: esc(record?.capacity || 1),
      statusOptions: [
        ["Available", "Sạch"], ["Dirty", "Cần dọn"], ["Cleaning", "Đang dọn"],
        ["Occupied", "Đang ở"], ["Maintenance", "Bảo dưỡng"],
      ].map(([value, label]) => `<option value="${value}" ${record?.rawStatus === value ? "selected" : ""}>${label}</option>`).join(""),
      formDisabled: roomFormActive ? "" : "disabled",
      numberState: record ? "readonly" : roomFormActive ? "" : "disabled",
    });
  if (key === "services")
    return renderTemplate("admin-form-services", {
      name: esc(record?.name),
      description: esc(record?.description),
      price: esc(record?.price || 0),
    });
  if (key === "users") return renderTemplate("admin-form-users", {
    name: esc(record?.name), email: esc(record?.email), phone: esc(record?.phone),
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
  if (page === 5 && ctx.userActivityId) {
    const user = db.users.find((item) => String(item.id) === String(ctx.userActivityId));
    if (!user) return wrap(panel("Không tìm thấy người dùng", btn("Quay lại", "closeUserActivity", "", "secondary")));
    const userInfo = `<div class="booking-meta"><strong>${esc(user.name)}</strong><span>${esc(user.email)}</span><span>${esc(user.phone || "Chưa cập nhật số điện thoại")}</span><span>${user.isActive ? "Hoạt động" : "Đã khóa"}</span></div>`;
    const activityRows = (ctx.activityLogs || []).map((log) => [
      esc(new Date(log.createdAtUtc).toLocaleString("vi-VN")), esc(log.activityType), esc(log.actionName),
      esc(log.httpMethod), esc(log.requestPath), esc(log.statusCode), esc(log.ipAddress), `${esc(log.durationMs)} ms`,
    ]);
    const activityTable = table(["Thời gian", "Loại", "Hành động", "HTTP method", "Request path", "Status code", "IP address", "Duration"], activityRows);
    return `<div class="container"><section class="panel"><h2>Hoạt động người dùng</h2>${userInfo}<div class="actions">${btn("Làm mới", "refreshUserActivity", "", "primary")}${btn("Quay lại danh sách người dùng", "closeUserActivity", "", "primary")}</div><div class="spacer"></div>${activityTable}</section></div>`;
  }
  if (page === 0) {
    const booking = db.bookings.find((item) => item.id === ctx.booking);
    if (ctx.modal === "detail" && booking) return wrap(bookingDetailView(booking, ctx));
    return wrap(dashboard("admin"));
  }
  if (page === 6) return wrap(`${incidentPanel(ctx)}${issueModal(ctx)}`);
  if (page === 4 && getSession()?.user?.role !== "Admin") {
    return wrap(
      panel("Không có quyền", "Chỉ quản trị viên được quản lý nhân viên."),
    );
  }

  const key = ["", "types", "rooms", "services", "employees", "users"][page];
  ctx.adminCollection = key;
  const title = ["", "Loại phòng", "Phòng", "Dịch vụ", "Nhân viên", "Người dùng"][page];
  const record = db[key].find((item) => String(item.id) === String(ctx.edit));
  const columns =
    key === "rooms"
      ? ["Số phòng", "Loại", "Tầng", "Trạng thái"]
      : key === "employees"
        ? ["Mã", "Họ tên", "Email", "Vai trò"]
        : key === "users"
          ? ["Mã", "Họ tên", "Email", "Trạng thái"]
        : ["Mã", "Tên", "Giá", "Trạng thái"];
  const rows = db[key].map((item) => {
    const openIncidents = key === "rooms"
      ? db.issues.filter((issue) => String(issue.roomId) === String(item.id) && issue.status === "Mở")
      : [];
    const hasBlockingIncident = openIncidents.some((issue) => issue.blocksRoom);
    const displayStatus = key === "rooms"
      ? !item.isActive
        ? "Tạm thời khóa"
        : hasBlockingIncident
          ? "Bảo dưỡng"
          : openIncidents.length
            ? "Sự cố"
            : item.status
      : item.status;
    const values =
      key === "rooms"
        ? [esc(item.number), esc(item.name), esc(item.floor), pill(displayStatus)]
        : key === "employees"
          ? [
              esc(item.id),
              esc(item.name),
              esc(item.email),
              esc(roleOptions.find((role) => role.value === item.role)?.label || item.role),
            ]
          : key === "users"
            ? [esc(item.id), esc(item.name), esc(item.email), item.isActive ? "Hoạt động" : "Đã khóa"]
          : [
              esc(item.id),
              esc(item.name),
              money(item.price),
              item.isActive ? "Hoạt động" : "Đã khóa",
            ];
    const cells = [
      ...values,
      renderTemplate("admin-item-actions", {
        id: esc(item.id),
        incidentButton: key === "rooms"
          ? '<button type="button" class="secondary" data-click="openIssueModal" data-id="' + esc(item.id) + '">Báo sự cố</button>'
          : "",
        resetButton: ["employees", "users"].includes(key)
          ? renderTemplate("admin-reset-button", { id: esc(item.id) })
          : "",
        deleteId: esc(`${key}:${item.id}`),
        deleteButton: ["users", "employees"].includes(key) ? "" : `<button type="button" class="danger" data-click="delete" data-id="${esc(`${key}:${item.id}`)}">Xóa</button>`,
        deactivateButton: key === "users"
          ? item.isActive
            ? `<button type="button" class="secondary" data-click="deactivateUser" data-id="${esc(item.id)}">Tạm khóa tài khoản</button>`
            : `<button type="button" class="secondary" data-click="reactivateUser" data-id="${esc(item.id)}">Kích hoạt lại tài khoản</button>`
          : key === "rooms"
          ? item.isActive
            ? '<button type="button" class="secondary" data-click="deactivateRoom" data-id="' + esc(item.id) + '">Tạm thời vô hiệu hóa</button>'
            : '<button type="button" class="secondary" data-click="reactivateRoom" data-id="' + esc(item.id) + '">Kích hoạt lại phòng</button>'
          : "",
        activityButton: key === "users"
          ? `<button type="button" class="secondary" data-click="showUserActivity" data-id="${esc(item.id)}">Xem hoạt động</button>`
          : "",
      }),
    ];
    return key === "rooms" && (hasBlockingIncident || item.isActive === false)
      ? { cells, className: "room-row-alert" }
      : cells;
  });

  const formActive = key !== "rooms" && key !== "types"
    ? true : Boolean(ctx.edit || ctx.roomCreateConfirmed || ctx.typeCreateConfirmed);
  const saveButton = (key === "rooms" || key === "types") && !ctx.edit && !formActive
    ? '<button type="button" data-click="openAdminCreateWarning" data-id="' + esc(key) + '">Thêm mới</button>'
    : `<button>${esc(record ? "Cập nhật" : key === "employees" ? "Cấp tài khoản" : "Thêm mới")}</button>`;
  const catalog = renderTemplate("admin-catalog", {
    issued: key === "employees" && ctx.issuedStaff
      ? renderTemplate("admin-issued-staff", {
          email: esc(ctx.issuedStaff.staff.email),
          password: esc(ctx.issuedStaff.temporaryPassword),
        })
      : "",
    title: esc(title.toLowerCase()),
    fields: adminForm(key, record, formActive),
    collection: esc(key),
    saveButton,
    cancelButton: record ? renderTemplate("admin-cancel-edit") : "",
    table: table([...columns, "Thao tác"], rows),
  });
  return catalog
    + issueModal(ctx)
    + (ctx.adminWarning
      ? renderTemplate("admin-action-warning", {
          title: ctx.adminWarningAction === "delete" ? "Xác nhận xóa dữ liệu" : "Xác nhận đăng ký mới",
          message: ctx.adminWarningAction === "delete"
            ? "Không nên xóa hồ sơ phòng hoặc loại phòng vì có thể làm mất lịch sử vận hành. Hãy cân nhắc vô hiệu hóa hoặc lập sự cố thay thế. Nếu vẫn cần xóa, bạn phải xác nhận trách nhiệm bằng mật khẩu Admin."
            : ctx.adminWarningCollection === "rooms"
              ? "Khách sạn chỉ hỗ trợ tối đa 9 tầng. Chỉ tạo hồ sơ phòng khi số phòng và thông tin đã khớp với cơ sở vật chất thực tế. Bạn chịu trách nhiệm về đăng ký này."
              : "Chỉ tạo loại phòng khi thông tin đã được phê duyệt và phù hợp với cơ cấu kinh doanh thực tế của khách sạn. Bạn chịu trách nhiệm về đăng ký này.",
        })
      : "");
}
