import { toast } from "../core/ui.js";
import * as adminActions from "./forms/admin.js";
import * as adminOperations from "../admin/actions.js";
import * as authenticationActions from "./forms/authentication.js";
import * as bookingActions from "./forms/bookings.js";
import * as customerActions from "./forms/customer.js";
import * as incidentActions from "./forms/incidents.js";
import * as receptionActions from "./forms/reception.js";

const actions = {
  search: customerActions.searchRooms,
  filter: customerActions.filterRooms,
  book: customerActions.bookRoom,
  walkin: receptionActions.createWalkIn,
  "room-status": receptionActions.updateRoomStatus,
  login: authenticationActions.login,
  register: authenticationActions.register,
  otp: authenticationActions.submitOtp,
  changeStatus: bookingActions.changeBookingStatus,
  move: bookingActions.moveBooking,
  issue: incidentActions.reportIncident,
  "update-issue": incidentActions.updateIncident,
  "issue-room-picker": incidentActions.selectIncidentRoom,
  crud: adminActions.saveAdminData,
  "confirm-room-create": adminOperations.confirmRoomCreate,
  "admin-warning": adminOperations.confirmAdminWarning,
};

export async function handleSubmit(event, dependencies) {
  const form = event.target.closest("form[data-action]");
  if (!form) return;

  event.preventDefault();
  const actionFunction = actions[form.dataset.action];
  if (!actionFunction) return;

  const submitButton = form.querySelector(
    'button[type="submit"], button:not([type])',
  );
  if (submitButton) submitButton.disabled = true;

  try {
    const values = Object.fromEntries(new FormData(form));
    await actionFunction(values, dependencies);
  } catch (error) {
    toast(error.message);
  } finally {
    if (submitButton) submitButton.disabled = false;
  }
}
