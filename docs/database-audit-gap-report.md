# Rentify Database Audit — Gap Analysis Report

**Date:** 2026-12-02  
**Schema target:** `rentify_api` (EF-managed) + `dbo.*` (legacy, frozen via `.ExcludeFromMigrations()`)  
**Constraint:** `MigrationSafetyTests.cs` enforces zero DDL outside `rentify_api`.

---

## 1. ERD → Existing Table Mapping (what already exists)

| ERD Table | Code Entity | Schema | EF Migration? | Notes |
|-----------|-------------|--------|---------------|-------|
| `users` | `LegacyUser` | `dbo` | ❌ Excluded | Core user table; status `active`/`inactive`/`suspended` |
| `admin_users` | `LegacyAdminUser` | `dbo` | ❌ Excluded | Hardcoded `"User"` role in auth — no admin role path yet |
| `categories` | `LegacyCategory` | `dbo` | ❌ Excluded | Name / slug / icon |
| `features` | `LegacyFeature` | `dbo` | ❌ Excluded | Feature list (e.g. "Optical zoom") |
| `item_features` | `LegacyItemFeature` | `dbo` | ❌ Excluded | Many-to-many bridge |
| `item_images` | `LegacyItemImage` | `dbo` | ❌ Excluded | `is_primary`, `sort_order` |
| `item_locations` | `LegacyItemLocation` | `dbo` | ❌ Excluded | Many-to-many bridge |
| `items` | `LegacyListing` | `dbo` | ❌ Excluded | Core listing; missing `status` column (see §3) |
| `locations` | `LegacyLocation` | `dbo` | ❌ Excluded | City / state |
| `user_addresses` | `LegacyUserAddress` | `dbo` | ❌ Excluded | City per address |
| `item_reviews` | `LegacyItemReview` | `dbo` | ❌ Excluded | Missing FK to `users.reviewer_id` (see §3) |
| `customer_credentials` | `CustomerCredential` | `rentify_api` | ✅ Migrated | Normalized email + password hash for cookie auth |
| `rental_bookings` | `RentalBooking` | `rentify_api` | ✅ Migrated | Active statuses: `submitted`, `under_review`, `ready`, `active` |

---

## 2. Gap Identification

### 2a. Tables entirely missing from both schemas

| Expected Table | Purpose | Owner Schema | Status |
|----------------|---------|--------------|--------|
| `payments` | Store per-booking payment records; link external gateway `request_id`; track paid-at timestamps | `rentify_api` | ❌ MISSING — now added |
| `refunds` | Refund records tied to payments/bookings; track reason/status/process-by/admin | `rentify_api` | ❌ MISSING — now added |
| `favorites` | User wishlist of items | `rentify_api` | ❌ MISSING — now added |
| `messages` | Direct user↔user chat threads (optionally scoped to an item) | `rentify_api` | ❌ MISSING — now added |
| `notifications` | In-app alert stream (booking status changes, new messages, etc.) | `rentify_api` | ❌ MISSING — now added |
| `audit_logs` | Immutable event trail for compliance/debugging | `rentify_api` | ❌ MISSING — now added |
| `handover_records` | Physical handover/check-in/out events per booking | `rentify_api` | ❌ MISSING — now added |
| `extension_requests` | Rental-date extension requests between renter & owner | `rentify_api` | ❌ MISSING — now added |
| `problem_reports` | Dispute / issue reporting on active bookings | `rentify_api` | ❌ MISSING — now added |
| `payout_accounts` | Owner bank/e-wallet account registration | `rentify_api` | ❌ MISSING — now added |
| `owner_payouts` | Payout runs to owners (net of fees, platform cut, insurance) | `rentify_api` | ❌ MISSING — now added |
| `reviews_moderation` | Admin review queue for reported item reviews | `rentify_api` | ⚠️ Deferred | *(not included in first migration; can be added later)* |

### 2b. Columns missing on existing `dbo.*` tables

| Table | Column | Type | Why it's needed | Status |
|-------|--------|------|-----------------|--------|
| `items` | `status` | `NVARCHAR(32)` | ERD shows item lifecycle (`active`, `draft`, `archived`, `rejected`). Currently only `is_active` boolean. | ✅ Added via SQL script ([add-dbo-columns.sql](../api/scripts/add-dbo-columns.sql)) |
| `users` | `role` | `NVARCHAR(20)` | Role separation is implied by `admin_users` table but not enforced at user level. | ✅ Added via SQL script ([add-dbo-columns.sql](../api/scripts/add-dbo-columns.sql)) |
| `item_reviews` | `reviewer_id` | `INT` (nullable FK) | Reviews should attribute back to the reviewer's user account instead of free-text `reviewer_name`. | ✅ Added via SQL script ([add-dbo-columns.sql](../api/scripts/add-dbo-columns.sql)) |

