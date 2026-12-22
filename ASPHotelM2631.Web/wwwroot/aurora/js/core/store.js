import { api, getSession, query } from "./api.js";

export const db = {
  rooms: [],
  types: [],
  services: [],
  employees: [],
  users: [],
  bookings: [],
  guests: [],
  issues: [],
};

export const money = (value) =>
  `${Number(value || 0).toLocaleString("vi-VN")} ₫`;
export const esc = (value) =>
  String(value ?? "").replace(
    /[&<>"']/g,
    (char) =>
      ({
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;",
      })[char],
  );

export function date(offset = 0) {
  const value = new Date();
  value.setDate(value.getDate() + offset);
  return [
    value.getFullYear(),
    String(value.getMonth() + 1).padStart(2, "0"),
    String(value.getDate()).padStart(2, "0"),
  ].join("-");
}

const labels = {
  Available: "Sạch",
  Dirty: "Cần dọn",
  Cleaning: "Đang dọn",
  Maintenance: "Sự cố",
  Occupied: "Đang ở",
  Held: "Đang giữ",
  Pending: "Chờ xác nhận",
  Confirmed: "Đã xác nhận",
  CheckedIn: "Đang lưu trú",
  CheckedOut: "Hoàn tất",
  Cancelled: "Đã hủy",
};
export const labelStatus = (status) => labels[status] || status || "—";

function publicRoom(item) {
  return {
    id: String(item.id),
    number: item.number,
    floor: item.floor,
    roomTypeId: item.roomType.id,
    name: item.roomType.name,
    price: item.roomType.pricePerNight,
    capacity: item.maxGuests,
    img: item.roomType.imageUrl,
    status: "Sạch",
    totalPrice: item.totalPrice,
  };
}

function boardRoom(item) {
  const type = db.types.find((value) => value.name === item.roomTypeName);
  return {
    id: String(item.roomId),
    number: item.roomNumber,
    floor: item.floor,
    roomTypeId: type?.id,
    name: item.roomTypeName,
    price: type?.price || 0,
    capacity: item.maxGuests || 0,
    img: type?.img,
    status: labelStatus(item.status),
    rawStatus: item.status,
  };
}

function customerBooking(item) {
  return {
    id: item.code,
    guest: getSession()?.user?.fullName || "Tôi",
    room: item.roomTypeName,
    roomTypeId: item.roomTypeId,
    start: item.checkIn,
    end: item.checkOut,
    guests: item.guests,
    total: item.totalAmount,
    status: labelStatus(item.status),
    rawStatus: item.status,
  };
}

function staffBooking(item) {
  return {
    id: item.code,
    apiId: item.id,
    guestId: item.guestId,
    guest: item.guestName,
    roomId: item.roomId,
    room: item.roomNumber || item.roomTypeName || "Chưa gán",
    roomTypeId: item.roomTypeId,
    start: item.checkIn,
    end: item.checkOut,
    guests: item.guestCount,
    total: item.total ?? item.totalAmount,
    paidAmount: item.paidAmount,
    status: labelStatus(item.status),
    rawStatus: item.status,
  };
}

export async function searchRooms(filters = {}) {
  const result = await api(`/api/rooms${query({ ...filters, pageSize: 50 })}`);
  db.rooms = result.items.map(publicRoom);
  return db.rooms;
}

export async function refresh(role, roomFilters = {}) {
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
    // Trang chủ mặc định hiển thị phòng còn bán cho đêm đang chọn, thay vì
    // tải toàn bộ phòng vật lý kể cả loại đã được giữ hết chỗ.
    await searchRooms({ ...roomFilters,
      checkIn: roomFilters.checkIn || date(),
      checkOut: roomFilters.checkOut || date(1),
    });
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
    return;
  }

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
    description: item.description,
    blocksRoom: item.blocksRoom,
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
      capacity: item.maxGuests || 0,
      img: type?.img,
      status: labelStatus(item.status),
      rawStatus: item.status,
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
  db.users = session.user.role === "Admin"
    ? (await api("/api/admin/users", { auth: true })).map((item) => ({ id: item.id, name: item.fullName, email: item.email, phone: item.phoneNumber, isActive: item.isActive })) : [];
}
