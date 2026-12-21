import { api } from "../api.js";
import { db } from "./state.js";
import { loadCustomerData } from "./customer.js";
import { loadStaffData } from "./staff.js";

export async function refresh(role) {
  const types = await api("/api/room-types");
  db.types = types.map((item) => ({
    id: item.id,
    name: item.name,
    description: item.description,
    amenities: item.amenities,
    img: item.imageUrl,
    capacity: item.maxGuests,
    price: item.pricePerNight,
    isActive: item.isActive,
  }));

  if (role === "customer" || role === "account") {
    await loadCustomerData();
    return;
  }

  await loadStaffData(role);
}