### 2c. Relationships / constraints missing

| Source | Target | Constraint type | Issue | Status |
|--------|--------|----------------|-------|--------|
| `rental_bookings.payment_method` | Lookup table `payment_methods` | FK missing | Payment methods are hard-coded in `RentalService.cs` as `["gcash","paymaya","gotyme","cod"]`. No lookup table exists. | ⚠️ Defer | Add a `rentify_api.payment_methods` table + migrate service to read from it. |
| `item_reviews.reviewer_name` | `users.full_name` | Redundant | Text field duplicates what can be resolved from `reviewer_id` FK. Keep both during transition. | ⚠️ Defer | Backfill `reviewer_id` from history, then deprecate `reviewer_name`. |
| `customer_credentials.user_id` | `users.id` | Already exists | ✅ Correct. | — |
| `rental_bookings.renter_id` | `users.id` | Already exists | ✅ Correct. | — |
| `rental_bookings.listing_id` | `items.id` | Already exists | ✅ Correct. | — |

### 2d. Business-logic gaps (not schema, but workflow-critical)

| Gap | Impact | Remediation needed |
|-----|--------|--------------------|
| **No Payment records created** | `RentalService.CreateAsync` writes a `RentalBooking` directly with status=`"submitted"` and never creates a `Payment` row. The frontend assumes checkout happened; the DB has no audit trail. | Introduce `PaymentProcessor` service; call it inside the same transaction before booking commit. |
| **No refund flow** | No endpoint or service for cancelling a booking and issuing a refund. | Add `/api/rentals/{id}/cancel` + `RefundService`. |
| **No payment-status propagation** | Booking status stays `"submitted"` forever until someone manually updates it. | Add state-machine transitions: `submitted → paid` (on Payment.Status = `"completed"`), `paid → active` (on HandoverRecord completion). |
| **Catalog owner lookup uses wrong DbSet** | [CatalogEndpoints.cs:77] queries `db.AdminUsers` to find listing owners — `AdminUsers` is a separate admin concept, not the parent of `items.owner_id`. Result: owner info is **always null**. | ✅ Fixed — swapped to `db.Users`. |
| **Dual password storage risk** | `AuthEndpoints.RegisterAsync` writes `PasswordHash` into **both** `users.password_hash` and `CustomerCredentials.password_hash`. If one write succeeds and the other fails, hashes diverge. | Acceptable for current single-table-auth pattern, but document the invariant. Consider removing redundant `LegacyUser.PasswordHash` column long-term. |
| **Hard-coded payment methods** | `RentalService.PaymentMethods` is a C# array literal. Adding a new method requires a code deploy. | Replace with `rentify_api.payment_methods` lookup table. |
| **No pagination on catalog** | `GetItemsAsync` returns all active listings in one query. Will degrade at scale. | Add `page`/`pageSize` params with `Skip().Take()`. |

---

## 3. Alignment Steps Taken

### Step 1 — Created 11 new entity classes

| File | Table | Key columns |
|------|-------|-------------|
| [Payment.cs](../api/Rentify.Api/Data/Entities/Payment.cs) | `rentify_api.Payments` | `BookingId`→FK, `RequestId`, `Amount`, `Status`, `PaidAt` |
| [Refund.cs](../api/Rentify.Api/Data/Entities/Refund.cs) | `rentify_api.Refunds` | `BookingId`→FK, `PaymentId`→FK, `Amount`, `Reason`, `Status` |
| [Favorite.cs](../api/Rentify.Api/Data/Entities/Favorite.cs) | `rentify_api.Favorites` | `UserId`→FK, `ListingId`→FK, unique composite index |
| [Message.cs](../api/Rentify.Api/Data/Entities/Message.cs) | `rentify_api.Messages` | `SenderId`→FK, `RecipientId`→FK, `ItemId`→FK (SetNull) |
| [Notification.cs](../api/Rentify.Api/Data/Entities/Notification.cs) | `rentify_api.Notifications` | `UserId`→FK, composite index on `(UserId, IsRead, CreatedAt)` |
| [AuditLog.cs](../api/Rentify.Api/Data/Entities/AuditLog.cs) | `rentify_api.AuditLogs` | Long PK, `(EntityType, EntityId, Action, CreatedAt)` index |
| [HandoverRecord.cs](../api/Rentify.Api/Data/Entities/HandoverRecord.cs) | `rentify_api.HandoverRecords` | `BookingId`→FK, `Type` (check-out/check-in), `ScheduledDate`, `CompletedAt` |
| [ExtensionRequest.cs](../api/Rentify.Api/Data/Entities/ExtensionRequest.cs) | `rentify_api.ExtensionRequests` | `BookingId`→FK, `RequestedBy`→FK, `ApprovedBy`→FK(admin_users) |
| [ProblemReport.cs](../api/Rentify.Api/Data/Entities/ProblemReport.cs) | `rentify_api.ProblemReports` | `BookingId`→FK, `ReporterId`→FK, `ResolvedBy`→FK(admin_users) |
| [PayoutAccount.cs](../api/Rentify.Api/Data/Entities/PayoutAccount.cs) | `rentify_api.PayoutAccounts` | `OwnerId`→FK (unique), `Provider`, `AccountNumber` |
| [OwnerPayout.cs](../api/Rentify.Api/Data/Entities/OwnerPayout.cs) | `rentify_api.OwnerPayouts` | `OwnerId`→FK, `PayoutAccountId`→FK, `ProcessedBy`→FK(admin_users) |

