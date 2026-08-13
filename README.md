# Raw World — Mobile E-Commerce Application

**Student:** Md Allauddin Rakib  
**P-Number:** P2837503  
**Programme:** Computer Science  
**Institution:** De Montfort University / Niels Brock  
**Supervisor:** Eugene Louis Batie Badzongoly  

## Project Structure

```
Allauddin-P2837503/
├── RawWorld.API/          → ASP.NET Core Web API (Backend)
├── RawWorld.App/          → .NET MAUI Android App (Frontend)
├── DatabaseScripts/       → MySQL database schema and seed data
├── RawWorld.slnx          → Visual Studio Solution file
├── .gitignore             → Git ignore rules
└── README.md              → This file
```

## Tech Stack

- **Frontend:** .NET MAUI (Android) with MVVM pattern
- **Backend:** ASP.NET Core Web API with Service Layer pattern
- **Database:** MySQL 8.0 via Entity Framework Core 9.0 + Pomelo provider
- **Authentication:** JWT Bearer tokens + BCrypt password hashing
- **IDE:** Visual Studio 2022
- **Target Framework:** .NET 10 (EF Core packages pinned to 9.0.0)

## Features

Core storefront:
- Product catalog with categories, search, price filtering, sorting and pagination
- Product detail page with an image gallery, star ratings and customer reviews
- Wishlist
- Cart with coupon/discount code support
- Checkout with stock-safe order placement (rejects orders that exceed available stock,
  decrements stock on purchase, restores it on cancellation)
- Order tracking with a status history timeline, plus customer-initiated order cancellation

Admin:
- Product CRUD (including multiple images per product) and category management
- Order status management
- Analytics dashboard: total revenue, orders by status, top-selling products, low-stock alerts

Demo accounts, seeded **only when running in the Development environment**:
- Admin: `admin@rawworld.com` / `Admin@123`
- Customer: `demo@rawworld.com` / `Demo@123`
- Coupon code: `WELCOME10` (10% off orders over £10)

