# Rentify Frontend Integration Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace Rentify's development-time fake flows for account, profile, catalog, favorites, and rentals with the documented .NET 8 API.

**Architecture:** Use the existing `frontend/src/lib/api.js` as the single HTTP client, and keep `AppContext.jsx` as the application session/state boundary. Keep the existing screens, but load persisted API data, send the JWT automatically, and surface failures without fake success fallbacks.

**Tech Stack:** React 19, JavaScript/JSX, Vite, `fetch`, Node.js built-in `node:test`.

**Spec:** [../specs/2026-12-01-rentify-end-to-end-design.md](../specs/2026-12-01-rentify-end-to-end-design.md)

**Backend contract:** [../plans/2026-12-01-rentify-api-implementation.md](2026-12-01-rentify-api-implementation.md), Tasks 2–4.

## Global Constraints

- The API base URL defaults to `http://localhost:5089` and can be overridden with `VITE_API_BASE_URL`.
- Attach `Authorization: Bearer <token>` on authenticated requests. Persist remembered sessions in local storage and non-remembered sessions in session storage.
- Do not treat failed requests as success or repopulate core listings, favorites, rentals, or profile data from mock state.
- Do not send client-provided rental totals, service fees, or insurance to the API; display the amounts returned by the server.
- Keep cart contents locally until an atomic server checkout succeeds; then clear the cart.
- Use server profile counters and API-backed profile values; store avatar as a URL, never a base64 data URL.
- Keep payment status visibly pending; do not claim that a real payment was charged.
- Preserve mock-only notifications, assistant, and unrelated account-settings flows outside this scope.

## Review Focus

- A restored invalid/expired token must not leave the UI logged in; pin in Task 1 with `apiFetchAttachesStoredBearerAndClearsInvalidSession`.
- API errors must not silently restore mock catalog or create fake bookings; pin in Tasks 1 and 4 with `apiFetchDoesNotUseDemoMocksAfterNetworkFailure` and `CheckoutKeepsCartWhenBookingFails`.
- API listing fields must map to the existing card contract without losing IDs, image, price, category, or location; pin in Task 3 with `mapListingResponsePreservesCardFields`.
- Favorite state must follow persisted API results rather than optimistic local-only state; pin in Task 3 with `favoriteToggleUsesAuthenticatedEndpoint`.
- Checkout must send one atomic cart request, accept only server totals, and retain the cart on failure; pin in Task 4 with `CheckoutPostsAllItemsAndUsesServerTotals`.

---

### Task 1: Replace demo networking with an authenticated API client

**Files:**
- Modify: `frontend/src/lib/api.js`
- Modify: `frontend/package.json`
- Modify: `frontend/src/contexts/AppContext.jsx`
- Create: `frontend/src/lib/api.test.js`
- Create: `frontend/.env.example`

**Interfaces:**
- Produces: `apiFetch(path, options)` resolves against `VITE_API_BASE_URL` or `http://localhost:5089`, attaches the current token when available, and returns the native `Response`.
- Produces: `getStoredToken()`, `storeAuthSession({ token, user }, remember)`, and `clearAuthSession()` consistently read/write the current local/session storage choice.
- Produces: `rentifyApi.auth.register({ fullName, email, password })`, `.login({ email, password })`, `.me()`; `rentifyApi.profile.get()`, `.update(profile)`; `rentifyApi.listings.list({ category, search, location })`, `.get(id)`; `rentifyApi.favorites.list()`, `.add(id)`, `.remove(id)`; and `rentifyApi.rentals.list()`, `.create({ paymentMethod, items })`, `.cancel(id, reason)`. Each delegates to `apiFetch` with the exact routes in this plan.
- Produces: `npm run test --workspace rentify-frontend` runs Node's built-in test runner without adding a test dependency.

- [ ] **Step 1: Add the test command and write failing API client tests**

Add the `test` script and `api.test.js`. Add `apiFetchUsesConfiguredBaseUrl`, `apiFetchAttachesRememberedBearerToken`, `apiFetchAttachesSessionBearerToken`, and `apiFetchDoesNotUseDemoMocksAfterNetworkFailure`. Stub `fetch`, `localStorage`, and `sessionStorage`.

- [ ] **Step 2: Run the tests and verify they fail**

Run from the repository root: `npm run test --workspace rentify-frontend`

Expected: FAIL because the current client switches to `mockApiFetch` in development and has no API base URL or token attachment.

- [ ] **Step 3: Implement the single HTTP client and session helpers**

