# Rentify API Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver the .NET 8 JWT API and SQL Server persistence for Rentify against the existing legacy database.

**Architecture:** Keep `dotnet8minimal/demo-webapi-api` as the canonical API. Map EF entities to existing `dbo` tables, create only additive schema changes, group endpoint handlers by feature, and test the API through an isolated SQLite-backed integration-test host.

**Tech Stack:** .NET 8, ASP.NET Core Minimal API/controllers, EF Core 8, SQL Server, Swashbuckle, xUnit, `Microsoft.AspNetCore.Mvc.Testing`, SQLite in-memory.

**Spec:** [../specs/2026-12-01-rentify-end-to-end-design.md](../specs/2026-12-01-rentify-end-to-end-design.md)

## Global Constraints

- The canonical API is `dotnet8minimal/demo-webapi-api`, targeting .NET 8 and listening at `http://localhost:5089`.
- Integrate with existing `RentifyDB` tables; do not create a second catalog or users schema.
- Preserve existing rows and legacy `items.owner_id` values. Schema changes are additive; legacy tables are excluded from generated table-creation migrations.
- Store this API's migration history at `rentify_api.__EFMigrationsHistory`.
- Add nullable `users.location`, nullable `items.owner_user_id`, and nullable rental subtotal/service-fee/damage-insurance fields; keep existing administrator owner IDs.
- New orders start `submitted`; `submitted`, `under_review`, `ready`, and `active` block availability. Only the first three may be cancelled; active metrics count only `active`.
- Rental end date is exclusive. Calculate subtotal at daily price × days; digital methods add 10% service fee and 8% insurance; COD adds no service fee and 5% insurance. Round each component to cents, midpoint away from zero.
- Supported payment methods are `gcash`, `paymaya`, `gotyme`, and `cod`. New payments are `pending`; no payment is actually processed.
- Revenue includes case-insensitive payment statuses `paid`, `processed`, `settled`, `completed`, `cleared`, and `captured`.
- Profile location is free text. Listing location filtering matches linked city/state values case-insensitively.
- Never trust client-supplied owner/renter IDs, listing prices, fees, payment state, or totals.
- Do not run `dotnet ef database update` against the user's live SQL Server during implementation. Provide commands and inspect generated SQL instead.

## Review Focus

- Duplicate emails differing only by case must return a conflict; pin in Task 2 with `RegisterRejectsDuplicateNormalizedEmail`.
- A client-supplied listing owner ID must not permit cross-user mutation; pin in Task 3 with `ListingEndpointsRejectMutationByNonOwner`.
- Repeated favorite creation must not create duplicate rows or drift counters; pin in Task 3 with `FavoritePostIsIdempotent`.
- Overlapping dates must conflict, adjacent exclusive date ranges must succeed, and multi-item checkout must be atomic; pin in Task 4 with the named rental tests.
- Admin metrics must reject non-admins and count only the specified active and settled-payment statuses; pin in Task 4 with `DashboardRequiresAdminAndUsesConfirmedStatuses`.

---

### Task 1: Map the legacy database and make migrations additive

**Files:**
- Modify: `dotnet8minimal/demo-webapi-api/Data/AppDbContext.cs`
- Create: `dotnet8minimal/demo-webapi-api/Data/AppDbContextFactory.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Models/User.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/Listing.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/Category.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/ListingImage.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/ListingLocation.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/Location.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/Favorite.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/RentalBooking.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/RentalPayment.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/AvailabilityBlock.cs`
- Create: `dotnet8minimal/demo-webapi-api/Models/AdminUser.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Program.cs`
- Replace: `dotnet8minimal/demo-webapi-api/Migrations/20261109021329_InitialCreate.cs`
- Replace: `dotnet8minimal/demo-webapi-api/Migrations/20261109021329_InitialCreate.Designer.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Migrations/AppDbContextModelSnapshot.cs`
- Create: `dotnet8minimal/demo-webapi-api/Program.PublicEntryPoint.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/demo-webapi-api.Tests.csproj`
- Create: `dotnet8minimal/demo-webapi-api.Tests/Support/RentifyApiFactory.cs`
- Test: `dotnet8minimal/demo-webapi-api.Tests/LegacySchemaTests.cs`

**Interfaces:**
- Consumes: Existing SQL tables and columns documented in the design spec.
- Produces: `AppDbContext` sets for `Users`, `Listings`, `Favorites`, `RentalBookings`, `RentalPayments`, `Categories`, `ListingImages`, `ListingLocations`, `Locations`, `AvailabilityBlocks`, and `AdminUsers`; all legacy mappings use their exact `dbo` table/column names.
- Produces: `User` has `Id`, `FullName`, `Email`, `Phone`, `PasswordHash`, `AvatarUrl`, `Location`, `Status`, `CreatedAt`, and `UpdatedAt`; it has no username or persisted role column.
- Produces: a public partial `Program` entry point for `WebApplicationFactory`; `RentifyApiFactory` uses an open SQLite in-memory connection and suppresses production startup migration/seed execution in the test environment.

