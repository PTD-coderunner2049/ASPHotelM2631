export function navigateTo(id, dependencies) {
  dependencies.go(id);
}

export function selectRoom(id, dependencies) {
  dependencies.ctx.room = id;
  dependencies.go(2);
}

export function selectBooking(id, dependencies) {
  dependencies.ctx.booking = id;
  dependencies.go(5);
}

export function showStaffBooking(id, dependencies) {
  dependencies.ctx.booking = id;
  dependencies.ctx.modal = "detail";
  delete dependencies.ctx.moveRooms;
  dependencies.render();
}

export function closeModal(id, dependencies) {
  delete dependencies.ctx.modal;
  delete dependencies.ctx.moveRooms;
  dependencies.render();
}

export function retryLoading(id, dependencies) {
  return dependencies.start();
}
