# PaperTrade

**Paper trading simulator for ETFs.** Start with virtual money, buy and sell ETFs, and see how your portfolio would have done, with no real money involved.

**Live demo:** https://papertrade-angular-aspnet-frontend.vercel.app

**Stack:** Angular · ASP.NET Core (.NET 9) · PostgreSQL · Entity Framework Core · JWT

> Simulated trading for learning and demonstration only. Not financial advice.

## Features

- **Market:** 44 ETFs (32 US-listed, 12 UCITS funds for EU investors) in US dollars, with a new
  closing price every trading day and history since 2000. Sortable and filterable table, and a detail page with a
  1M/6M/1Y/5Y/10Y/Max price chart and returns.
- **ETF browser:** before buying, search and compare the funds: what each one holds, price chart, returns over 1 to
  10 years, biggest fall and your current position. The time machine shows it as of the simulated week.
- **Help me choose:** answer three questions and get up to three fund mixes, picked by fixed rules from real past prices.
  Shows the biggest past fall of each, lets AI on your own computer explain them, and can buy a mix in the game or
  compare the mixes in the strategy simulator. It does not predict prices.
- **Explain my portfolio:** key risk figures calculated by the app, put into plain words by an AI model on your own
  computer through [Ollama](https://ollama.com). Nothing is sent to an AI service. See
  [Explain my portfolio](#explain-my-portfolio)
- **Live portfolio:** start with $10,000 of virtual cash and buy or sell by shares or by dollar amount, with
  fractional shares and a flat $1 fee per trade. Shows holdings, realized and unrealized profit/loss, the
  gain or loss of the last trading day, dividends, daily value history, allocation, full trade history, and a reset button.
- **Time machine:** start a separate portfolio at a past date (e.g. October 2007, before the 2008 crash) and step
  the market forward by a week, a month, three months or a year, trading as you go. The API never returns
  prices after the simulation's current week.
- **Strategy simulator:** backtest up to four scenarios over any period, for example lump sum vs monthly
  investing, different allocations, rebalancing schedules and fees. Shows a comparison chart and a summary
  table (final value, CAGR, max drawdown, fees).
- **Admin:** user list with delete, price data status per ETF, and a "download new prices" button that updates
  right away from Yahoo Finance (at most once per 10 minutes).

## Status

[![CI](https://github.com/beaverDamDemo/papertrade-angular-aspnet/actions/workflows/ci.yml/badge.svg)](https://github.com/beaverDamDemo/papertrade-angular-aspnet/actions/workflows/ci.yml)

| Part | State |
|---|---|
| Backend foundation: auth (JWT), roles, rate limiting, ProblemDetails errors, health checks, migrations, WebSocket | done |
| Market data: 44 ETFs, weekly adjusted closes since 2000, `/etfs` endpoints | done |
| ETF trading API: buy/sell, portfolio and profit/loss, transaction history, value history | done |
| Time machine: replay the market from a past date week by week | done |
| Strategy simulator: lump sum vs monthly investing, rebalancing, fee comparison | done |
| Angular app: market, portfolio, trade history, time machine, strategies, admin | done |
| CI/CD (GitHub Actions): backend and frontend build and tests, backend deployment | done |
| Deployment (runasp.net + Vercel) | live: [app](https://papertrade-angular-aspnet-frontend.vercel.app), [API health](https://papertrade-angular-aspnet-backend.runasp.net/health) |

## Screenshots

| Market | Portfolio |
|---|---|
| ![Market list](docs/screenshots/market.png) | ![Portfolio page](docs/screenshots/portfolio.png) |

| Time machine | Strategy simulator |
|---|---|
| ![Time machine in October 2009](docs/screenshots/time-machine.png) | ![Strategy simulator form](docs/screenshots/strategies.png) |

## Repository structure

```
backend/
  PaperTrade.sln
  PaperTrade.Api/        ASP.NET Core Web API
  PaperTrade.Api.Tests/  xUnit integration and unit tests
  tools/PaperTrade.PriceImporter/  downloads the price seed files
frontend/                Angular app (vercel.json, scripts/set-api-url.mjs for deployment)
docs/DEPLOYMENT.md       hosting guide and production checklist
.github/workflows/ci.yml CI
```

## Running locally

To try the app, start the backend and the frontend (sections below), open `http://localhost:4200` and create an
account. For the Admin page, set `SeedAdmin:Email` and `SeedAdmin:Password` in `appsettings.Development.json`
and sign in with them.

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

## Explain my portfolio

This also applies to "Explain with AI" on the Help me choose page. The browser talks directly to Ollama on `http://localhost:11434`; the backend is not involved. Without Ollama
both still show the figures and the setup steps.

1. Install Ollama and get a model: `ollama pull gemma4:12b` (tested on an RTX 3060 with 12 GB) or the smaller `qwen3:4b`.
2. A local copy of the app works right away. To use the live site, allow its address, then quit and restart Ollama:
   `setx OLLAMA_ORIGINS "https://papertrade-angular-aspnet-frontend.vercel.app"`. Do not use `*`: that lets every website
   use your Ollama.

The model only gets figures the app calculated, and is told not to give advice. It can still be wrong.

## Price data

The live portfolio and market use real daily closes for 44 ETFs. The API downloads them from Yahoo Finance at startup
and every few hours, and keeps working with the stored prices if a download fails. Dividends of distributing funds are
paid into the cash of everyone who held the fund before the ex-date, before tax. Accumulating funds reinvest them, so
they are already in the price.

The time machine and strategies use weekly adjusted closes (dividends reinvested) since 2000, which also come from the Yahoo Finance chart API. They are
downloaded once into `backend/PaperTrade.Api/Data/Seed/` (`etfs.json` + `prices/{SYMBOL}.csv`, committed) and
loaded into the database at startup. New weeks are added automatically as well. To refresh the files:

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
| `Trading:StartingCash`, `Trading:TradeFee`, `Trading:MaxSimulationsPerUser` | `appsettings.json` | defaults 10000, 1.00, 5 |
| `Trading:DividendsFrom` | optional | first ex-date for which live portfolios are paid dividends, default 2026-12-28 |
| `PriceRefresh:DelaySeconds` | optional | pause between ETFs during a price update, default 1 |
| `PriceRefresh:Automatic`, `PriceRefresh:IntervalHours` | optional | automatic price updates (default on, off in Development) and hours between them, default 4 |

## Deployment

The backend runs on runasp.net (IIS), the frontend on Vercel and the database on Aiven (PostgreSQL). A push to
`master` redeploys both: the backend after CI passes, the frontend directly by Vercel. Database migrations are
applied by hand.

[docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) covers publishing, the settings to configure, production migrations
and a checklist.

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
