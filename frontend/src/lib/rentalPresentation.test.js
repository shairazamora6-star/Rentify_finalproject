import test from 'node:test';
import assert from 'node:assert/strict';
import {
  canCancelRental,
  findRentalForConfirmation,
  getInitialRentalTab,
  getRentalStatusLabel,
} from './rentalPresentation.js';

test('live rentals open on submitted requests while demo retains its active tab', () => {
  assert.equal(getInitialRentalTab(false), 'submitted');
  assert.equal(getInitialRentalTab(true), 'active');
});

test('client-only cancellation is available only in demo mode', () => {
  assert.equal(canCancelRental({ status: 'submitted' }, true), true);
  assert.equal(canCancelRental({ status: 'submitted' }, false), false);
});

test('live booking confirmation labels the server status', () => {
  assert.equal(getRentalStatusLabel('submitted', false), 'Submitted');
  assert.equal(getRentalStatusLabel('under_review', false), 'Under review');
  assert.equal(getRentalStatusLabel('active', true), 'Confirmed');
});

test('booking confirmation matches the booking ID, not the item ID', () => {
  const rental = { id: 901, itemId: 55 };
  assert.equal(findRentalForConfirmation('901', [rental]), rental);
  assert.equal(findRentalForConfirmation('55', [rental]), null);
});

test('booking confirmation can use the server response before history refresh finishes', () => {
  const responseRental = { id: 902, itemId: 56 };
  assert.equal(findRentalForConfirmation('902', [], responseRental), responseRental);
});
