# PaperTrade

**Paper trading simulator for ETFs.** Start with virtual money, buy and sell ETFs, and see how your portfolio would have done, with no real money involved.

**Stack:** Angular · ASP.NET Core (.NET 9) · PostgreSQL · Entity Framework Core · JWT

> Simulated trading for learning and demonstration only. Not financial advice.

## Status

| Part | State |
|---|---|
| Backend foundation: auth (JWT), roles, rate limiting, ProblemDetails errors, health checks, migrations, WebSocket | done |
| Market data: 17 ETFs, weekly adjusted closes since 2000, `/etfs` endpoints | done |
| ETF trading API: buy/sell, portfolio and profit/loss, transaction history, value history | done |
| Time machine: replay the market from a past date (e.g. 2008) week by week | planned |
| Strategy simulator: lump sum vs monthly investing, rebalancing, fee comparison | planned |
| Angular frontend foundation: shell, routing, auth (login/register), error handling | done |
| Angular feature pages: market, portfolio, time machine, strategies, admin | planned |

## Repository structure

```
backend/
  PaperTrade.sln
  PaperTrade.Api/        ASP.NET Core Web API
  PaperTrade.Api.Tests/  xUnit integration and unit tests
  tools/PaperTrade.PriceImporter/  downloads the price seed files
frontend/                Angular app
```

## Running the backend

Requirements: .NET 9 SDK.

```
cd backend/PaperTrade.Api
cp appsettings.ExampleDevelopment.json appsettings.Development.json   # then set Jwt:SecretKey
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile
```

Development uses an in-memory database, so no PostgreSQL is needed. The API listens on `https://localhost:5001`;
Swagger UI is at `https://localhost:5001/swagger`, health check at `/health`.

Build and test (from the repo root; warnings are errors):

```
dotnet build backend/PaperTrade.sln
dotnet test backend/PaperTrade.sln
```

## Running the frontend

Requirements: Node 24.

```
cd frontend
npm install
npx ng serve                   # http://localhost:4200, calls the API on https://localhost:5001
npx ng build
npx ng test --watch=false
```

TypeScript API types are generated from the backend's Swagger document. With the backend running:

```
cd frontend && npm run api:generate   # writes src/app/core/api/schema.d.ts
```

## Price data

Weekly adjusted closes (dividends reinvested) for 17 ETFs come from the Yahoo Finance chart API. They are
downloaded once into `backend/PaperTrade.Api/Data/Seed/` (`etfs.json` + `prices/{SYMBOL}.csv`, committed) and
loaded into the database at startup; the running app never calls Yahoo. To refresh the files:

```
dotnet run --project backend/tools/PaperTrade.PriceImporter -- [--out <seedDir>] [SYMBOL ...]
```

If antivirus software blocks the freshly built `.exe` from overwriting files (Avast's Ransomware Shield does),
run the DLL through the dotnet host instead:
`dotnet build backend/tools/PaperTrade.PriceImporter && dotnet backend/tools/PaperTrade.PriceImporter/bin/Debug/net9.0/PaperTrade.PriceImporter.dll`.
Restart the API afterwards: it adds only weeks newer than those already stored.

## Configuration

`appsettings.Development.json` and `appsettings.Production.json` are not in git because they hold secrets.
Copy the `appsettings.Example*.json` files and fill them in, or use user-secrets / environment variables
(`Jwt__SecretKey`, `ConnectionStrings__PostgresConnection`, ...).

| Setting | Where | Notes |
|---|---|---|
| `UseInMemory` | per environment | `true`: in-memory database, `false`: PostgreSQL |
| `Jwt:SecretKey` | secret | at least 32 bytes; the app does not start without it |
| `Jwt:Issuer`, `Jwt:Audience` | `appsettings.json` | tokens with other values are rejected |
| `Jwt:ExpiryHours` | optional | default 24 |
| `ConnectionStrings:PostgresConnection` | secret | only when `UseInMemory` is `false` |
| `Cors:AllowedOrigins` | per environment | frontend URLs; in Development an empty list allows any origin |
| `RateLimiting:AuthPermitsPerMinute` | optional | login/register requests per IP per minute, default 10 |
| `SeedAdmin:Email`, `SeedAdmin:Password`, `SeedAdmin:Username` | secret, optional | creates (or promotes) an Admin user at startup |

## Database

All tables start with `papertrade_` and use snake_case columns, so the app can share a PostgreSQL database
with other projects. EF Core's migration history is kept in `papertrade_ef_migrations_history`.

Migrations are in `backend/PaperTrade.Api/Migrations/` and are not applied automatically. The EF tools always
target PostgreSQL through `Data/DesignTimeDbContextFactory.cs`, whatever `UseInMemory` says. From
`backend/PaperTrade.Api`:

```
dotnet ef migrations add <Name>                               # after changing a model
dotnet ef migrations script --idempotent -o migrate.sql       # review or ship the SQL
dotnet ef database update --connection "<connection string>"  # apply to a database
```

A throwaway local PostgreSQL: `docker run --rm -d --name papertrade-pg -e POSTGRES_PASSWORD=dev -p 5433:5432 postgres:17`
(`Host=localhost;Port=5433;Database=papertrade;Username=postgres;Password=dev`, create the database first).

## API errors

All error responses use the standard ProblemDetails format (`application/problem+json`):
`{ "title": "...", "status": 400, ... }`. Validation errors also have an `errors` object with messages per field,
for example `{ "errors": { "Email": ["Email is already registered."] } }`.
