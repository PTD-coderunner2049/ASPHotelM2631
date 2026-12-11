import { api, setSession } from "../core/api.js";
import { db } from "../core/store.js";
import { toast } from "../core/ui.js";

export async function handleSubmit(
  event,
  { ctx, go, reload, requireBooking, saveAdmin, filterRooms, roleRoutes },
) {
  const form = event.target.closest("form[data-action]");
  if (!form) return;
  event.preventDefault();
  const values = Object.fromEntries(new FormData(form));
  const action = form.dataset.action;
  const submit = form.querySelector(
    'button[type="submit"], button:not([type])',
  );
  if (submit) submit.disabled = true;
  try {
    if (action === "search" || action === "filter") {
      if (action === "search" && values.end <= values.start) {
        throw new Error("Ngày trả phải sau ngày nhận.");
      }
      Object.assign(ctx, values);
      await filterRooms();
    } else if (action === "book") {
      const room = db.rooms.find((item) => item.id === ctx.room);
      if (!room) throw new Error("Vui lòng chọn phòng.");
      const result = await api("/api/bookings", {
        method: "POST",
        auth: true,
        body: {
          roomTypeId: room.roomTypeId,
          checkIn: values.start,
          checkOut: values.end,
          guests: Number(values.guests),
        },
      });
      await reload();
      ctx.booking = result.code;
      go(5);
      toast("Đã tạo booking trong database.");
    } else if (action === "walkin") {
      const result = await api("/api/reception/bookings", {
        method: "POST",
        auth: true,
        body: {
          guestId: Number(values.guestId),
          roomId: Number(values.roomId),
          checkIn: values.start,
          checkOut: values.end,
          guestCount: Number(values.guestCount),
          channel: "WalkIn",
        },
      });
      await reload();
      ctx.booking = result.code;
      go(4);
      toast("Đã tạo booking tại quầy.");
    } else if (action === "login") {
      const result = await api("/api/sessions", {
        method: "POST",
        body: { identifier: values.email, password: values.password },
      });
      setSession({
        token: result.token,
        expiresAt: result.expiresAt,
        user: result.user,
      });
      location.href = `${roleRoutes[result.user.role] || "customer"}.html`;
    } else if (action === "register") {
      if (values.password !== values.confirmPassword) {
        throw new Error("Hai mật khẩu không khớp.");
      }
      await api("/api/users", {
        method: "POST",
        body: {
          fullName: values.name,
          identifier: values.email,
          password: values.password,
        },
      });
      ctx.email = values.email;
      go(2);
      toast("Đã gửi mã OTP tới email đăng ký.");
    } else if (action === "otp") {
      await api("/api/email-verifications/confirm", {
        method: "POST",
        body: { identifier: values.email, code: values.otp },
      });
      go(0);
      toast("Xác thực thành công. Hãy đăng nhập.");
    } else if (action === "guest") {
      await api("/api/reception/guests", {
        method: "POST",
        auth: true,
        body: {
          fullName: values.name,
          phone: values.phone,
          email: values.email,
        },
      });
      await reload("Đã thêm khách vào database.");
    } else if (["checkin", "checkout", "extend", "move"].includes(action)) {
      const booking = requireBooking();
      const suffix = {
        checkin: "check-in",
        checkout: "check-out",
        extend: "extend",
        move: "change-room",
      }[action];
      const body =
        action === "checkin"
          ? { roomId: values.roomId ? Number(values.roomId) : null }
          : action === "checkout"
            ? {
                collectedAmount: Number(values.collectedAmount),
                method: values.method,
              }
            : action === "extend"
              ? { newCheckOut: values.newCheckOut }
              : { roomId: Number(values.roomId) };
      await api(
        `/api/staff/bookings/${encodeURIComponent(booking.id)}/${suffix}`,
        {
          method: "POST",
          body,
          auth: true,
        },
      );
      await reload("Đã cập nhật booking.");
      go(4);
    } else if (action === "issue") {
      await api(`/api/staff/rooms/${values.roomId}/incidents`, {
        method: "POST",
        auth: true,
        body: {
          description: values.description,
          blocksRoom: values.blocksRoom === "true",
        },
      });
      await reload("Đã ghi nhận sự cố.");
      go(4);
    } else if (action === "crud") {
      await saveAdmin(values, { ctx, reload });
    }
  } catch (error) {
    toast(error.message);
  } finally {
    if (submit) submit.disabled = false;
  }
}
