# Rentify

Rentify is a mobile-first rental marketplace built with JavaScript, React, and Vite.

## Project layout

- `frontend/` contains the React/Vite application, static assets, and its package manifest.
- The root package manifest manages the frontend workspace and provides frontend development commands.

## Run locally

### Frontend demo

```bash
npm install
npm run dev
```

The frontend runs on port `5173` (`http://localhost:5173`). In development it defaults to browser-local demo data. To change the frontend port, update `server.port` and `preview.port` in `frontend/vite.config.js`. The Vite dev and preview servers bind to all network interfaces so other devices on your private network can use `http://<computer-LAN-IP>:5173`.

For frontend walkthroughs, demo sign-in accepts any valid email and non-empty password. Registrations, favorites, and reservations are simulated and stored only in this browser.

### Live API development

The API requires the existing Rentify SQL Server schema, including the legacy `dbo.users` and `dbo.items` tables. The API-owned authentication and booking tables are isolated in the `rentify_api` schema. The initial migration has **not** been applied automatically.

1. Install the .NET 10 SDK and configure a local SQL Server connection using .NET user-secrets (from the repository root):

   ```powershell
   dotnet user-secrets init --project api/Rentify.Api
   dotnet user-secrets set "ConnectionStrings:Rentify" "Server=localhost;Database=RentifyDB;Trusted_Connection=True;TrustServerCertificate=True" --project api/Rentify.Api
   ```

   Replace the example connection string with the intended local database. Do not put credentials in source files or commit them. For other environments, supply `ConnectionStrings__Rentify` as an environment variable or use a secret manager.

2. Start the API and frontend in separate terminals:

   ```powershell
   dotnet run --project api/Rentify.Api --launch-profile Rentify.Api
   ```

   ```powershell
   $env:VITE_DEMO_MODE = "false"
   npm run dev
   ```

   The API listens at `http://127.0.0.1:5080`; the Vite development server forwards `/api` requests to it. `/health` is database-independent. Live data endpoints require a valid configured database and the expected legacy schema. Omitting `VITE_DEMO_MODE=false` in development intentionally selects demo mode. A production deployment must provide its own same-origin `/api` reverse proxy.

3. Before applying the migration, inspect it and generate its SQL script:

   ```powershell
   dotnet ef migrations script --project api/Rentify.Api --startup-project api/Rentify.Api
   ```

   Confirm the target database, review the script and legacy schema mappings, and take an appropriate backup. The migration must only create API-owned objects under `rentify_api`; do not apply it to a shared or production database without explicit operator approval. If approved for a disposable local database, apply with:

   ```powershell
   dotnet ef database update --project api/Rentify.Api --startup-project api/Rentify.Api
   ```

   The design-time factory has a local `RentifyDB` fallback for EF tooling. Always set `ConnectionStrings__Rentify` to the explicitly intended database before any database-update command.

4. Verify without changing the database:

   ```powershell
   Invoke-RestMethod http://127.0.0.1:5080/health
   dotnet test api/Rentify.Api.Tests/Rentify.Api.Tests.csproj
   npm run lint
   npm run build
   ```

   The SQL concurrency integration test runs only when `RENTIFY_TEST_CONNECTION_STRING` points to a database named exactly `Rentify_Test`; it is skipped otherwise. Do not point it at RentifyDB or another shared database.

Vite may automatically select another available port if 5173 is already occupied. Access from another device requires both devices to be on the same network and Windows Firewall to allow inbound TCP 5173. This is development-server access for a trusted private network, not public internet hosting.

## Nearby rentals

The Nearby page asks for browser location only after the user selects **Use my location**. Coordinates are used for that request only and are not stored. Distances are approximate: the current sample listings contain city names, not item coordinates, so results use listing-city centers and do not reveal owners' locations. Manual search currently supports the catalog cities (San Francisco, Los Angeles, Austin, Seattle, Portland, Brooklyn, Chicago, and Denver) and their common ZIP prefixes. A production location provider can replace this sample-area resolver when its API is available.

## Password recovery

The frontend-only password recovery flow is simulated in the browser. It does not send email or change a real account password.

## Rental helper

The floating Rental helper searches the in-browser sample catalog.


Public internet access is possible by deploying behind a secured public host or using an authenticated tunnel. Do not expose the Vite development server directly to the public internet.
