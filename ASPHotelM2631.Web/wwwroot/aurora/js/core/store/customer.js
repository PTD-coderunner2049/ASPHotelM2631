import { api, getSession } from "../api.js";
import { db } from "./state.js";
import { customerBooking } from "./mappers.js";
import { searchRooms } from "./rooms.js";

export async function loadCustomerData() {
  await searchRooms();
  db.services = (await api("/api/services")).map((item) => ({
    id: item.serviceId,
    name: item.name,
    price: item.unitPrice,
  }));

  const bookings =
    getSession()?.user?.role === "KhachHang"
      ? await api("/api/bookings?pageSize=50", { auth: true })
      : [];
  db.bookings = (Array.isArray(bookings) ? bookings : bookings.items).map(
    customerBooking,
  );
}