> These are local development logins and are published here deliberately. They are
> never created outside Development — see [Bootstrapping an administrator](#bootstrapping-an-administrator).

## How to Run

### Prerequisites
- Visual Studio 2022 with .NET MAUI workload
- .NET 10 SDK
- MySQL Server 8.0 (legacy authentication mode)
- Android Emulator (Pixel 5 API 36 recommended)

### Backend (RawWorld.API)
1. `appsettings.json` is gitignored (it holds secrets) and is **not** included in the repo.
   Copy the template and fill in real values:
   ```
   cp RawWorld.API/appsettings.Example.json RawWorld.API/appsettings.json
   ```
   Then edit `ConnectionStrings:DefaultConnection` and `Jwt:Key` (see
   [Configuration](#configuration) below). The app fails fast at startup with a clear
   error if either is missing or the JWT key is too short.
2. Run: `dotnet ef database update`
3. Run: `dotnet run`
4. Swagger UI available at `https://localhost:7055/swagger` (Development only — see below)

### Frontend (RawWorld.App)
1. Ensure the API is running
2. Set Android emulator as target device
3. Run from Visual Studio or: `dotnet build -t:Run -f net10.0-android`
4. `ApiService` points at `https://10.0.2.2:7055` (the Android emulator's alias for the
   host machine) in Debug builds and trusts the emulator's self-signed dev certificate.
   Release builds do neither — before shipping, set `Base` in `ApiService.cs` to your
   real deployed API's HTTPS URL, which must have a valid, publicly trusted certificate.

### Database
- Schema is auto-created via EF Core migrations on API startup
- Raw SQL script available in `DatabaseScripts/RawWorld_Schema.sql`
- Development-only admin: `admin@rawworld.com` / `Admin@123`

### Bootstrapping an administrator

Outside Development, no administrator is created unless you supply credentials, and
the sample catalogue is not seeded. Set both of these and restart:

```
Seed__AdminEmail=you@example.com
Seed__AdminPassword=<a password that has never appeared in this repository>
```

If they are absent, the API starts normally, logs a warning and creates no
administrator. This is deliberate: a fresh deployment with no admin is a much better
outcome than one carrying the default password printed above, which anyone reading
this file would know.

### Tests
`RawWorld.API.Tests` covers the business logic that matters most for correctness
(stock-safe checkout under concurrency, coupon validation, category deletion). It runs
against an in-memory Sqlite database, so it needs no MySQL instance:
```
dotnet test RawWorld.API.Tests/RawWorld.API.Tests.csproj
```
(Running `dotnet test` against the whole `RawWorld.API.sln` also tries to build
`RawWorld.App`, which needs the .NET MAUI Android workload and Android SDK — point at the
test project directly if you just want the test suite.)

## Configuration

`RawWorld.API` reads these keys from `appsettings.json`, or the equivalent environment
variables (double underscore replaces `:`), which is the recommended way to supply them
in any real deployment instead of committing a config file:

| Key | Environment variable | Notes |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | MySQL connection string |
| `Jwt:Key` | `Jwt__Key` | Random secret, **at least 32 bytes**. Generate one with `openssl rand -base64 48`. Never reuse the value in `appsettings.Example.json`. |
| `Jwt:Issuer` / `Jwt:Audience` | `Jwt__Issuer` / `Jwt__Audience` | Any stable string identifying this API/app pair |
| `Jwt:ExpiryMinutes` | `Jwt__ExpiryMinutes` | Access token lifetime |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0`, `__1`, ... | Only relevant if a browser-based client is added later — the MAUI app is unaffected by CORS |
| `Seed:AdminEmail` / `Seed:AdminPassword` | `Seed__AdminEmail` / `Seed__AdminPassword` | Required outside Development to create the first administrator |
| `Network:TrustedProxies` | `Network__TrustedProxies__0`, `__1`, ... | IP addresses of reverse proxies in front of the API. Only set this for proxies you control — it makes the API trust their `X-Forwarded-For` header when rate limiting. Leave unset when the API is directly exposed. |

## Production readiness notes

This started as a coursework project and has been hardened towards, but is not a
substitute for, a professional security review. What's already in place:

- **Fail-fast config validation** — the app refuses to start with a missing connection
  string or a weak/missing JWT key, rather than failing confusingly on first request.
- **Environment-gated hosting** — Swagger UI and the developer exception page are
  Development-only; Production gets HSTS, HTTPS redirection, and a generic error
  response that doesn't leak stack traces.
- **Rate limiting** on `/api/auth/*`, partitioned per client IP, to slow down credential
  stuffing / brute force.
- **Concurrency-safe checkout** — stock decrements and coupon redemptions use atomic
  conditional `UPDATE`s inside a transaction, not a read-then-write, so concurrent
  checkouts against the last unit of stock can't oversell. Verified under real concurrent
  load (5 simultaneous checkouts against 3 units of stock: exactly 3 succeeded, final
  stock was exactly 0).
- **Input validation** via DataAnnotations on every request DTO (bounded string lengths,
  price/rating ranges, email format, password minimum length).
- **A real unique index on `Users.Email`** (case-normalized to lowercase), so duplicate
  registrations fail at the database, not just via a racy application-level check.
- **`/health`** endpoint for load balancer / uptime checks.

What a real production rollout should still add on top of this:
- A secrets manager (Azure Key Vault, AWS Secrets Manager, etc.) instead of environment
  variables for `Jwt:Key` and the DB connection string.
- Structured logging/telemetry (Application Insights, Seq, ELK) — currently just console
  logging.
- A CI pipeline that runs `dotnet build`, `dotnet test`, and
  `dotnet ef migrations has-pending-model-changes` on every PR.
- Refresh token revocation on logout, and pruning of expired refresh tokens.
- Payment processing is entirely simulated (`PaymentStatus` is always `"Simulated"`) —
  integrating a real provider (Stripe, PayPal) is a prerequisite for taking real orders.

## GitHub Repository
https://github.com/AllauddinRakib/RawWorld