- [ ] **Step 1: Create the isolated test host and write failing legacy mapping tests**

Create the test project, SQLite in-memory fixture, and public test entry point. Add `LegacySchemaTests.MapsUsersItemsFavoritesAndOrdersToLegacyTables` asserting the model table/schema names and `Favorite` composite key `(UserId, ListingId)`. Add `LegacySchemaTests.DoesNotCreateParallelUsersTableInMigrationSql` to assert the generated SQL does not create `dbo.Users`. Add `ListingSeederSeedsOnlyWhenItemsTableIsEmpty` and `ListingSeederPreservesExistingRows`.

- [ ] **Step 2: Run the tests and verify the legacy mapping fails**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter FullyQualifiedName~LegacySchemaTests`

Expected: FAIL because the application still maps a parallel `Users` table and has no legacy entities.

- [ ] **Step 3: Map legacy entities and add a guarded schema migration**

Add test dependencies (`Microsoft.NET.Test.Sdk`, xUnit, `Microsoft.AspNetCore.Mvc.Testing` 8.0.22, and `Microsoft.EntityFrameworkCore.Sqlite` 8.0.22). Map legacy tables with `ExcludeFromMigrations`; author a no-op `RentifyLegacySchemaBaseline` migration to replace the unsafe `InitialCreate`; then add `AddRentifyMarketplaceColumns` using explicit additive SQL for nullable `users.location`, `items.owner_user_id` plus its FK, nullable legacy `items.owner_id`, and nullable order breakdown columns. Keep rollback guarded so it refuses to discard marketplace data. Configure EF's history table as `rentify_api.__EFMigrationsHistory` and add a design-time context factory so EF CLI commands do not execute runtime startup migration. Replace `EnsureCreatedAsync` with migrations and an idempotent seed that runs only when `dbo.items` is empty.

- [ ] **Step 4: Run the focused mapping tests and inspect generated migration SQL**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter FullyQualifiedName~LegacySchemaTests`

Run: `dotnet ef migrations script --idempotent --project .\demo-webapi-api\demo-webapi-api.csproj`

Expected: tests pass; SQL contains only the API history setup and the approved additive alterations, with no `CREATE TABLE dbo.Users`, table drops, or row rewrites. Do not apply it to the live database.

### Task 2: Implement authentication, profile, and JWT-protected OpenAPI

**Files:**
- Modify: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/RegisterRequest.cs`
- Modify: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/LoginRequest.cs`
- Modify: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/AuthResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/UserProfileResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/UpdateProfileRequest.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Services/AuthService.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Services/IAuthService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Services/ProfileService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Endpoints/ProfileEndpoints.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Controllers/V1/AuthController.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Program.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/SwaggerTests.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/AuthenticationTests.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/ProfileTests.cs`

**Interfaces:**
- Consumes: `AppDbContext` legacy `Users`, `AdminUsers`, and `RentalBookings` sets from Task 1.
- Produces: `AuthResponse` JSON `{ token, expiresAt, user }`; `UserProfileResponse` JSON `{ id, fullName, email, phone, location, avatarUrl, role, rentalCount, favoriteCount }`.
- Produces: `POST /api/auth/register` accepts `{ fullName, email, password }`; `POST /api/auth/login` accepts `{ email, password }`; `GET /api/auth/me` and `GET/PUT /api/users/profile` require `User` or `Admin` Bearer auth.

- [ ] **Step 1: Write failing auth/profile tests**

Add `RegisterReturnsHashedPasswordTokenAndProfile`, `RegisterRejectsDuplicateNormalizedEmail`, `RegisterRejectsPasswordsShorterThanEightCharacters`, `LoginRejectsInvalidCredentials`, `LoginReturnsTokenForValidUser`, `MeReturnsLiveRentalAndFavoriteCounts`, `ProfileUpdateRejectsDuplicateEmail`, and `AdminRoleCanOnlyComeFromActiveAdminRecord`. Also add `SwaggerContainsBearerDefinitionAndAuthProfileTags` and `CorsPreflightAllowsFrontendAuthorizationHeader`. Assert password hash differs from input, no password hash is serialized, and registration/login include a token.

- [ ] **Step 2: Run the focused tests and verify they fail**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter "FullyQualifiedName~AuthenticationTests|FullyQualifiedName~ProfileTests"`

Expected: FAIL because authentication still targets the incompatible `Users` schema and registration has no JWT response.

