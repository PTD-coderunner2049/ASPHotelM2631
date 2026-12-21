import { api, query } from "../api.js";
import { db } from "./state.js";
import { publicRoom } from "./mappers.js";

export async function searchRooms(filters = {}) {
  const result = await api(`/api/rooms${query({ ...filters, pageSize: 50 })}`);
  db.rooms = result.items.map(publicRoom);
  return db.rooms;
}
