const cancellableStatuses = new Set(['submitted', 'under_review', 'ready', 'active']);

const rentalStatusLabels = {
  submitted: 'Submitted',
  under_review: 'Under review',
  ready: 'Ready',
  active: 'Active',
  completed: 'Completed',
  cancelled: 'Cancelled',
};

export function getInitialRentalTab(isDemoMode) {
  return isDemoMode ? 'active' : 'submitted';
}

export function canCancelRental(rental, isDemoMode) {
  return isDemoMode && cancellableStatuses.has(rental.status);
}

export function findRentalForConfirmation(bookingId, rentals, responseRental = null) {
  return rentals.find(rental => String(rental.id) === bookingId)
    || (String(responseRental?.id) === bookingId ? responseRental : null);
}

export function getRentalStatusLabel(status, isDemoMode) {
  if (isDemoMode) return 'Confirmed';
  if (!status) return 'Status unavailable';
  return rentalStatusLabels[status] || status.replace(/_/g, ' ');
}