- [ ] **Step 3: Implement legacy-backed authentication and profile routes**

Use `PasswordHasher<User>` for new records and verify only recognized stored hash formats; return generic invalid credentials for unsupported hashes without modifying them. Normalize email before uniqueness checks and catch SQL Server unique-key races. Issue 60-minute JWTs with `sub`, `email`, and `role`; derive `Admin` only from an active `admin_users` row. Return live counts from SQL and update only full name, email, phone, location, and avatar URL.

- [ ] **Step 4: Configure Swagger JWT security and endpoint metadata**

In `Program.cs`, add a Bearer security definition/requirement. Add explicit tags, summaries, descriptions, response types, and status codes to auth/profile actions. Preserve CORS for `http://localhost:5173` and `Authorization`.

- [ ] **Step 5: Run the focused tests and Swagger document test**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter "FullyQualifiedName~AuthenticationTests|FullyQualifiedName~ProfileTests"`

Expected: PASS with 401 for invalid credentials, 409 for duplicate email, and the JWT security scheme plus `Authentication`/`Profile` tags in the OpenAPI document.

### Task 3: Implement listings and favorites

**Files:**
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/ListingRequest.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/ListingResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/FavoriteResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/Services/ListingService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Services/FavoriteService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Endpoints/ListingEndpoints.cs`
- Create: `dotnet8minimal/demo-webapi-api/Endpoints/FavoriteEndpoints.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Endpoints/ApiEndpoints.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/ListingTests.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/FavoriteTests.cs`

**Interfaces:**
- Consumes: Authenticated user ID from JWT claims and `AppDbContext` entities from Task 1.
- Produces: `GET /api/listings?category=&search=&location=` returns `IReadOnlyList<ListingResponse>`; `GET /api/listings/{id}` returns `ListingResponse`.
- Produces: authenticated `POST /api/listings`, `PUT /api/listings/{id}`, `DELETE /api/listings/{id}`; `GET /api/favorites`, `POST /api/favorites/{listingId}`, and `DELETE /api/favorites/{listingId}`.
- `ListingResponse` contains `id`, `title`, `description`, `category`, `price`, `pricePeriod`, `image`, `images`, `location`, and `available`.

- [ ] **Step 1: Write failing listing/favorite tests**

Add `ListingListFiltersByCategorySearchAndLocation`, `ListingDetailReturnsImagesAndLocation`, `ListingCreateUsesAuthenticatedOwner`, `ListingEndpointsRejectMutationByNonOwner`, `FavoritePostIsIdempotent`, and `FavoriteDeleteOnlyRemovesCurrentUsersRow`. Assert search matches linked city/state case-insensitively.

- [ ] **Step 2: Run the focused tests and verify they fail**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter "FullyQualifiedName~ListingTests|FullyQualifiedName~FavoriteTests"`

Expected: FAIL because only placeholder admin/root endpoints exist.

- [ ] **Step 3: Implement listing and favorite services/routes**

Map the legacy `items`, categories, images, item locations, and locations data into stable response DTOs. Derive `owner_user_id` from the principal, never the request. Require owner match on mutation; preserve legacy administrator-owned records. Make favorite POST idempotent against the composite key and ensure favorite counts query persisted rows.

- [ ] **Step 4: Add OpenAPI metadata and run focused tests**

Add `Listings` and `Favorites` tags plus request/response/status metadata to every route.

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter "FullyQualifiedName~ListingTests|FullyQualifiedName~FavoriteTests"`

Expected: PASS; duplicate favorite requests do not create duplicate rows.

### Task 4: Implement atomic rental checkout, cancellation, and admin metrics

