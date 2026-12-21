import { api } from "../../core/api.js";
import { toast } from "../../core/ui.js";

export async function cancelBooking(id, dependencies) {
  if (!confirm("Hủy booking này?")) return;

  await api(`/api/bookings/${encodeURIComponent(id)}`, {
    method: "DELETE",
    auth: true,
  });

  await dependencies.reload("Đã hủy booking.");
  dependencies.go(4);
}

export async function confirmBooking(id, dependencies) {
  const booking = dependencies.requireBooking();

  await api(`/api/reception/bookings/${booking.apiId}/confirm`, {
    method: "POST",
    auth: true,
    body: { paidAmount: 0 },
  });

  await dependencies.reload("Đã xác nhận booking.");
}

export async function payBooking(id) {
  const result = await api(
    `/api/bookings/${encodeURIComponent(id)}/payments`,
    {
      method: "POST",
      auth: true,
    },
  );

  location.href = result.paymentUrl;
}

export function requestRoomChange(id) {
  const note = prompt("Nhập lý do / yêu cầu đổi phòng của bạn:");

  if (!note || note.trim() === "") return;

  toast(`Đã ghi nhận yêu cầu đổi phòng cho ${id}. Lễ tân sẽ hỗ trợ bạn.`);
}
