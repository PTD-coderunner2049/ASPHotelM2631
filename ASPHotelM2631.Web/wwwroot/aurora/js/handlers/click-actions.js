import { toast } from "../core/ui.js";
import * as accountActions from "./click/account.js";
import * as adminActions from "./click/admin.js";
import * as bookingActions from "./click/bookings.js";
import * as navigationActions from "./click/navigation.js";
import * as operationsActions from "./click/operations.js";
import { showRoomChoices } from "./click/room-change.js";
import { recordClick } from "../core/api.js";

const actions = {
  go: navigationActions.navigateTo,
  room: navigationActions.selectRoom,
  booking: navigationActions.selectBooking,
  staffBooking: navigationActions.showStaffBooking,
  openMoveModal: showRoomChoices,
  closeModal: navigationActions.closeModal,
  logout: accountActions.logout,
  resendOtp: accountActions.resendOtp,
  clean: operationsActions.markRoomClean,
  openIssueModal: operationsActions.openIssueModal,
  openIssueChooser: operationsActions.openIssueChooser,
  closeIssueChooser: operationsActions.closeIssueChooser,
  closeIssueModal: operationsActions.closeIssueModal,
  resolve: operationsActions.resolveIncident,
  editIssue: operationsActions.editIncident,
  editIssue: operationsActions.editIncident,
  edit: adminActions.editAdminItem,
  openRoomCreateWarning: adminActions.openRoomCreateWarning,
  openAdminCreateWarning: adminActions.openAdminCreateWarning,
  closeRoomCreateWarning: adminActions.closeRoomCreateWarning,
  closeAdminWarning: adminActions.closeAdminWarning,
  openDeleteWarning: adminActions.openDeleteWarning,
  deactivateRoom: adminActions.deactivateRoom,
  reactivateRoom: adminActions.reactivateRoom,
  deactivateUser: adminActions.deactivateUser,
  reactivateUser: adminActions.reactivateUser,
  showUserActivity: adminActions.showUserActivity,
  closeUserActivity: adminActions.closeUserActivity,
  refreshUserActivity: adminActions.refreshUserActivity,
  cancelEdit: adminActions.cancelAdminEdit,
  dismissStaffPassword: adminActions.dismissStaffPassword,
  resetStaffPassword: adminActions.resetStaffPassword,
  delete: adminActions.deleteAdminItem,
  requestRoomChange: bookingActions.requestRoomChange,
  cancelBooking: bookingActions.cancelBooking,
  confirmBooking: bookingActions.confirmBooking,
  pay: bookingActions.payBooking,
  retry: navigationActions.retryLoading,
};

export async function handleClick(event, dependencies) {
  const element = event.target.closest("button, [data-click]");
  if (!element) return;

  recordClick(element.textContent.trim() || element.dataset.click || "button");

  const actionFunction = actions[element.dataset.click];
  if (!actionFunction) return;

  element.disabled = true;
  try {
    await actionFunction(element.dataset.id, dependencies);
  } catch (error) {
    toast(error.message);
  } finally {
    element.disabled = false;
  }
}
