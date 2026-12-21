import { getSession } from "../api.js";
import { db } from "./state.js";
import { labelStatus } from "./formatters.js";

export function publicRoom(item) {
  return {
    id: String(item.id),
    number: item.number,
    floor: item.floor,
    roomTypeId: item.roomType.id,
    name: item.roomType.name,
    price: item.roomType.pricePerNight,
    capacity: item.roomType.maxGuests,
    img: item.roomType.imageUrl,
    status: "Sạch",
    totalPrice: item.totalPrice,
  };
}

export function boardRoom(item) {
  const type = db.types.find((value) => value.name === item.roomTypeName);
  return {
    id: String(item.roomId),
    number: item.roomNumber,
    floor: item.floor,
    roomTypeId: type?.id,
    name: item.roomTypeName,
    price: type?.price || 0,
    capacity: type?.capacity || 0,
    img: type?.img,
    status: labelStatus(item.status),
    arrivalTime: item.arrivalTime ? String(item.arrivalTime).slice(0, 5) : "",
    departureTime: item.departureTime ? String(item.departureTime).slice(0, 5) : "",
  };
}

export function customerBooking(item) {
  return {
    id: item.code,
    guest: getSession()?.user?.fullName || "Tôi",
    room: item.roomTypeName,
    roomTypeId: item.roomTypeId,
    start: item.checkIn,
    end: item.checkOut,
    checkInTime: String(item.checkInTime || "14:00").slice(0, 5),
    checkOutTime: String(item.checkOutTime || "12:00").slice(0, 5),
    guests: item.guests,
    total: item.totalAmount,
    status: labelStatus(item.status),
    rawStatus: item.status,
  };
}

export function staffBooking(item) {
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
    checkInTime: String(item.checkInTime || "14:00").slice(0, 5),
    checkOutTime: String(item.checkOutTime || "12:00").slice(0, 5),
    guests: item.guestCount,
    total: item.total ?? item.totalAmount,
    paidAmount: item.paidAmount,
    status: labelStatus(item.status),
    rawStatus: item.status,
  };
}
