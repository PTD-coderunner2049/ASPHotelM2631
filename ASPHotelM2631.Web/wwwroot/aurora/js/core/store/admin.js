import { api } from "../api.js";
import { db } from "./state.js";
import { labelStatus } from "./formatters.js";

export async function loadAdminData(session) {
  const [adminTypes, adminRooms, services] = await Promise.all([
    api("/api/admin/room-types", { auth: true }),
    api("/api/admin/rooms", { auth: true }),
    api("/api/admin/services", { auth: true }),
  ]);

  db.types = adminTypes.map((item) => ({
    id: item.id,
    name: item.name,
    description: item.description,
    amenities: item.amenities.join(", "),
    img: item.imageUrl,
    capacity: item.maxGuests,
    price: item.basePrice,
    isActive: item.isActive,
  }));

  db.rooms = adminRooms.map((item) => {
    const type = db.types.find((value) => value.id === item.roomTypeId);
    return {
      id: String(item.id),
      number: item.roomNumber,
      floor: item.floor,
      roomTypeId: item.roomTypeId,
      name: item.roomTypeName,
      price: type?.price || 0,
      capacity: type?.capacity || 0,
      img: type?.img,
      status: labelStatus(item.status),
      isActive: item.isActive,
    };
  });

  db.services = services.map((item) => ({
    id: item.serviceId,
    name: item.name,
    description: item.description,
    price: item.unitPrice,
    isActive: item.isActive,
  }));

  db.employees =
    session.user.role === "Admin"
      ? (await api("/api/admin/staff", { auth: true })).map((item) => ({
          id: item.id,
          name: item.fullName,
          email: item.email,
          phone: item.phone,
          role: item.role,
          isActive: item.isActive,
        }))
      : [];
}
