import { api, clearSession, getSession, setSession } from "./core/api.js";

const session = getSession();
if (!session) location.replace("account.html#0");
let currentEmail = "";

const message = document.getElementById("message");
const back = document.getElementById("back");
const routes = {
  KhachHang: "customer", LeTan: "reception", BuongPhong: "housekeeping",
  KeToan: "accounting", Manager: "admin", Admin: "admin",
};
back.href = `${routes[session?.user?.role] || "customer"}.html`;

function notice(text, error = false) {
  message.textContent = text;
  message.dataset.error = error ? "true" : "false";
}

if (session) {
  try {
    // Role lấy lại từ API, nên việc ẩn form khách ở FE chỉ hỗ trợ giao diện;
    // quyền thật vẫn được [Authorize] kiểm tra ở từng endpoint.
    const user = await api("/api/account/me", { auth: true });
    currentEmail = user.email || "";
    document.getElementById("profile-info").textContent = `${user.fullName} · ${user.email || "Chưa có email"}`;
    const customer = user.roles.includes("KhachHang");
    document.getElementById("customer-only").hidden = !customer;
    if (customer) document.querySelector('[data-action="name"] [name="fullName"]').value = user.fullName;
  } catch (error) {
    notice(error.message, true);
  }
}

document.addEventListener("submit", async (event) => {
  const form = event.target.closest("form[data-action]");
  if (!form) return;
  event.preventDefault();
  const values = Object.fromEntries(new FormData(form));
  const button = form.querySelector("button");
  button.disabled = true;
  try {
    let result;
    switch (form.dataset.action) {
      case "name":
        result = await api("/api/account/name", { method: "PUT", auth: true,
          body: { fullName: values.fullName } });
        setSession({ ...getSession(), user: { ...getSession().user, fullName: result.fullName } });
        document.getElementById("profile-info").textContent = `${result.fullName} · ${currentEmail || "Chưa có email"}`;
        notice("Đã cập nhật tên.");
        break;
      case "emailCode":
        await api("/api/account/email/code", { method: "POST", auth: true,
          body: { newEmail: values.newEmail, currentPassword: values.currentPassword } });
        document.querySelector('[data-action="emailChange"] [name="newEmail"]').value = values.newEmail;
        notice("Đã gửi mã OTP tới email mới.");
        break;
      case "emailChange":
        await api("/api/account/email", { method: "PUT", auth: true, body: values });
        // Đổi email/password làm security stamp thay đổi; token hiện tại hết hiệu lực.
        clearSession();
        location.replace("account.html#0");
        break;
      case "passwordCode":
        await api("/api/account/password/code", { method: "POST", auth: true,
          body: { currentPassword: values.currentPassword } });
        notice("Đã gửi mã OTP tới email đang lưu.");
        break;
      case "passwordChange":
        if (values.newPassword !== values.confirmPassword) throw new Error("Hai mật khẩu không khớp.");
        await api("/api/account/password", { method: "PUT", auth: true,
          body: { currentPassword: values.currentPassword, newPassword: values.newPassword, code: values.code } });
        clearSession();
        location.replace("account.html#0");
        break;
    }
  } catch (error) {
    notice(error.message, true);
  } finally {
    button.disabled = false;
  }
});
