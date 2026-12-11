import { api, clearSession } from "../../core/api.js";
import { toast } from "../../core/ui.js";

export async function logout() {
  try {
    await api("/api/sessions/current", {
      method: "DELETE",
      auth: true,
    });
  } finally {
    clearSession();
    location.href = "customer.html";
  }
}

export async function resendOtp(id, dependencies) {
  let email = dependencies.ctx.email;

  if (!email) {
    const emailInput = document.querySelector('[name="email"]');
    if (emailInput) email = emailInput.value.trim();
  }

  if (!email) {
    throw new Error("Hãy nhập email trên biểu mẫu xác thực.");
  }

  await api("/api/email-verifications", {
    method: "POST",
    body: { identifier: email },
  });

  dependencies.ctx.email = email;
  toast("Đã yêu cầu gửi lại mã OTP.");
}
