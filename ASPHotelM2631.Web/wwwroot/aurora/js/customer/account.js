import { esc } from "../core/store.js";
import { renderTemplate } from "../core/templates.js";

export function account(page, ctx = {}) {
  const section = ["login", "register", "otp"][page] || "login";
  const email = esc(ctx.email || "");
  const content = renderTemplate(`account-${section}`, { email });
  const tabs = page === 2 ? "" : renderTemplate(`account-tabs-${section}`);

  return renderTemplate("account-shell", {
    aside: renderTemplate("account-aside"),
    tabs,
    content,
  });
}