Remove `mockApiFetch` and the unused local mock-auth implementation. Make the API base configurable, attach JSON headers only when sending JSON, add a Bearer header when a token exists, and let fetch/network failures reject. Keep a temporary `isDemoMode = false` compatibility export while `AppContext.jsx` still has demo-state branches; remove the compatibility export and remaining core-flow branches in Task 4. Add `.env.example` containing `VITE_API_BASE_URL=http://localhost:5089`.

- [ ] **Step 4: Run client tests**

Run: `npm run test --workspace rentify-frontend`

Expected: PASS; failed fetch rejects and no response-shaped mock is returned.

### Task 2: Connect login, registration, session restore, and profile editing

**Files:**
- Modify: `frontend/src/contexts/AppContext.jsx`
- Modify: `frontend/src/pages/customerpages/AuthPage.jsx`
- Modify: `frontend/src/pages/customerpages/Profile.jsx`
- Modify: `frontend/src/pages/customerpages/PersonalInfo.jsx`
- Modify: `frontend/src/App.jsx`
- Test: `frontend/src/lib/api.test.js`

**Interfaces:**
- Consumes: Task 1 session helpers and backend Task 2 contracts.
- Produces: `login({ email, password, remember })`, `register({ name, email, password })`, `logout()`, and `updateProfile(profile)` call `/api/auth/login`, `/api/auth/register`, `/api/auth/me`, and `/api/users/profile`.
- UI user state maps server `fullName`, `avatarUrl`, `rentalCount`, and `favoriteCount` to the existing profile display without keeping unsupported username/bio data as if it were persisted.

- [ ] **Step 1: Add failing client contract tests for auth/profile**

Add `loginSendsEmailAndPasswordAndStoresToken`, `apiFetchAttachesStoredBearerAndClearsInvalidSession` (a 401 from `/api/auth/me` clears the session), `profileGetIncludesBearerToken`, and `profilePutSendsOnlySupportedFields`.

- [ ] **Step 2: Run focused frontend tests**

Run: `npm run test --workspace rentify-frontend`

Expected: FAIL for API request shapes/session handling not yet wired into application state.

- [ ] **Step 3: Implement session bootstrap and auth calls**

On startup, validate a stored token with `/api/auth/me`; on 401, clear the token and logged-in user. On successful login, store `{ token, user }` in local or session storage according to `remember`. Registration uses the returned profile/token contract but preserves the existing sign-up-to-login navigation.

- [ ] **Step 4: Persist profile edits and URL avatar**

Replace simulated timeout/local-only profile saves with `PUT /api/users/profile`; map server values back into context only after success. Replace base64 avatar uploads with an avatar URL field. Align the password field's minimum length with the backend's eight-character validation. Render live rental/favorite counts from `/api/auth/me`, not from sample rentals or local-only favorites.

- [ ] **Step 5: Run frontend tests and build**

Run: `npm run test --workspace rentify-frontend`

Run: `npm run build --workspace rentify-frontend`

Expected: PASS; failed profile requests show an error and do not display a success confirmation.

### Task 3: Connect browse, listing details, and favorites

**Files:**
- Modify: `frontend/src/contexts/AppContext.jsx`
- Modify: `frontend/src/pages/customerpages/Home.jsx`
- Modify: `frontend/src/pages/customerpages/Landing.jsx`
- Modify: `frontend/src/pages/customerpages/Search.jsx`
- Modify: `frontend/src/pages/customerpages/ItemDetails.jsx`
- Modify: `frontend/src/pages/customerpages/Favorites.jsx`
- Modify: `frontend/src/components/ItemCard.jsx`
- Modify: `frontend/src/lib/api.test.js`

**Interfaces:**
- Consumes: Task 1 `apiFetch` and backend Task 3 contracts.
- Produces: API listing normalization to the existing card fields `{ id, title, description, category, price, pricePeriod, image, images, location, available }`.
- Produces: browse queries `GET /api/listings?category=&search=&location=`, detail `GET /api/listings/{id}`, favorites `GET /api/favorites`, `POST /api/favorites/{listingId}`, and `DELETE /api/favorites/{listingId}`.

- [ ] **Step 1: Add failing listing/favorite request tests**

Add `mapListingResponsePreservesCardFields`, `browseRequestSendsCategorySearchAndLocation`, `favoriteToggleUsesAuthenticatedEndpoint` (assert `rentifyApi.favorites.add/remove` route and method), and `favoriteRefreshUsesServerResult`.

- [ ] **Step 2: Run frontend tests and verify they fail**

Run: `npm run test --workspace rentify-frontend`

Expected: FAIL because context still starts with mock items and local favorite sets.

- [ ] **Step 3: Load and normalize API listings**

