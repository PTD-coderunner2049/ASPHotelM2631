export const money = (value) =>
  `${Number(value || 0).toLocaleString("vi-VN")} ₫`;

export const esc = (value) =>
  String(value ?? "").replace(
    /[&<>"']/g,
    (char) =>
      ({
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;",
      })[char],
  );

export function date(offset = 0) {
  const value = new Date();
  value.setDate(value.getDate() + offset);
  return [
    value.getFullYear(),
    String(value.getMonth() + 1).padStart(2, "0"),
    String(value.getDate()).padStart(2, "0"),
  ].join("-");
}

const labels = {
  Available: "Sạch",
  Dirty: "Cần dọn",
  Cleaning: "Đang dọn",
  Maintenance: "Sự cố",
  Occupied: "Đang ở",
  Held: "Đang giữ",
  Pending: "Chờ xác nhận",
  Confirmed: "Đã xác nhận",
  CheckedIn: "Đang lưu trú",
  CheckedOut: "Hoàn tất",
  Cancelled: "Đã hủy",
};

export const labelStatus = (status) => labels[status] || status || "—";
