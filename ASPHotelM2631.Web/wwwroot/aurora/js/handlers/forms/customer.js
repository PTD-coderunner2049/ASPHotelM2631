import { api } from "../../core/api.js";
import { db } from "../../core/store.js";
import { toast } from "../../core/ui.js";
import { ensureValidDates } from "./validation.js";

export async function searchRooms(values, dependencies) {
  ensureValidDates(values);
  Object.assign(dependencies.ctx, values);
  await dependencies.filterRooms();
}

export async function filterRooms(values, dependencies) {
  Object.assign(dependencies.ctx, values);
  await dependencies.filterRooms();
}

export async function bookRoom(values, dependencies) {
  const room = db.rooms.find(
    (item) => item.id === dependencies.ctx.room,
  );
  if (!room) throw new Error("Vui lòng chọn phòng.");

  const booking = await api("/api/bookings", {
    method: "POST",
    auth: true,
    body: {
      roomTypeId: room.roomTypeId,
      checkIn: values.start,
      checkOut: values.end,
      // input[type=time] trả HH:mm; API TimeOnly nhận HH:mm:ss.
      checkInTime: `${values.checkInTime}:00`,
      checkOutTime: `${values.checkOutTime}:00`,
      guests: Number(values.guests),
    },
  });

  await dependencies.reload();
  dependencies.ctx.booking = booking.code;
  dependencies.go(5);
  toast("Đã tạo booking trong database.");
}
