# Rentify End-to-End Marketplace Design

## Intent

Make the existing Rentify React experience use the explicitly requested .NET 8 API at `http://localhost:5089` for authentication, profile, listings, favorites, rentals, and administration. Keep the existing SQL Server catalog and account data, and make the UI show persisted server state instead of reporting local mock actions as successful.

## Goals

- Keep `dotnet8minimal/demo-webapi-api` as the canonical API for this work, using .NET 8, JWT Bearer authentication, EF Core, SQL Server, and Swashbuckle.
- Reuse the existing `RentifyDB` tables for users, listings, categories, listing images/locations, favorites, orders, payments, availability, and administrators.
- Add safe, additive schema support for profile location and user-owned listings while preserving current rows and legacy administrator-owned listings.
- Provide documented endpoints for authentication/profile, listing CRUD and search, favorites, bookings, and admin metrics.
- Use server-calculated rental charges and SQL-backed booking state; report API failures rather than creating fake successful results.
- Integrate the existing React screens with one API client that sends the stored Bearer token.
- Include focused API tests and verify the .NET build and frontend production build.

## Non-goals

- Replacing or copying the existing SQL Server database, catalog, or users.
- Changing or consolidating `Rentify_finalproject/api/Rentify.Api` (the separate .NET 10, cookie-auth API) or its tests.
- Processing real payments, refunds, or payment-provider webhooks. Checkout records a pending payment method and amount only.
- Persisting unrelated mock-only features such as chat, notifications, password-reset email, analytics, or the AI assistant.
- Uploading image files to a server. Profile avatars and listing images remain URL-based.
- Running the database migration against the live database as part of implementation; provide the commands for the owner to run.

## Anti-goals

- Do not drop, rename, or rewrite existing `dbo` rows.
- Do not create a second users/listings/favorites catalog in a parallel schema.
- Do not let the client choose owner IDs, renter IDs, listing prices, fees, insurance, booking status, or final totals.
- Do not let a user modify or delete another user's listing or rental.
- Do not charge a payment method or imply that payment succeeded when no payment processor is connected.
- Do not allow the old .NET 8 `InitialCreate` migration to create a `dbo.Users` table over the existing `dbo.users` table.

## Confirmed constraints and current state

- The user selected the .NET 8 API under `dotnet8minimal/demo-webapi-api` as canonical and selected integration with the existing legacy SQL tables.
- The .NET 8 API currently has a `User`-only EF model, JWT login, controller-based auth, a placeholder admin endpoint, Swashbuckle, and `EnsureCreatedAsync`.
- The existing database has legacy `dbo.users`, `dbo.items`, `dbo.categories`, `dbo.item_images`, `dbo.item_locations`, `dbo.locations`, `dbo.user_favorites`, `dbo.rental_orders`, `dbo.rental_payments`, `dbo.item_availability`, and `dbo.admin_users` tables.
- `dbo.user_favorites` has a composite primary key on `(user_id, item_id)`. `dbo.rental_orders` references `dbo.users` and `dbo.items`; payments reference orders. `dbo.items.owner_id` is currently required and references `dbo.admin_users`, not `dbo.users`.
- The current database has no EF migration-history table. The existing .NET 8 initial migration creates `dbo.Users`; it cannot be applied unchanged to this database.
- The React app is JavaScript/JSX (not TypeScript). `frontend/src/lib/api.js` defaults to fake demo requests during development; `AppContext.jsx` initializes mock items, favorites, and rentals. Checkout currently catches API failures and generates local booking IDs.
- `dotnet8minimal` is a sibling of the `Rentify_finalproject` Git repository, not tracked by that repository.
- Do not expose or log connection strings, password hashes, JWT signing keys, or user data.

## Approaches considered

1. **Integrate the explicitly named .NET 8 API with the existing `dbo` tables (selected by the user).** Map legacy tables as EF entities, keep their data, and add only the schema changes needed for profile location, user-owned listings, and persisted booking breakdown. This matches the requested API/port and reuses the catalog and account records.
2. **Create a new API-owned schema or database.** Easier to model, but would duplicate existing accounts/listings and leave the current Rentify data out of the requested frontend.
3. **Make the existing .NET 10 `api/Rentify.Api` the canonical backend.** It has existing catalog/booking code and tests, but uses cookie/CSRF auth, a different port and route contract, and violates the requested .NET 8/JWT path. Leave it untouched.

## Proposed design

### Backend and database

