import { api } from "../../core/api.js";

async function confirmBooking(booking) {
  await api(`/api/reception/bookings/${booking.apiId}/confirm`, {
    method: "POST",
    auth: true,
    body: { paidAmount: 0 },
  });
}

async function checkInBooking(booking) {
  await api(
    `/api/staff/bookings/${encodeURIComponent(booking.id)}/check-in`,
    {
      method: "POST",
      auth: true,
      body: {
        roomId: booking.roomId ? Number(booking.roomId) : null,
      },
    },
  );
}

async function checkOutBooking(booking) {
  const total = Number(booking.total || 0);
  const paidAmount = Number(booking.paidAmount || 0);
  const collectedAmount = Math.max(0, total - paidAmount);

  await api(
    `/api/staff/bookings/${encodeURIComponent(booking.id)}/check-out`,
    {
      method: "POST",
      auth: true,
      body: {
        collectedAmount,
        method: "Cash",
      },
    },
  );
}

async function cancelBooking(booking) {
  await api(`/api/reception/bookings/${booking.apiId}/cancel`, {
    method: "POST",
    auth: true,
  });
}

export async function changeBookingStatus(values, dependencies) {
  const booking = dependencies.requireBooking();
  const currentStatus = booking.rawStatus;
  const newStatus = values.status;

  if (newStatus === currentStatus) {
    throw new Error("Trạng thái không thay đổi.");
  }

  switch (newStatus) {
    case "Confirmed":
      await confirmBooking(booking);
      break;
    case "CheckedIn":
      await checkInBooking(booking);
      break;
    case "CheckedOut":
      await checkOutBooking(booking);
      break;
    case "Cancelled":
      await cancelBooking(booking);
      break;
    default:
      throw new Error("Trạng thái không hợp lệ.");
  }

  await dependencies.reload("Đã cập nhật trạng thái booking.");
}

export async function moveBooking(values, dependencies) {
  const booking = dependencies.requireBooking();

  await api(
    `/api/staff/bookings/${encodeURIComponent(booking.id)}/change-room`,
    {
      method: "POST",
      auth: true,
      body: { roomId: Number(values.roomId) },
    },
  );

  delete dependencies.ctx.modal;
  delete dependencies.ctx.moveRooms;
  await dependencies.reload("Đã đổi phòng.");
}
