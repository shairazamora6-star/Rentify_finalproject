import { strict as assert } from 'node:assert'
import { beforeEach, test } from 'node:test'
import {
  activateDueExtensionRequests,
  createExtensionRequest,
  getAdminExtensionRequests,
  getCustomerExtensionRequests,
  reviewExtensionRequest,
} from './extensionRequests.js'

const storage = new Map()
Object.defineProperty(globalThis, 'localStorage', {
  configurable: true,
  value: {
    getItem: key => storage.has(key) ? storage.get(key) : null,
    setItem: (key, value) => storage.set(key, String(value)),
    removeItem: key => storage.delete(key),
  },
})

beforeEach(() => storage.clear())

const requestInput = overrides => ({
  rentalId: 101,
  customerId: 7,
  customerName: 'Demo Customer',
  customerEmail: 'demo@example.com',
  productName: 'Canon EOS R5 Camera',
  originalStartDate: '2026-11-28',
  originalEndDate: '2026-12-02',
  requestedStartDate: '2026-12-02',
  requestedEndDate: '2026-12-05',
  extensionDays: 3,
  rentalAmount: 135,
  serviceFee: 13.5,
  tax: 10.8,
  additionalAmount: 159.3,
  paymentMethod: 'gcash',
  ...overrides,
})

test('stores a submitted extension linked to the original rental and supports review transitions', () => {
  const request = createExtensionRequest(requestInput({}))
  assert.equal(request.status, 'submitted')
  assert.equal(request.rentalId, 101)
  assert.equal(request.customerId, 7)
  assert.equal(request.originalEndDate, '2026-12-02')
  assert.equal(request.requestedEndDate, '2026-12-05')
  assert.equal(request.additionalAmount, 159.3)
  assert.match(request.adminNotification.message, /demo@example\.com/)
  assert.match(request.adminNotification.message, /2026-12-02.*2026-12-05/)
  assert.match(request.adminNotification.message, /₱159\.30/)
  assert.deepEqual(getCustomerExtensionRequests(7), [request])
  assert.deepEqual(getCustomerExtensionRequests(8), [])
  assert.deepEqual(getAdminExtensionRequests(), [request])
  assert.throws(() => createExtensionRequest(requestInput({})), /already awaiting review/)

  const underReview = reviewExtensionRequest(request.id, 'under_review')
  assert.equal(underReview.status, 'under_review')
  assert.throws(() => createExtensionRequest(requestInput({})), /already awaiting review/)
  const ready = reviewExtensionRequest(request.id, 'ready')
  assert.equal(ready.status, 'ready')
  assert.throws(() => createExtensionRequest(requestInput({})), /already awaiting review/)
  assert.match(ready.customerNotification.message, /2026-12-05/)
  assert.equal(activateDueExtensionRequests(new Date(2026, 11, 1))[0].status, 'ready')
  assert.equal(activateDueExtensionRequests(new Date(2026, 11, 2))[0].status, 'active')
  assert.throws(() => reviewExtensionRequest(request.id, 'rejected'), /cannot transition/)
})

test('rejects invalid extension dates, day counts, amounts, and admin decisions', () => {
  assert.throws(() => createExtensionRequest(requestInput({ requestedStartDate: '2026-12-01' })), /invalid/)
  assert.throws(() => createExtensionRequest(requestInput({ requestedStartDate: '2026-12-03' })), /invalid/)
  assert.throws(() => createExtensionRequest(requestInput({ originalStartDate: '2026-12-03' })), /invalid/)
  assert.throws(() => createExtensionRequest(requestInput({ extensionDays: 2 })), /invalid/)
  assert.throws(() => createExtensionRequest(requestInput({ additionalAmount: 50 })), /invalid/)
  assert.throws(() => reviewExtensionRequest('missing', 'ready'), /not found/)
  assert.throws(() => reviewExtensionRequest('missing', 'rejected'), /not found/)
  assert.throws(() => reviewExtensionRequest('missing', 'pending'), /only move/)
})