- Continue with the .NET 8 API and map `User` to `dbo.users`, `Listing` to `dbo.items`, `Favorite` to `dbo.user_favorites`, and `RentalBooking` to `dbo.rental_orders`. Map supporting legacy tables needed for categories, images, locations, availability, payment records, and admin roles.
- Keep all legacy tables excluded from generated table-creation migrations. Replace the unsafe `EnsureCreatedAsync` startup behavior with EF migrations and a deterministic listing seed that runs only when `dbo.items` is empty.
- Rebaseline the .NET 8 migration chain for the already-existing database. The baseline must not create or drop legacy tables. Track this API's migrations under `rentify_api.__EFMigrationsHistory`; new migration operations are additive and preserve legacy rows.
- Add nullable `dbo.users.location`. Reuse the existing `avatar_url`, phone, email, password-hash, status, and timestamp columns.
- Preserve `dbo.items.owner_id` values for existing administrator-owned listings. Make that legacy FK nullable and add nullable `owner_user_id` referencing `dbo.users`. New user-created listings use `owner_user_id`; seeded system listings may have neither owner. The API enforces ownership on update/delete and continues to display legacy admin owners.
- Reuse `dbo.user_favorites` and its composite key. Store the user and listing relationship there; counts come from SQL queries.
- Reuse `dbo.rental_orders` for booking ownership, item, date range, status, and total amount. Add nullable subtotal, service-fee, and damage-insurance columns so existing orders remain valid. Store the selected payment method and pending amount/status in `dbo.rental_payments`; do not charge or mark it paid.
- Calculate subtotal as listing daily price multiplied by the number of rental days (end date exclusive). For GCash, PayMaya, and GoTyme, add a 10% service fee and 8% damage insurance; for COD, add no service fee and 5% damage insurance. Round each component to two decimals using midpoint-away-from-zero. Calculate all amounts from SQL listing prices, never client totals.
- Accept only the existing checkout methods `gcash`, `paymaya`, `gotyme`, and `cod`. Store checkout payment as `pending`; no method constitutes a successful charge.
- Create new bookings with status `submitted`. Treat `submitted`, `under_review`, `ready`, and `active` as availability-blocking statuses. Permit cancellation only for `submitted`, `under_review`, or `ready`; use `cancelled` and `completed` as terminal rental states. These values follow the existing rental service and UI.
- Validate date ranges against existing blocked availability and overlapping availability-blocking orders in a serializable transaction. Submit a cart as one atomic request.
- Keep user registration restricted to the `User` role. Derive administrator authorization from active rows in `dbo.admin_users`; only those credentials/roles may access the admin dashboard.
- Add a safe migration baseline because the live database has tables but no migration history. Generate and inspect migrations; do not run `database update` against the user's live SQL Server during implementation.
- When `dbo.items` is empty, seed a small set of realistic listings, categories, and image URLs using the existing table structure. Do not seed when any listing already exists.
- Store profile location as a user-entered free-text value. Listing location filtering uses the existing linked `dbo.locations` city/state values and case-insensitive substring matching.

### Endpoints and OpenAPI

- Keep `/api/auth/register`, `/api/auth/login`, and `/api/auth/me`; registration/login return a JWT and safe profile. `/api/auth/me` returns live rental and favorite counts.
- Add `GET`/`PUT /api/users/profile`.
- Add `GET /api/listings`, `GET /api/listings/{id}`, and authenticated create/update/delete operations. Browse supports category, keyword, and location filters.
- Add `GET /api/favorites`, `POST /api/favorites/{listingId}`, and `DELETE /api/favorites/{listingId}`.
- Add `GET /api/rentals/my` and atomic `POST /api/rentals`. Add `POST /api/rentals/{id}/cancel` for the existing My Rentals cancellation interaction; only the authenticated renter may cancel an eligible not-yet-active booking.
- Keep `GET /api/admin/dashboard`, require the `Admin` role, and calculate user/listing/active-rental metrics from SQL. Count only bookings whose rental status is `active` as active rentals; submitted, under-review, and ready bookings are not yet active. New checkout rows remain pending and are not revenue. Count payment rows with a case-insensitive status of `paid`, `processed`, `settled`, `completed`, `cleared`, or `captured` as collected revenue, per the owner's decision.
- Use explicit OpenAPI tags, summaries, descriptions, response types/statuses, and a JWT Bearer security definition/requirement. Allow CORS from `http://localhost:5173` with `Authorization`.

### Frontend

- Replace the fake request implementation in `frontend/src/lib/api.js` with a centralized API client whose base URL is configurable and defaults to `http://localhost:5089`. Attach `Authorization: Bearer ...` when a token exists; preserve the current remember-me choice by storing persistent sessions in local storage and non-persistent sessions in session storage.
- Remove mock success fallbacks for registration, login, favorites, listings, and rentals. Preserve local cart contents and unrelated demo-only UI state.
- Make `AppContext.jsx` bootstrap the session with `/api/auth/me` and load listings, favorites, and rentals from the API. Profile counters use server values.
- Connect auth, profile editing, catalog filters, favorites, reserve/checkout, and My Rentals to the endpoint contracts. Preserve current UI components and surface API errors in their existing forms/screens.
- Persist profile avatar as a URL; do not send the existing base64 image data URL to the database.
- Keep payment display as a pending reservation confirmation; no UI may claim a real charge succeeded.

### Tests and verification

- Add a .NET 8 API test project using an isolated test database/provider. Cover duplicate/invalid auth, authenticated profile ownership, listing filters and owner restrictions, favorite uniqueness, invalid/conflicting bookings, atomic multi-item checkout, cancellation authorization, and admin-only metrics.
- Run `dotnet build` for the API, `dotnet test` for the new API test project, and `npm run build` for the frontend.
- Do not apply a migration to the live database. Provide the exact `dotnet ef migrations add` and `dotnet ef database update` commands and require the database owner to run them after review/back-up.
- Provide the startup sequence (SQL Server, migration update, .NET API on port 5089, Vite on port 5173) and Swagger smoke checks for register/login/Authorize/listings/favorites/rentals/profile.

## Remaining builder calls

- Keep endpoint handlers grouped by feature and reuse the existing auth service where practical.
- Use ASP.NET Core `PasswordHasher<User>` for newly registered legacy `dbo.users` records. Attempt only compatible stored hashes for existing accounts; never overwrite an unverified legacy hash.
- Treat rental end date as exclusive for duration/overlap, matching the current UI's day-count behavior.
- Do not add a username column: the existing account schema is email-based, and the current registration form only supplies name/email/password.
- Use API errors with validation/conflict status codes; do not fall back to local successful state after a failed network request.

## Owner decision

- Admin revenue counts payment statuses `paid`, `processed`, `settled`, `completed`, `cleared`, and `captured`, case-insensitively. New checkout records use `pending` and never count as revenue.
