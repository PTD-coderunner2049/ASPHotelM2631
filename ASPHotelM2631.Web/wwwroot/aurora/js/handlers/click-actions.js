import { api, clearSession } from "../core/api.js";
import { db } from "../core/store.js";
import { toast } from "../core/ui.js";

export async function handleClick(
  event,
  { ctx, go, render, reload, role, requireBooking, start },
) {
  const element = event.target.closest("[data-click]");
  if (!element) return;
  const action = element.dataset.click;
  const id = element.dataset.id;
  element.disabled = true;
  try {
    if (action === "go") go(id);
    else if (action === "room") {
      ctx.room = id;
      go(2);
    } else if (action === "booking") {
      ctx.booking = id;
      go(5);
    } else if (action === "staffBooking") {
      ctx.booking = id;
      go(4);
    } else if (action === "logout") {
      try {
        await api("/api/sessions/current", { method: "DELETE", auth: true });
      } finally {
        clearSession();
        location.href = "customer.html";
      }
    } else if (action === "clean" || action === "dirty") {
      await api(`/api/housekeeping/rooms/${id}/status`, {
        method: "PUT",
        body: { status: action === "clean" ? "Available" : "Dirty" },
        auth: true,
      });
      await reload("Đã cập nhật trạng thái phòng.");
    } else if (action === "resolve") {
      const resolution = prompt("Cách xử lý sự cố:");
      if (resolution?.trim()) {
        await api(`/api/staff/incidents/${id}/resolve`, {
          method: "POST",
          body: { resolution },
          auth: true,
        });
        await reload("Đã xử lý sự cố.");
      }
    } else if (action === "edit") {
      ctx.edit = id;
      render();
    } else if (action === "cancelEdit") {
      delete ctx.edit;
      render();
    } else if (action === "delete") {
      const [key, itemId] = id.split(":");
      const route = {
        types: "room-types",
        rooms: "rooms",
        services: "services",
        employees: "staff",
      }[key];
      if (!route) throw new Error("Danh mục không hợp lệ.");
      if (confirm("Xóa dữ liệu này khỏi database?")) {
        await api(`/api/admin/${route}/${encodeURIComponent(itemId)}`, {
          method: "DELETE",
          auth: true,
        });
        await reload("Đã xóa dữ liệu.");
      }
    } else if (action === "cancelBooking") {
      if (confirm("Hủy booking này?")) {
        await api(`/api/bookings/${encodeURIComponent(id)}`, {
          method: "DELETE",
          auth: true,
        });
        await reload("Đã hủy booking.");
        go(4);
      }
    } else if (action === "confirmBooking") {
      const booking = requireBooking();
      await api(`/api/reception/bookings/${booking.apiId}/confirm`, {
        method: "POST",
        body: { paidAmount: 0 },
        auth: true,
      });
      await reload("Đã xác nhận booking.");
    } else if (action === "pay") {
      const link = await api(
        `/api/bookings/${encodeURIComponent(id)}/payments`,
        {
          method: "POST",
          auth: true,
        },
      );
      location.href = link.paymentUrl;
    } else if (action === "resendOtp") {
      const email =
        ctx.email || document.querySelector('[name="email"]')?.value?.trim();
      if (!email) throw new Error("Hãy nhập email trên biểu mẫu xác thực.");
      await api("/api/email-verifications", {
        method: "POST",
        body: { identifier: email },
      });
      ctx.email = email;
      toast("Đã yêu cầu gửi lại mã OTP.");
    } else if (action === "retry") {
      await start();
    }
  } catch (error) {
    toast(error.message);
  } finally {
    element.disabled = false;
  }
}
