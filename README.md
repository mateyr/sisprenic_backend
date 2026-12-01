# SISPRENIC — Backend

REST API for **SISPRENIC**, a loan management system for small lenders: clients, loans, payments, interest tracking and PDF loan contracts.

Built with **.NET 10 Minimal APIs**, **PostgreSQL** and **ASP.NET Core Identity**, deployed on Railway.

- **Live demo:** https://sisprenic.mateyr.com — the demo credentials are pre-filled on the login page (`demo` / `Demo123!`)
- **Frontend repository:** [sisprenic_frontend](https://github.com/mateyr/sisprenic_frontend)

> The demo runs on a serverless plan that sleeps when idle. The first request after a period of inactivity can take a few seconds while the service wakes up.

---

## Features

- **Clients** — create, edit and soft-delete borrowers, with a unique national ID per active client.
- **Loans** — principal, monthly interest rate and term; status is derived from the payment history (`Active` / `Paid`).
- **Payments** — interest and principal applied with explicit allocation rules and user-facing messages when amounts are redistributed.
- **Loan summary** — outstanding principal, interest due for the current cycle, overdue interest and next payment date, computed on every read.
- **PDF contracts** — generated from Razor templates and rendered with headless Chromium (Playwright).
- **Permission-based access** — every endpoint requires a specific permission claim; the navigation menu is built server-side from the user's permissions.
- **Demo account** — optional, configuration-driven user restricted to the finished modules.

## Architecture

```mermaid
flowchart LR
    B[Browser] -->|HTTPS| V[Vercel<br/>React SPA]
    V -->|/api/* rewrite| A[Railway<br/>.NET 10 API]
    A --> P[(Railway<br/>PostgreSQL)]
    A --> C[Headless Chromium<br/>PDF rendering]
```

The frontend proxies `/api/*` to the API through a Vercel rewrite, so the browser sees a single origin. The authentication cookie is first-party, and production needs no CORS configuration.

### Solution layout

```
Sisprenic.Api/            ASP.NET Core Minimal API (host, modules, persistence)
  Modules/                One folder per feature, one folder per endpoint
    Clients/  Loans/  Payments/  Auth/  Users/
  Authorization/          Permission constants and dynamic policy provider
  Database/               DbContext, migrations, seeders
  Common/                 Response envelope, error handling, Optional<T>
Sisprenic.Domain/         Entities and enums, no infrastructure dependencies
Sisprenic.Reports/        Razor templates + Playwright PDF renderer
Sisprenic.UnitTests/      xUnit v3 tests for the loan and payment rules
```

The API is organized as **vertical slices**: each endpoint (`Loans/CreateLoan`, `Payments/DeletePayment`, ...) owns its request, validator, handler and mapping. Shared business rules such as the loan summary and status resolution live in `Modules/Loans/Shared`.

## Technical highlights

**Authentication and authorization**
- ASP.NET Core Identity with an `HttpOnly`, `Secure` cookie. No tokens are stored in the browser.
- A custom `IAuthorizationPolicyProvider` turns each permission (`loans:create`, `payments:delete`, ...) into a policy on demand, and throws on any permission name that is not declared, so a typo in `RequireAuthorization(...)` cannot silently leave an endpoint misconfigured.
- Rate limiting: global fixed window, a stricter sliding window on login and a dedicated limit for PDF generation.

**Business rules**
- Interest accrues monthly on the principal outstanding at the start of each cycle; principal paid in a cycle reduces interest from the next cycle on.
- A payment is applied to outstanding interest first, any surplus goes to principal, and amounts above the total debt are not recorded. The API returns messages explaining each redistribution.
- Balances are recalculated from payments on every read instead of being stored, so editing or deleting a payment can never leave a stale balance.
- Payment creation takes a pessimistic row lock on the loan (`SELECT ... FOR UPDATE`) inside a transaction to prevent concurrent double-application.

**Data and API design**
- PostgreSQL with EF Core 10, snake_case naming, check constraints and soft delete through global query filters.
- `PATCH` endpoints use an `Optional<T>` type to distinguish "field not sent" from "field explicitly set to null".
- Errors follow RFC 7807 Problem Details. A global exception handler logs the full exception and hides internals outside Development.
- Structured logging with Serilog (compact JSON in production) and a `/health` endpoint backed by a database check.

**PDF generation**
- Razor views are rendered to HTML with `Razor.Templating.Core` and printed to PDF by a single shared Chromium instance. The instance relaunches itself if the browser process dies.

## Tech stack

| Area | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core Minimal APIs |
| Data | PostgreSQL, Entity Framework Core 10 (Npgsql) |
| Auth | ASP.NET Core Identity (cookie), claims-based permissions |
| Validation | FluentValidation |
| Reports | Razor.Templating.Core, Microsoft.Playwright (Chromium) |
| Logging | Serilog |
| Testing | xUnit v3, EF Core InMemory |
| Infrastructure | Docker, Railway |

## Getting started

### Prerequisites

- .NET 10 SDK
- PostgreSQL 17+ (or Docker)

### Configuration

Secrets are kept in [.NET user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), never in files:

```bash
cd Sisprenic.Api
dotnet user-secrets set "ConnectionStrings:Sisprenic" "Host=localhost;Port=5432;Database=sisprenic;Username=postgres;Password=<password>"
dotnet user-secrets set "AdminUser:Email" "admin@example.com"
dotnet user-secrets set "AdminUser:Password" "<strong password>"

# Optional demo account
dotnet user-secrets set "DemoUser:UserName" "demo"
dotnet user-secrets set "DemoUser:Email" "demo@example.com"
dotnet user-secrets set "DemoUser:Password" "<password>"
```

The application refuses to start if a required value is missing.

### Run with the .NET CLI

```bash
dotnet run --project Sisprenic.Api
```

In Development the API applies migrations and seeds the users on startup, and serves Swagger UI at http://localhost:5162. To install the Chromium build used for PDFs, run once after building:

```bash
pwsh Sisprenic.Reports/bin/Debug/net10.0/playwright.ps1 install chromium
```

### Run with Docker Compose

Runs the API (same image as production) together with PostgreSQL, reusing your user secrets:

```bash
docker compose up --build
```

API: http://localhost:8080 — database exposed on port 5433.

## Tests

```bash
dotnet test
```

The suite covers the loan summary calculation (interest cycles, partial and overdue interest, principal reductions) and the payment allocation and deletion rules, including status transitions between `Active` and `Paid`.

## Deployment

The API is deployed on Railway from this repository's `main` branch:

- Built from `Sisprenic.Api/Dockerfile`. The runtime image installs Chromium through the Playwright driver bundled in the publish output, and runs as a non-root user.
- **Pre-deploy step:** `dotnet Sisprenic.Api.dll --migrate` applies EF Core migrations and seeds users, then exits. A failure aborts the deploy, and the web process never migrates on startup.
- Health check on `/health`; configuration is provided through Railway environment variables using the `Section__Key` convention.

## API overview

All routes are under `/api` and require an authenticated session unless noted.

| Resource | Endpoints |
|---|---|
| Auth | `POST /auth/login` (anonymous), `POST /auth/logout`, `POST /auth/register` |
| Users | `GET /users/me` — profile, permissions and menu |
| Clients | `GET /clients`, `GET /clients/{id}`, `POST /clients`, `PATCH /clients/{id}`, `DELETE /clients/{id}` |
| Loans | `GET /loans`, `GET /loans/{id}`, `POST /loans`, `PATCH /loans/{id}`, `DELETE /loans/{id}`, `GET /loans/{id}/payments`, `GET /loans/{id}/contract` (PDF) |
| Payments | `GET /payments`, `GET /payments/{id}`, `POST /payments`, `DELETE /payments/{id}` |

Interactive documentation is available through Swagger UI when running in Development.
