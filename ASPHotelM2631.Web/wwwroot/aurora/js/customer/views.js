import { renderRoomPage } from "./room-pages.js";
import { renderBookingPage } from "./booking-pages.js";

export { account } from "./account.js";

export function customer(page, ctx) {
  return renderRoomPage(page, ctx) ?? renderBookingPage(page, ctx);
}
