import { api, clearSession, getSession } from "./core/api.js";

const session = getSession();
if (!session) location.replace("account.html#0");
const message = document.getElementById("message");
const back = document.getElementById("back");
const passwordForm = document.getElementById("password-change-form");
const sendOtpButton = document.getElementById("send-password-otp");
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

// Cùng một ô mật khẩu hiện tại được dùng khi xin OTP và khi xác nhận đổi mật khẩu.
sendOtpButton.addEventListener("click", async () => {
  const currentPassword = passwordForm.elements.currentPassword.value;
  if (!currentPassword) {
    notice("Vui lòng nhập mật khẩu hiện tại trước khi gửi mã OTP.", true);
    passwordForm.elements.currentPassword.focus();
    return;
  }
  sendOtpButton.disabled = true;
  try {
    await api("/api/account/password/code", { method: "POST", auth: true,
      body: { currentPassword } });
    notice("Đã gửi mã OTP tới email đang lưu. Mã có hiệu lực 5 phút.");
  } catch (error) {
    notice(error.message, true);
  } finally {
    sendOtpButton.disabled = false;
  }
});

passwordForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  const values = Object.fromEntries(new FormData(passwordForm));
  if (values.newPassword !== values.confirmPassword) {
    notice("Mật khẩu mới và ô nhập lại không khớp.", true);
    return;
  }
  if (values.newPassword.length < 8 || !/\p{L}/u.test(values.newPassword)
      || !/\p{Nd}/u.test(values.newPassword)) {
    notice("Mật khẩu mới cần ít nhất 8 ký tự, gồm chữ và số.", true);
    return;
  }
  if (values.newPassword === values.currentPassword) {
    notice("Mật khẩu mới phải khác mật khẩu hiện tại.", true);
    return;
  }
  const submitButton = passwordForm.querySelector('button[type="submit"]');
  submitButton.disabled = true;
  try {
    await api("/api/account/password", { method: "PUT", auth: true,
      body: { currentPassword: values.currentPassword, newPassword: values.newPassword, code: values.code } });
    // Identity đổi security stamp; các JWT cũ bị từ chối ở lần gọi API tiếp theo.
    clearSession();
    passwordForm.hidden = true;
    document.getElementById("login-again").hidden = false;
    notice("Đổi mật khẩu thành công. Các phiên đăng nhập cũ đã hết hiệu lực. Vui lòng đăng nhập lại.");
  } catch (error) {
    notice(error.message, true);
  } finally {
    submitButton.disabled = false;
  }
});