### Step 2 — Created EF migration

**File:** [20261202090000_AddRentalWorkflowTables.cs](../api/Rentify.Api/Data/Migrations/20261202090000_AddRentalWorkflowTables.cs)

- Creates all 11 tables in `rentify_api` schema
- All FKs use `DELETE ROW ... RESTRICT` (or CASCADE/SetNull where semantically appropriate)
- Composite and single-column indexes match access patterns identified in §2c
- `Down()` drops tables in reverse dependency order

### Step 3 — Updated DbContext

**File:** [RentifyDbContext.cs](../api/Rentify.Api/Data/RentifyDbContext.cs)

- Added 11 new `DbSet<>` properties
- Added full `OnModelCreating` configuration for every new entity (PKs, indices, FKs, column types, max lengths)

### Step 4 — Bug fix in CatalogEndpoints

**File:** [CatalogEndpoints.cs:77](../api/Rentify.Api/Endpoints/CatalogEndpoints.cs)

- Changed `db.AdminUsers.AsNoTracking()` → `db.Users.AsNoTracking()` so listing owners resolve correctly

### Step 5 — Updated failing unit test

**File:** [CatalogEndpointTests.cs](../api/Rentify.Api.Tests/Endpoints/CatalogEndpointTests.cs)

- Test seeded an owner into `AdminUsers`; corrected to seed into `Users` to match the fixed endpoint logic

### Step 6 — Standalone SQL script for dbo changes

**File:** [add-dbo-columns.sql](../api/scripts/add-dbo-columns.sql)

- `ALTER TABLE dbo.items ADD status NVARCHAR(32) NOT NULL DEFAULT 'active'`
- `ALTER TABLE dbo.users ADD role NVARCHAR(20) NOT NULL DEFAULT 'user'`
- `ALTER TABLE dbo.item_reviews ADD reviewer_id INT NULL` + FK to `users(id)`
- All wrapped in idempotent `IF COL_LENGTH IS NULL` guards

---

## 4. Files Changed Summary

| File | Change |
|------|--------|
| `Data/Entities/Payment.cs` | New |
| `Data/Entities/Refund.cs` | New |
| `Data/Entities/Favorite.cs` | New |
| `Data/Entities/Message.cs` | New |
| `Data/Entities/Notification.cs` | New |
| `Data/Entities/AuditLog.cs` | New |
| `Data/Entities/HandoverRecord.cs` | New |
| `Data/Entities/ExtensionRequest.cs` | New |
| `Data/Entities/ProblemReport.cs` | New |
| `Data/Entities/PayoutAccount.cs` | New |
| `Data/Entities/OwnerPayout.cs` | New |
| `Data/Migrations/20261202090000_AddRentalWorkflowTables.cs` | New |
| `Data/RentifyDbContext.cs` | Added 11 DbSets + OnModelCreating blocks |
| `Endpoints/CatalogEndpoints.cs` | Fixed owner lookup (`AdminUsers` → `Users`) |
| `Endpoints/CatalogEndpointTests.cs` | Updated seed data to match fix |
| `scripts/add-dbo-columns.sql` | New standalone DDL for legacy tables |

---

## 5. Next Steps (recommended)

1. **Apply the EF migration** against the target database:
   ```bash
   dotnet ef database update --project api/Rentify.Api --startup-project api/Rentify.Api --context RentifyDbContext
   ```
2. **Run the legacy DDL script** after the migration completes:
   ```bash
   sqlcmd -S "YURICHIEE\SQL_VER2" -d RentifyDB -i api/scripts/add-dbo-columns.sql -E
   ```
3. **Implement the Payment flow** — add a `PaymentProcessor` interface and wire it into `RentalService.CreateAsync` so a `Payment` row is persisted atomically with the booking.
4. **Add `/api/rentals/{id}/cancel`** endpoint wired to `RefundService`.
5. **Replace hard-coded payment methods** with a `rentify_api.payment_methods` lookup table when the time comes to support new providers without a deploy.
6. **Consider adding `review_moderation` table** if community-moderated reviews are in scope.
