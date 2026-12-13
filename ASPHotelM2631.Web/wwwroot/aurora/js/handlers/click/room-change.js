import { api } from "../../core/api.js";
import { db } from "../../core/store.js";

export async function showRoomChoices(id, dependencies) {
  const booking = db.bookings.find((item) => item.id === id);
  if (!booking) throw new Error("Không tìm thấy booking.");

  const query = new URLSearchParams({
    checkIn: booking.start,
    checkOut: booking.end,
  });
  const availableRooms = await api(
    `/api/reception/rooms/availability?${query}`,
    { auth: true },
  );

  dependencies.ctx.booking = id;
  dependencies.ctx.moveRooms = availableRooms
    .filter((room) => String(room.id) !== String(booking.roomId))
    .map((room) => ({
      value: room.id,
      label: `${room.number} · ${room.roomType}`,
    }));
  dependencies.ctx.modal = "move";
  dependencies.render();
}
