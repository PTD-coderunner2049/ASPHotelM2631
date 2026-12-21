import { api } from "../../core/api.js";
import { toast } from "../../core/ui.js";
import { ensureValidDates } from "./validation.js";

export async function createWalkIn(values, dependencies) {
  ensureValidDates(values);

  const guest = await api("/api/reception/guests", {
    method: "POST",
    auth: true,
    body: {
      fullName: values.guestName,
      phone: values.guestPhone,
      email: "",
    },
  });

  const booking = await api("/api/reception/bookings", {
    method: "POST",
    auth: true,
    body: {
      guestId: guest.id,
      roomId: Number(values.roomId),
      checkIn: values.start,
      checkOut: values.end,
      channel: "WalkIn",
    },
  });

  await dependencies.reload();
  dependencies.ctx.booking = booking.code;
  dependencies.ctx.modal = "detail";
  dependencies.go(2);
  toast("Đã tạo booking tại quầy.");
}

export async function updateRoomStatus(values, dependencies) {
  await api(`/api/admin/rooms/${encodeURIComponent(values.roomId)}/status`, {
    method: "PATCH",
    auth: true,
    body: { status: values.status },
  });
  await dependencies.reload("Đã cập nhật trạng thái phòng.");
}
