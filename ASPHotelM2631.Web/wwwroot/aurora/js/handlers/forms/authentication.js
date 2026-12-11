import { api, setSession } from "../../core/api.js";
import { toast } from "../../core/ui.js";

export async function login(values, dependencies) {
  const result = await api("/api/sessions", {
    method: "POST",
    body: {
      identifier: values.email,
      password: values.password,
    },
  });

  setSession({
    token: result.token,
    expiresAt: result.expiresAt,
    user: result.user,
  });

  const page = dependencies.roleRoutes[result.user.role] || "customer";
  location.href = `${page}.html`;
}

export async function register(values, dependencies) {
  if (values.password !== values.confirmPassword) {
    throw new Error("Hai mật khẩu không khớp.");
  }

  if (values.otp && values.otp.trim() !== "") {
    await verifyOtp(values.email, values.otp.trim(), dependencies);
    return;
  }

  await api("/api/users", {
    method: "POST",
    body: {
      fullName: values.name,
      identifier: values.email,
      password: values.password,
    },
  });

  dependencies.ctx.email = values.email;
  toast("Đã gửi mã OTP tới email đăng ký. Nhập mã OTP bên dưới để xác thực.");
}

async function verifyOtp(email, otp, dependencies) {
  await api("/api/email-verifications/confirm", {
    method: "POST",
    body: {
      identifier: email,
      code: otp,
    },
  });

  dependencies.go(0);
  toast("Xác thực thành công. Hãy đăng nhập.");
}

export function submitOtp(values, dependencies) {
  return verifyOtp(values.email, values.otp, dependencies);
}
