import { field } from "../core/ui.js";

export function account(page, ctx = {}) {
  const aside = `<aside class="auth-aside">
    <div class="auth-aside-copy"><span class="auth-aside-eyebrow">Aurora Member Club</span>
    <h2>Chào mừng đến Aurora Hotel</h2><p>Đặt phòng và quản lý kỳ nghỉ của bạn.</p></div>
    <div class="auth-perks">
      <div class="auth-perk"><span class="auth-perk-dot">✓</span><span>Đặt phòng nhanh chóng, giá minh bạch</span></div>
      <div class="auth-perk"><span class="auth-perk-dot">★</span><span>Theo dõi lịch sử lưu trú &amp; thanh toán</span></div>
      <div class="auth-perk"><span class="auth-perk-dot">♦</span><span>Hỗ trợ lễ tân 24/7 cho mọi yêu cầu</span></div>
    </div>
  </aside>`;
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
        <label>Mã OTP
          <div class="otp-inline-row">
            <input name="otp" type="text" inputmode="numeric" pattern="[0-9]{6}" maxlength="6" placeholder="Mã OTP xác nhận email">
            <button type="button" class="secondary otp-resend-btn" data-click="resendOtp">Gửi lại mã</button>
          </div>
        </label>
        <div class="auth-row">
          ${field("password", "Mật khẩu", "password", "", 'minlength="8" autocomplete="new-password"')}
          ${field("confirmPassword", "Nhập lại mật khẩu", "password", "", 'minlength="8" autocomplete="new-password"')}
        </div>
        <button class="auth-submit accent">Tạo tài khoản</button>
      </form>
      <div class="auth-footer-switch">Đã có tài khoản? <button type="button" class="link-btn" data-click="go" data-id="0">Đăng nhập</button></div>`;
  } else {
    content = `<div class="auth-head"><h1>Xác thực email</h1><p>Nhập email và mã OTP đã gửi tới hộp thư của bạn.</p></div>
      <form class="auth-form" data-action="otp">
        ${field("email", "Email", "email", ctx.email || "", 'autocomplete="email"')}
        <label>Mã OTP
          <div class="otp-inline-row">
            <input name="otp" type="text" inputmode="numeric" pattern="[0-9]{6}" maxlength="6" placeholder="Mã OTP xác nhận email" required>
            <button type="button" class="secondary otp-resend-btn" data-click="resendOtp">Gửi lại mã</button>
          </div>
        </label>
        <button class="auth-submit primary">Xác thực email</button>
      </form>
      <div class="auth-footer-switch"><button type="button" class="link-btn" data-click="go" data-id="0">← Quay lại đăng nhập</button></div>`;
  }

  return `<div class="auth-page"><div class="auth-shell">${aside}<div class="auth-main"><div class="auth-main-body">${tabs}${content}</div><div class="auth-main-foot"><a class="link-btn" href="customer.html">← Quay lại trang chủ Aurora Hotel</a></div></div></div></div>`;
}