Load listings from `/api/listings` and remove the `mockItems` fallback for core screens. Keep max-price, in-stock, rating, and sort refinements as client-side filters over returned API data. Add a location search field and send its value to the backend.

- [ ] **Step 4: Persist favorite changes**

Load favorite IDs from `/api/favorites`; await POST/DELETE before changing context, refresh the server count on success, and expose failures in the relevant screen without changing the saved state. Make item details fetch `/api/listings/{id}` and retain the list view if the detail request fails.

- [ ] **Step 5: Run frontend tests and build**

Run: `npm run test --workspace rentify-frontend`

Run: `npm run build --workspace rentify-frontend`

Expected: PASS; Explore, Browse, Listing Details, and Favorites use API results rather than `mockItems`.

### Task 4: Connect reservations, cart checkout, and My Rentals

**Files:**
- Modify: `frontend/src/contexts/AppContext.jsx`
- Modify: `frontend/src/pages/customerpages/Checkout.jsx`
- Modify: `frontend/src/pages/customerpages/Reserve.jsx`
- Modify: `frontend/src/pages/customerpages/BookingConfirmation.jsx`
- Modify: `frontend/src/pages/customerpages/MyRentals.jsx`
- Modify: `frontend/src/lib/api.test.js`

**Interfaces:**
- Consumes: Task 1 authenticated client, Task 3 listing normalization, backend Task 4 contracts.
- Produces: one `POST /api/rentals` body `{ paymentMethod, items: [{ itemId, startDate, endDate }] }`; no client amount fields.
- Produces: persisted `GET /api/rentals/my` state and cancellation via `POST /api/rentals/{id}/cancel` with optional reason. Confirmation route state carries the returned `RentalResponse[]`; `/booking-confirmation/:id` selects the matching booking ID and can reload it from `/api/rentals/my`.

- [ ] **Step 1: Add failing checkout request tests**

Add `CheckoutPostsAllItemsAndUsesServerTotals` (assert `rentifyApi.rentals.create` sends only method/item IDs/dates), `CheckoutKeepsCartWhenBookingFails`, `CheckoutDoesNotClaimPaymentSucceeded`, and `MyRentalsCancellationCallsServerBeforeUpdatingState` (assert `rentifyApi.rentals.cancel` route and method).

- [ ] **Step 2: Run focused frontend tests and verify they fail**

Run: `npm run test --workspace rentify-frontend`

Expected: FAIL because checkout currently posts one item at a time, trusts client totals, and creates a local booking ID on failure.

- [ ] **Step 3: Implement atomic cart checkout and single-item reservation**

Send one request for all cart items using only IDs, dates, and the selected supported payment method. Display server-returned subtotal/fees/insurance/total; clear cart and refresh rentals only after success. Preserve cart and show an error on failure. Align `Reserve.jsx` to the same API contract.

- [ ] **Step 4: Implement booking confirmation and persisted My Rentals**

Load rentals from `/api/rentals/my`; render API statuses and totals. Call the cancellation endpoint before moving a booking to `cancelled`; show API conflicts/errors and keep current state on failure. Offer cancellation only for `submitted`, `under_review`, and `ready` statuses. Pass returned booking records to the confirmation route, select by booking ID, and reload from `/api/rentals/my` after a page refresh. Remove remaining mock-rental state and the temporary `isDemoMode` compatibility export. Confirmation displays `submitted` and pending-payment language, never "payment successful".

- [ ] **Step 5: Run frontend tests, production build, and the checkout failure check**

Run: `npm run test --workspace rentify-frontend`

Run: `npm run build --workspace rentify-frontend`

Expected: PASS; a rejected checkout leaves cart items intact and no fabricated booking appears. In the live smoke test, verify a pending reservation is never labelled as a successful payment.

### Task 5: Run the full cross-app smoke checklist

**Files:**
- Modify: `frontend/src/lib/api.test.js`

**Interfaces:**
- Consumes: API Tasks 1–5 and frontend Tasks 1–4.
- Produces: verified full app at `http://localhost:5173` against `http://localhost:5089`.

- [ ] **Step 1: Run frontend tests and production build**

Run: `npm run test --workspace rentify-frontend`

Run: `npm run build --workspace rentify-frontend`

Expected: both commands pass.

- [ ] **Step 2: Smoke-test the live workflow**

Start the API after the owner applies migrations, then run `npm run dev --workspace rentify-frontend`. Register/login; verify Bearer-authenticated profile; browse/search by category and location; add/remove a favorite; checkout multiple cart items; confirm totals/status and pending-payment language; reload My Rentals and Profile to verify persistence and counts; reject a booking collision and confirm the cart remains populated.
