import { api, clearSession, getSession } from "./core/api.js";

const session = getSession();
if (!session) location.replace("account.html#0");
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
    const user = await api("/api/account/me", { auth: true });
    document.getElementById("profile-info").textContent = `${user.fullName} · ${user.email || "Chưa có email"}`;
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
    switch (form.dataset.action) {
      case "passwordCode":
        await api("/api/account/password/code", { method: "POST", auth: true,
          body: { currentPassword: values.currentPassword } });
        notice("Đã gửi mã OTP tới email đang lưu.");
        break;
      case "passwordChange":
        if (values.newPassword !== values.confirmPassword) throw new Error("Hai mật khẩu không khớp.");
        await api("/api/account/password", { method: "PUT", auth: true,
          body: { currentPassword: values.currentPassword, newPassword: values.newPassword, code: values.code } });
        // Đổi mật khẩu cập nhật security stamp, nên cần đăng nhập lại.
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
