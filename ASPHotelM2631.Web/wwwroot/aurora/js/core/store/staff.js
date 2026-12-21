import { api, getSession } from "../api.js";
import { db } from "./state.js";
import { boardRoom, staffBooking } from "./mappers.js";
import { loadAdminData } from "./admin.js";

export async function loadStaffData(role) {
  const session = getSession();
  if (!session) throw new Error("Vui lòng đăng nhập để xem dữ liệu nhân viên.");

  const board = await api("/api/staff/rooms/board", { auth: true });
  db.rooms = board.map(boardRoom);
  db.issues = (
    await api("/api/staff/incidents?openOnly=false", { auth: true })
  ).map((item) => ({
    id: String(item.id),
    room: item.roomNumber,
    roomId: item.roomId,
    category: item.category,
    description: item.description,
    blocksRoom: item.blocksRoom,
    createdAt: item.createdAt,
    resolvedAt: item.resolvedAt,
    resolution: item.resolution,
    status: item.resolvedAt ? "Hoàn tất" : "Mở",
  }));
  if (role === "housekeeping") return;

  db.bookings = (await api("/api/staff/bookings", { auth: true })).map(
    staffBooking,
  );
  if (role === "reception") {
    const counterBookings = await api("/api/reception/bookings?pageSize=100", {
      auth: true,
    });
    const counterIds = new Map(
      counterBookings.items.map((item) => [item.code, item.id]),
    );
    for (const booking of db.bookings)
      booking.apiId = counterIds.get(booking.id);

    db.guests = (
      await api("/api/reception/guests?pageSize=50", { auth: true })
    ).items.map((item) => ({
      id: String(item.id),
      name: item.fullName,
      phone: item.phone,
      email: item.email,
    }));
    return;
  }

  await loadAdminData(session);
}