**Files:**
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/CreateRentalRequest.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Incomings/CancelRentalRequest.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/RentalResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/DTOs/Outcomings/AdminDashboardResponse.cs`
- Create: `dotnet8minimal/demo-webapi-api/Services/RentalService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Services/AdminDashboardService.cs`
- Create: `dotnet8minimal/demo-webapi-api/Endpoints/RentalEndpoints.cs`
- Modify: `dotnet8minimal/demo-webapi-api/Endpoints/ApiEndpoints.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/RentalTests.cs`
- Create: `dotnet8minimal/demo-webapi-api.Tests/AdminDashboardTests.cs`

**Interfaces:**
- Consumes: `ListingResponse` data and authenticated user ID from Tasks 2–3.
- Produces: `POST /api/rentals` accepts `{ paymentMethod, items: [{ itemId, startDate, endDate }] }` and returns persisted `RentalResponse[]` including status and server-calculated price breakdown.
- Produces: `GET /api/rentals/my`, `POST /api/rentals/{id}/cancel` with optional `{ reason }`, and Admin-only `GET /api/admin/dashboard`.
- `RentalResponse` includes `id`, `itemId`, `title`, `image`, `startDate`, `endDate`, `status`, `paymentMethod`, `subtotal`, `serviceFee`, `damageInsurance`, and `total`.
- `AdminDashboardResponse` includes `totalUsers`, `totalListings`, `activeRentals`, and `totalRevenue`.

- [ ] **Step 1: Write failing checkout, cancellation, and admin tests**

Add `CheckoutCalculatesExactFeesForAllPaymentMethods`, `CheckoutCreatesPendingPaymentRecordAndDoesNotIncreaseRevenue`, `CheckoutRejectsUnsupportedMethodsAndInvalidDates`, `OverlappingBookingsConflictButAdjacentDatesSucceed`, `MultiItemCheckoutIsAtomic`, `CanceledBookingDoesNotBlockAvailability`, `CancelRejectsAnotherRenterAndActiveStatus`, and `DashboardRequiresAdminAndUsesConfirmedStatuses`. Assert the exact six revenue statuses from Global Constraints count case-insensitively; pending does not count; only booking status `active` counts as active.

- [ ] **Step 2: Run the focused tests and verify they fail**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj --filter "FullyQualifiedName~RentalTests|FullyQualifiedName~AdminDashboardTests"`

Expected: FAIL because rental and dashboard endpoints are not implemented.

- [ ] **Step 3: Implement atomic booking and cancellation**

Use a serializable transaction for all cart items. Reject duplicate item IDs, invalid/expired dates, blocked dates, inactive listings, and overlaps with `submitted`, `under_review`, `ready`, or `active` orders. Create each booking with `submitted`, calculate prices from current SQL listing prices, and create its associated pending `RentalPayment` row; no payment is charged. Cancel only the authenticated renter's `submitted`, `under_review`, or `ready` order.

- [ ] **Step 4: Implement the admin-only dashboard and feature metadata**

Require the `AdminOnly` policy. Count users/listings from legacy tables, active rentals only where status is `active`, and revenue only from the six confirmed settled payment statuses. Add `Rentals` and `Administration` OpenAPI tags, summaries, descriptions, and response metadata.

- [ ] **Step 5: Run focused API tests and full backend verification**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj`

Run: `dotnet build .\demo-webapi-api\demo-webapi-api.csproj`

Run: `dotnet ef migrations script --idempotent --project .\demo-webapi-api\demo-webapi-api.csproj`

Expected: all tests/build pass; generated SQL is additive and contains no legacy table drops/creates. Do not execute `database update` against the live database.

### Task 5: Verify API startup, migration SQL, and Swagger handoff

**Files:**
- Modify: `dotnet8minimal/demo-webapi-api.Tests/SwaggerTests.cs`

**Interfaces:**
- Consumes: all documented routes from Tasks 2–4.
- Produces: Swagger UI at `http://localhost:5089/swagger/index.html`; Bearer `Authorize` applies to protected operations; CORS permits `http://localhost:5173`.

- [ ] **Step 1: Add the final OpenAPI tag assertion**

In `SwaggerTests`, add `SwaggerContainsAllFeatureTags` after Tasks 3–4 to assert all six tags; the Bearer definition and CORS preflight are already covered by Task 2.

- [ ] **Step 2: Run the full API suite and inspect migration SQL**

Run: `dotnet test .\demo-webapi-api.Tests\demo-webapi-api.Tests.csproj`

Run: `dotnet build .\demo-webapi-api\demo-webapi-api.csproj`

Run: `dotnet ef migrations script --idempotent --project .\demo-webapi-api\demo-webapi-api.csproj`

Expected: tests/build pass; generated SQL is additive and contains no legacy table drops/creates; Swagger includes `Authentication`, `Profile`, `Listings`, `Favorites`, `Rentals`, and `Administration`.

- [ ] **Step 3: Provide the owner-run commands and smoke checklist**

First verify SQL Server is reachable from SSMS 19 by connecting to the configured instance with Windows Authentication and running `SELECT 1`. The implementation generates and reviews the migration files. After backing up the database and reviewing the generated migration script, run from `dotnet8minimal\demo-webapi-api`:

```powershell
dotnet ef database update
dotnet watch --launch-profile http
```

For reference, the migration-generation commands used by the implementation are `dotnet ef migrations add RentifyLegacySchemaBaseline` followed by `dotnet ef migrations add AddRentifyMarketplaceColumns`; do not rerun them when those migration files already exist.
In a second terminal at the repository root, run `npm run dev --workspace rentify-frontend` (Vite defaults to port 5173). Smoke-test Swagger in order: register, login, Authorize, list listings, add a favorite, submit a rental, then GET `/api/auth/me` and verify SQL-backed counts.
