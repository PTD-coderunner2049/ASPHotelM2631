import { esc } from "../core/store.js";
import { renderTemplate } from "../core/templates.js";

export function account(page, ctx = {}) {
  const section = ["login", "register", "otp", "forgot"][page] || "login";
  const email = esc(ctx.email || "");
  return renderTemplate(`account-${section}`, { email });
}
