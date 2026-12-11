import { field } from "../core/ui.js";

export function account(page, ctx = {}) {
  const aside = `<aside class="auth-aside"><a class="brand" href="customer.html">aurora<span>hotel.</span></a>
    <div class="auth-aside-copy"><span class="auth-aside-eyebrow">Aurora Member Club</span>
    <h2>Chào mừng đến Aurora Hotel</h2><p>Đặt phòng và quản lý kỳ nghỉ của bạn.</p></div></aside>`;
  const tabs =
    page === 2
      ? ""
      : `<div class="auth-tabs"><button type="button" class="${page === 0 ? "active" : ""}" data-click="go" data-id="0">Đăng nhập</button><button type="button" class="${page === 1 ? "active" : ""}" data-click="go" data-id="1">Đăng ký</button></div>`;

  let content = "";
  if (page === 0) {
    content = `<div class="auth-head"><h1>Đăng nhập</h1><p>Nhập email và mật khẩu để truy cập tài khoản của bạn.</p></div>
      <form class="auth-form" data-action="login">
        ${field("email", "Email", "email", ctx.email || "", 'autocomplete="email"')}
        ${field("password", "Mật khẩu", "password", "", 'autocomplete="current-password"')}
        <button class="auth-submit primary">Đăng nhập</button>
      </form>
      <div class="auth-footer-switch">Chưa có tài khoản? <button type="button" class="link-btn" data-click="go" data-id="1">Đăng ký ngay</button></div>`;
  } else if (page === 1) {
    content = `<div class="auth-head"><h1>Tạo tài khoản</h1><p>Đăng ký thành viên để đặt phòng và quản lý kỳ nghỉ.</p></div>
      <form class="auth-form" data-action="register">
        ${field("name", "Họ tên", "text", "", 'autocomplete="name"')}
        ${field("email", "Email", "email", ctx.email || "", 'autocomplete="email"')}
        <div class="auth-row">
          ${field("password", "Mật khẩu", "password", "", 'minlength="8" autocomplete="new-password"')}
          ${field("confirmPassword", "Nhập lại mật khẩu", "password", "", 'minlength="8" autocomplete="new-password"')}
        </div>
        <button class="auth-submit accent">Tạo tài khoản</button>
      </form>
      <div class="auth-footer-switch">Đã có tài khoản? <button type="button" class="link-btn" data-click="go" data-id="0">Đăng nhập</button> · <button type="button" class="link-btn" data-click="go" data-id="2">Nhập mã OTP</button></div>`;
  } else {
    content = `<div class="auth-head"><h1>Xác thực email</h1><p>Nhập email và mã OTP đã gửi tới hộp thư của bạn.</p></div>
      <form class="auth-form" data-action="otp">
        ${field("email", "Email", "email", ctx.email || "", 'autocomplete="email"')}
        <label>Mã OTP<input class="otp-input" name="otp" type="text" inputmode="numeric" pattern="[0-9]{6}" maxlength="6" placeholder="••••••" required></label>
        <div class="auth-meta-row"><span class="muted">Chưa nhận được mã?</span><button type="button" class="link-btn" data-click="resendOtp">Gửi lại mã</button></div>
        <button class="auth-submit primary">Xác thực email</button>
      </form>
      <div class="auth-footer-switch"><button type="button" class="link-btn" data-click="go" data-id="0">← Quay lại đăng nhập</button></div>`;
  }

  return `<div class="auth-page"><div class="auth-shell">${aside}<div class="auth-main">${tabs}${content}</div></div></div>`;
}
