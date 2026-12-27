# PaperTrade: build spec for the autonomous agent

This file is the single source of truth for building PaperTrade. It is written so an agent can work through
every milestone **without asking the owner anything**. Read it fully before starting, follow the milestones in
order, and keep the **Progress log** and **Decision log** at the bottom up to date as you go.

---

## 1. Product in one paragraph

PaperTrade is a paper trading simulator for ETFs. A user registers, gets **$10,000 of virtual cash**, and can buy
and sell US-listed ETFs at real historical weekly prices. Three features build on the same price data:

1. **Live portfolio**: trade at the latest price in the database; see holdings, profit/loss and history.
2. **Time machine**: start a separate portfolio at a past date (e.g. January 2008) and step the market forward
   week by week, trading as you go, without being able to see the future.
3. **Strategy simulator**: a stateless backtest comparing lump sum vs monthly investing, rebalancing schedules
   and fees over a chosen period.

It is for learning and demonstration only. No real money, no financial advice: say so in the UI footer.

---

## 2. Fixed decisions (do not revisit)

| Topic | Decision |
|---|---|
| Backend | ASP.NET Core, .NET 9, EF Core 9, existing project `backend/PaperTrade.Api` |
| Database | PostgreSQL in production (Npgsql, snake_case, tables prefixed `papertrade_`); EF in-memory provider in development (`UseInMemory: true`) |
| Frontend | Angular 22 in `frontend/`, standalone components, signals, SCSS, no SSR |
| UI library | Angular Material (already installed, azure/blue theme from `ng add`) |
| Charts | Chart.js 4 through `ng2-charts` 11 |
| API types | Generated from Swagger with `openapi-typescript` (`npm run api:generate`); never hand-write DTO interfaces that exist in the spec |
| Auth | Existing JWT access token. Frontend stores it in **localStorage** (key `papertrade.token`). No refresh tokens |
| Dev connectivity | Frontend calls `https://localhost:5001` directly; CORS allow-list contains `http://localhost:4200` |
| Hosting | Backend on **runasp.net** (Windows/IIS), frontend on **Vercel**. Both are not provisioned yet: prepare config and docs, do not deploy |
| Price data | Real weekly prices downloaded from the Yahoo Finance chart API into CSV files committed to the repo, seeded into the DB at startup; used by the time machine and strategies. Since 2026-12-27 the live portfolio and market use real daily closes, which the API downloads from Yahoo itself every few hours. If Yahoo fails, the app keeps working with the stored prices |
| Currency / money | USD. Starting cash $10,000. Flat fee per trade, configurable, default $1.00. Fractional shares allowed |
| UI language | English only, no i18n setup |
| Todo feature | Delete it completely (controller, model, DTOs, table, migration, tests, frontend references) |
| `PilotTowerWebSocketHandler` | Leave it untouched; it is not part of this spec |
| Git | Commit on `master` after every finished step; `git push origin master` after every finished milestone |

---

## 3. Working rules

### 3.1 Autonomy

- Do not ask the owner questions. When something is ambiguous, pick the simplest option that satisfies this spec,
  write it in the **Decision log** (one line: what, why), and continue.
- If something external blocks a step (network down, Yahoo blocks requests, Docker not running), write it under
  **Blockers** in the Progress log, skip to the next step that does not depend on it, and come back later.
- Never stop with work half done and uncommitted. If you must stop, commit what builds and passes, and write the
  exact next action in the Progress log.

### 3.2 Hard rules

1. **Never invent price data.** Every price in the repo must come from the importer. If download fails, the
   feature waits; no synthetic or "approximate" prices, not even in seed files. Tests may use small made-up
   series **inside test code only**, clearly fake (e.g. symbol `TEST1`, prices 100, 110, 99).
2. **No secrets in git.** `appsettings.Development.json` and `appsettings.Production.json` are gitignored and stay
   that way. Example config files contain placeholders only.
3. **Time machine never leaks the future.** Any endpoint scoped to a simulation must return only prices with
   `date <= simulation.CurrentDate`. Test this explicitly.
4. **Money uses `decimal`**, never `double`/`float`, in C# and is formatted with Angular's currency pipe in the UI.
   Math in TypeScript is display-only; all money calculation happens on the backend.
5. Do not change the database provider, the auth scheme or the table prefix.
6. Stop every process you start (backend, `ng serve`, Docker containers) before finishing a step.
7. Do not add new NuGet/npm dependencies beyond those named in this spec unless truly needed; log any you add in
   the Decision log with the reason.

### 3.3 Definition of done for every step

Run all of these from the repo root; all must pass before committing:

```
dotnet build backend/PaperTrade.sln -warnaserror        # once warnings are clean (see M1)
dotnet test backend/PaperTrade.sln
cd frontend && npx ng build && npx ng test --watch=false
```

Plus, when the step touches the API surface: start the backend, run `npm run api:generate` in `frontend/`,
commit the regenerated `schema.d.ts`, stop the backend. The frontend must compile against the regenerated types.

### 3.4 Commits

- One commit per finished step, imperative subject, e.g. `Add ETF price seeding from CSV`.
- Body: 1–3 lines on what and why if not obvious. End every commit message with
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- After the last step of a milestone: update the Progress log, commit, `git push origin master`.
- Never force-push, never rewrite pushed history, never skip hooks.

### 3.5 Running things locally (Windows, Git Bash)

- Backend: `cd backend/PaperTrade.Api && ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile`
  (the `--environment` flag of `dotnet run` does not take effect here; use the env var). Listens on
  `http://localhost:5000` (redirects to HTTPS) and `https://localhost:5001`. Swagger at `/swagger`.
  Wait for `https://localhost:5001/health` to answer 200 before using it.
- Frontend: `cd frontend && npx ng serve` → `http://localhost:4200`.
- PostgreSQL for migration checks: Docker is available.
  `docker run --rm -d --name papertrade-pg -e POSTGRES_PASSWORD=dev -p 5433:5432 postgres:17`
  then use `Host=localhost;Port=5433;Database=papertrade;Username=postgres;Password=dev`. Remove the container
  afterwards (`docker stop papertrade-pg`).
- `dotnet-ef` 9.0.8 is installed globally.

---

## 4. Current state (starting point)

- `backend/PaperTrade.Api`: JWT auth (`/auth/register`, `/auth/login`, `/auth/profile`), admin-only `/users`,
  roles, rate limiting on auth, ProblemDetails errors, health check at `/health`, Swagger in Development, admin
  seeding from `SeedAdmin` config, one migration `InitialCreate`, leftover Todo feature.
- `UseInMemory` switches between in-memory and PostgreSQL. Migrations currently require flipping it by hand in
  `Program.cs` (fixed in M1).
- No backend test project yet.
- `frontend/`: fresh Angular 22 app with Material, toolbar shell, HttpClient, environments
  (`environment.development.ts` → `https://localhost:5001`, `environment.ts` → `''`), generated
  `src/app/core/api/schema.d.ts` and `api-types.ts` aliases, Vitest with 2 passing tests.
- No CI.

---

## 5. Backend conventions

- **Layout** (inside `PaperTrade.Api`): `Controllers/` thin, `Services/` business logic (interface + class),
  `Models/` EF entities, `Dto/` request/response records, `Data/` DbContext, seeders, `Data/Seed/` CSV and JSON,
  `Options/` typed settings validated on start.
- Controllers: `[ApiController]`, explicit lowercase routes (`[Route("portfolio")]`), `[Authorize]` where needed,
  return DTOs (never entities), async EF calls, `CancellationToken` passed through.
- Errors: use `Problem(...)` / `ValidationProblem(...)` so every error is ProblemDetails. Business-rule failures
  (insufficient cash, unknown symbol, simulation finished) are **400** validation problems with a field key when
  one fits, otherwise a 400 problem with a clear `title`. Not found → 404. Another user's resource → 404 (do not
  reveal existence).
- Current user id: `User.GetUserId()` from `ClaimsPrincipalExtensions`.
- DTOs: C# `record` types with DataAnnotations for validation. Responses use camelCase JSON (default).
- Dates: price weeks are `DateOnly`; timestamps are `DateTime` UTC.
- EF: configure each entity in `OnModelCreating` (or `IEntityTypeConfiguration` classes in `Data/Configurations/`),
  table names `papertrade_<plural_snake>`, `decimal` precision set explicitly:
  - money: `numeric(18,2)`; prices: `numeric(18,4)`; quantities: `numeric(18,6)`.
- Rounding: cash and fees to 2 decimals with `MidpointRounding.AwayFromZero`; quantities to 6 decimals, rounded
  **down** (`Math.Round(x, 6, MidpointRounding.ToZero)`) so a buy never costs more than the cash available.
- Settings: add a `Trading` section bound to `TradingSettings` (`StartingCash` = 10000, `TradeFee` = 1.00,
  `MaxSimulationsPerUser` = 5), validated on start like `JwtSettings`.
- Swagger: make sure enums serialize as strings (`JsonStringEnumConverter`) so generated TS types are unions.
- Keep `Program.cs` readable: move new registrations into extension methods in `Extensions/` if it grows.

## 6. Frontend conventions

- Folder layout under `src/app/`:
  - `core/`: `api/` (generated schema + aliases + one service per backend area), `auth/` (auth service,
    interceptor, guards), `errors/` (ProblemDetails handling), layout shell.
  - `features/<name>/`: routed pages and their components, lazy-loaded via `loadComponent`/`loadChildren`.
  - `shared/`: reusable components (money/percent display, P/L coloured value, chart wrappers, confirm dialog).
- Standalone components only, `ChangeDetectionStrategy.OnPush`, `inject()` instead of constructor injection,
  signals for state (`signal`, `computed`, `resource`/`httpResource` or RxJS + `toSignal`), built-in control flow
  (`@if`, `@for`), typed reactive forms.
- HTTP: services build URLs from `environment.apiUrl`. Response/request types come from `api-types.ts` aliases
  over the generated `schema.d.ts`; add an alias there for every new DTO you use.
- Styling: Material components and theme tokens; SCSS per component; no other CSS framework. Gains shown green,
  losses red, with a +/− sign as well (do not rely on colour alone). Layout must work from 375px wide upwards.
- Formatting: `currency:'USD'` for money, `percent:'1.2-2'` for returns, `number:'1.0-6'` for quantities,
  `date:'mediumDate'` for weeks.
- Charts: `ng2-charts` `BaseChartDirective` with `provideCharts(withDefaultRegisterables())` in `app.config.ts`.
  Wrap line and doughnut charts in small shared components that take plain data inputs.
- Tests: Vitest (already configured). Each service, the interceptor and each guard get unit tests with
  `provideHttpClientTesting`. Each page gets at least a "renders with data" test.

---

## 7. Data model

All tables get the `papertrade_` prefix.

### Etf  (`papertrade_etfs`)
| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| Symbol | string(10) | unique, upper case, e.g. `SPY` |
| Name | string(200) | full fund name |
| AssetClass | enum string | `Equity`, `Bond`, `Commodity`, `RealEstate` |
| Region | string(50) | e.g. `US`, `Developed ex-US`, `Emerging`, `Global` |
| FirstPriceDate | DateOnly | first week with a price (denormalized for quick filtering) |

### EtfPrice  (`papertrade_etf_prices`)
| Field | Type | Notes |
|---|---|---|
| EtfId | int | FK, part of composite PK |
| Date | DateOnly | week start date from Yahoo (Monday), part of composite PK |
| Close | decimal(18,4) | **adjusted close** (dividends reinvested), used for all valuations |

Index on `Date`. Prices are weekly only.

### Portfolio  (`papertrade_portfolios`)
One entity for both the live portfolio and time-machine sessions.

| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| UserId | int | FK → User, cascade delete |
| Kind | enum string | `Live` or `TimeMachine` |
| Name | string(100) | `"My portfolio"` for live; user-chosen for time machine |
| Cash | decimal(18,2) | |
| StartingCash | decimal(18,2) | copy of setting at creation |
| StartDate | DateOnly? | time machine only: first simulated week |
| CurrentDate | DateOnly? | time machine only: the "today" of the simulation |
| CreatedAt | DateTime | UTC |
| Version | Guid | concurrency token, set to a new Guid on every change (works on both providers) |

Rule: each user has exactly one `Live` portfolio, created on registration (and lazily on first access for users
that already exist, e.g. the seeded admin). Unique filtered index is not portable to in-memory, so enforce in
the service.

### Holding  (`papertrade_holdings`)
| Field | Type | Notes |
|---|---|---|
| PortfolioId, EtfId | int | composite PK |
| Quantity | decimal(18,6) | removed when it reaches 0 |
| AverageCost | decimal(18,4) | average cost per share including buy fees |

### Trade  (`papertrade_trades`)
| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| PortfolioId | int | FK, cascade |
| EtfId | int | FK |
| Side | enum string | `Buy` / `Sell` |
| Quantity | decimal(18,6) | |
| Price | decimal(18,4) | price used |
| Fee | decimal(18,2) | |
| Total | decimal(18,2) | cash change magnitude: buy = qty×price+fee, sell = qty×price−fee |
| RealizedPnl | decimal(18,2)? | sells only: (price − averageCost) × qty − fee |
| PriceDate | DateOnly | the price week used |
| ExecutedAt | DateTime | UTC wall-clock time |

---

## 8. Price data

### 8.1 ETF universe (44 funds; the 32 US ones have weekly history before 2008)

| Symbol | Name | AssetClass | Region |
|---|---|---|---|
| SPY | SPDR S&P 500 ETF Trust | Equity | US |
| DIA | SPDR Dow Jones Industrial Average ETF Trust | Equity | US |
| QQQ | Invesco QQQ Trust | Equity | US |
| IWM | iShares Russell 2000 ETF | Equity | US |
| VTI | Vanguard Total Stock Market ETF | Equity | US |
| XLK | Technology Select Sector SPDR Fund | Equity | US |
| XLF | Financial Select Sector SPDR Fund | Equity | US |
| XLE | Energy Select Sector SPDR Fund | Equity | US |
| EFA | iShares MSCI EAFE ETF | Equity | Developed ex-US |
| EEM | iShares MSCI Emerging Markets ETF | Equity | Emerging |
| VWO | Vanguard FTSE Emerging Markets ETF | Equity | Emerging |
| AGG | iShares Core US Aggregate Bond ETF | Bond | US |
| TLT | iShares 20+ Year Treasury Bond ETF | Bond | US |
| LQD | iShares iBoxx $ Investment Grade Corporate Bond ETF | Bond | US |
| SHY | iShares 1-3 Year Treasury Bond ETF | Bond | US |
| GLD | SPDR Gold Shares | Commodity | Global |
| VNQ | Vanguard Real Estate ETF | RealEstate | US |
| XLV | State Street Health Care Select Sector SPDR ETF | Equity | US |
| XLP | State Street Consumer Staples Select Sector SPDR ETF | Equity | US |
| XLU | State Street Utilities Select Sector SPDR ETF | Equity | US |
| XLI | State Street Industrial Select Sector SPDR ETF | Equity | US |
| XLY | State Street Consumer Discretionary Select Sector SPDR ETF | Equity | US |
| VUG | Vanguard Morningstar Growth ETF | Equity | US |
| VTV | Vanguard Morningstar Value ETF | Equity | US |
| VIG | Vanguard Dividend Appreciation Index Fund ETF Shares | Equity | US |
| VGK | Vanguard FTSE Europe ETF | Equity | Europe |
| EWJ | iShares MSCI Japan ETF | Equity | Japan |
| IEF | iShares 7-10 Year Treasury Bond ETF | Bond | US |
| TIP | iShares TIPS Bond ETF | Bond | US |
| HYG | iShares iBoxx $ High Yield Corporate Bond ETF | Bond | US |
| SLV | iShares Silver Trust | Commodity | Global |
| DBC | Invesco DB Commodity Index Tracking Fund | Commodity | Global |
| CSPX | iShares Core S&P 500 UCITS ETF USD (Acc) | Equity | US |
| CNDX | iShares NASDAQ 100 UCITS ETF USD (Acc) | Equity | US |
| IUIT | iShares S&P 500 Information Technology Sector UCITS ETF USD (Acc) | Equity | US |
| IWDA | iShares Core MSCI World UCITS ETF USD (Acc) | Equity | Developed |
| VWRA | Vanguard FTSE All-World UCITS ETF USD Accumulation | Equity | Global |
| VHYD | Vanguard FTSE All-World High Dividend Yield UCITS ETF USD Distributing | Equity | Global |
| WSML | iShares MSCI World Small Cap UCITS ETF USD (Acc) | Equity | Developed |
| VEUD | Vanguard FTSE Developed Europe UCITS ETF | Equity | Europe |
| EIMI | iShares Core MSCI EM IMI UCITS ETF USD (Acc) | Equity | Emerging |
| AGGU | iShares Core Global Aggregate Bond UCITS ETF USD Hedged (Acc) | Bond | Global |
| IBTA | iShares $ Treasury Bond 1-3yr UCITS ETF USD (Acc) | Bond | US |
| IGLN | iShares Physical Gold ETC | Commodity | Global |

Use the `longName` from Yahoo's response if it differs slightly; log it.

### 8.2 Importer: `backend/tools/PaperTrade.PriceImporter`

A small .NET 9 console project, added to `PaperTrade.sln`, not referenced by the API.

- Source (verified working on 2026-12-19; Stooq now blocks scripts with a JS challenge, do not use it):
  `GET https://query1.finance.yahoo.com/v8/finance/chart/{SYMBOL}?interval=1wk&period1=946684800&period2={now}&events=div,split`
  with header `User-Agent: Mozilla/5.0`. 946684800 = 2000-01-01.
- From `chart.result[0]` read `timestamp[]` and `indicators.adjclose[0].adjclose[]` (fall back to
  `indicators.quote[0].close[]` only if adjclose is missing, and log it). Skip entries where the value is null.
  Convert timestamps to the exchange-local date using `meta.gmtoffset`, so dates are Mondays. Drop the last row if
  its week is not complete yet (week start + 7 days > today). Round to 4 decimals.
- Output, committed to git:
  - `backend/PaperTrade.Api/Data/Seed/etfs.json`: array of `{ symbol, name, assetClass, region }`.
  - `backend/PaperTrade.Api/Data/Seed/prices/{SYMBOL}.csv`: header `date,close`, ISO dates, ascending.
- Be polite: one request at a time with a 1-second pause; retry each symbol up to 3 times with backoff.
- Usage: `dotnet run --project backend/tools/PaperTrade.PriceImporter -- [--out <seedDir>] [SYMBOL ...]`.
- Mark the CSVs as `<Content CopyToOutputDirectory="PreserveNewest" />` in the API csproj so they ship with
  publish output.

### 8.3 Seeding: `Data/PriceSeeder.cs`

At startup (after `AdminSeeder`): if `papertrade_etfs` is empty, insert ETFs from `etfs.json` and all CSV rows
(batched, e.g. 5,000 per `SaveChanges`, with change tracking disabled for speed). If ETFs exist, insert only
CSV rows newer than the latest stored date per ETF. Log counts. Must take < 10 s on the in-memory DB.

### 8.4 Admin refresh (M8, optional)

`POST /admin/prices/refresh` (Admin role) runs the same download logic as the importer (share it via a class
library or a copied service, your choice; log the decision) and appends new weeks to the DB. Returns per-symbol
counts. Rate-limited to once per 10 minutes.

---

## 9. Trading rules (shared by live and time machine)

- **Price for a trade**: live → latest `EtfDailyPrice` for that ETF (latest `EtfPrice` if it has none); time machine → price at exactly
  `CurrentDate` (if the ETF has no price that week, e.g. not yet listed, the trade is rejected).
- **Order input**: `{ symbol, side, quantity? , amount? }`: exactly one of `quantity` (shares) or `amount`
  (USD). For a buy by amount: `quantity = roundDown6((amount − fee) / price)`. For a sell by amount:
  `quantity = roundDown6((amount + fee) / price)`, capped at the holding (and rejected if it exceeds it by more
  than rounding).
- Validation: quantity > 0; amount ≥ fee + $1; symbol exists; buy total ≤ cash; sell quantity ≤ holding; a sell
  whose proceeds would be ≤ fee is rejected ("Sale too small to cover the fee").
- **Buy**: cash −= qty×price + fee; holding average cost = (oldQty×oldAvg + qty×price + fee) / (oldQty + qty).
- **Sell**: cash += qty×price − fee; realizedPnl = (price − avgCost)×qty − fee; average cost unchanged; holding
  removed when quantity becomes 0.
- Execute each trade in one transaction (`BeginTransactionAsync` on Npgsql; skip on in-memory, which does not
  support transactions: detect with `Database.IsRelational()`), bumping `Portfolio.Version`. On
  `DbUpdateConcurrencyException` return 409 Conflict problem "Portfolio changed, please retry".
- **Valuation** of a portfolio at date D: cash + Σ holding.qty × price(etf, latest week ≤ D).
  Unrealized P/L per holding = (price − avgCost) × qty. Total return = (value − startingCash) / startingCash.
- **Value history**: weekly series from the portfolio's first trade week (or start date) to D, reconstructed by
  replaying trades in order against weekly prices. Return `{ date, value, cash, invested }[]`.

Put all of this in a `TradingService` (pure logic separated from EF where possible: e.g. a static
`TradeCalculator` that is unit-tested without a database).

---

## 10. API

All routes lowercase, no `/api` prefix (consistent with the existing `/auth`, `/users`). All new endpoints require
auth unless stated.

### Market
| Method | Route | Response |
|---|---|---|
| GET | `/etfs` | `EtfSummaryDto[]`: symbol, name, assetClass, region, latestPrice, latestDate, change1W %, change1Y % (null when not enough history) |
| GET | `/etfs/{symbol}` | `EtfDetailDto`: summary + firstPriceDate + returns 1Y/3Y/5Y/10Y annualized when available |
| GET | `/etfs/{symbol}/prices?from=&to=` | `PricePointDto[]` (`date`, `close`); default last 5 years; max range everything |

These three may be `[AllowAnonymous]` (market data is public); everything below requires auth.

### Live portfolio
| Method | Route | Notes |
|---|---|---|
| GET | `/portfolio` | `PortfolioDto`: id, kind, name, cash, startingCash, holdingsValue, totalValue, totalReturn, unrealizedPnl, realizedPnl, valuationDate, holdings: `HoldingDto[]` (symbol, name, quantity, averageCost, price, marketValue, unrealizedPnl, unrealizedPnlPercent, weight) |
| POST | `/portfolio/trades` | body `TradeRequestDto`; returns `TradeDto` + updated `PortfolioDto` (`TradeResultDto`) |
| GET | `/portfolio/trades?page=1&pageSize=20&symbol=` | `PagedResult<TradeDto>` newest first |
| GET | `/portfolio/history` | `ValuePointDto[]` |
| POST | `/portfolio/reset` | deletes holdings and trades, cash = starting cash; returns `PortfolioDto` |

### Time machine
| Method | Route | Notes |
|---|---|---|
| GET | `/simulations` | list: id, name, startDate, currentDate, totalValue, totalReturn |
| POST | `/simulations` | body `{ name, startDate }`; startDate between 2006-01-02 and latest price date − 4 weeks; snapped to the first price week ≥ startDate; max `MaxSimulationsPerUser` |
| GET | `/simulations/{id}` | `PortfolioDto` valued at currentDate, plus `latestAvailableDate` and `isFinished` (currentDate = latest price week) |
| DELETE | `/simulations/{id}` | 204 |
| POST | `/simulations/{id}/advance` | body `{ weeks }` 1–52; clamps at latest price week; returns the simulation |
| GET | `/simulations/{id}/market` | like `/etfs` but priced at currentDate, only ETFs with a price that week; 1W/1Y change computed from data ≤ currentDate |
| GET | `/simulations/{id}/etfs/{symbol}/prices?from=` | price series cut off at currentDate |
| POST | `/simulations/{id}/trades` | same as live trades at currentDate |
| GET | `/simulations/{id}/trades` | paged |
| GET | `/simulations/{id}/history` | value history up to currentDate |

### Strategy simulator
`POST /strategies/backtest` (auth required to limit abuse; add a rate-limit policy `Backtest`, 30/min per user)

Request:
```json
{
  "startDate": "2008-01-07",
  "endDate": "2018-01-01",
  "scenarios": [
    {
      "name": "Lump sum 60/40",
      "initialAmount": 10000,
      "monthlyContribution": 0,
      "allocation": [ { "symbol": "SPY", "weight": 0.6 }, { "symbol": "AGG", "weight": 0.4 } ],
      "rebalance": "Yearly",
      "feePerTrade": 1.0,
      "annualFeePercent": 0.1
    }
  ]
}
```
Rules: 1–4 scenarios; weights > 0 summing to 1 (±0.001); every symbol must have a price at the start week;
`rebalance` ∈ `None | Quarterly | Yearly`; initialAmount ≥ 0, monthlyContribution ≥ 0, at least one > 0;
annualFeePercent 0–3 (deducted weekly from holdings value as `value × pct/100/52`); feePerTrade 0–50 charged per
buy/sell order. Contributions are invested on the first price week of each month, split by target weights.
Rebalancing happens on the first price week of each quarter/year by selling overweight and buying underweight
positions back to target. Fractional shares allowed. Dates snap to price weeks.

Response per scenario: `name`, `series: { date, value, invested }[]` (weekly), and summary:
`finalValue`, `totalInvested`, `totalReturn` (final/invested − 1), `cagr` (money-weighted is out of scope; use
time-weighted CAGR from the series of weekly returns excluding contributions), `maxDrawdown` (on the
time-weighted index), `totalTradeFees`, `totalFundFees`, `tradeCount`.

Implement as a pure `BacktestEngine` class (input: price lookup + request; output: result) with thorough unit
tests, and a thin controller.

### Admin (Admin role)
| Method | Route | Notes |
|---|---|---|
| GET | `/users` | existing |
| DELETE | `/users/{id}` | existing |
| GET | `/admin/prices/status` | per ETF: symbol, first date, latest date, count |
| POST | `/admin/prices/refresh` | see 8.4 (M8) |

### Auth changes
- `POST /auth/register` additionally creates the live portfolio.
- Login/register responses also return `role` (frontend needs it for the admin menu; it can also read the JWT).

---

## 11. Frontend features

Routes (all lazy):

| Path | Guard | Page |
|---|---|---|
| `/login`, `/register` | guest | Material card forms; server validation errors shown under the matching field; on success go to `returnUrl` or `/portfolio` |
| `/market` | auth | ETF table (`mat-table` with sort and text filter): symbol, name, class, price, 1W, 1Y. Row click → detail |
| `/market/:symbol` | auth | header with price and returns, line chart with range toggle (1Y/5Y/10Y/Max), Buy/Sell buttons opening the trade dialog |
| `/portfolio` | auth | summary cards (total value, cash, total return, unrealized/realized P/L), value-history line chart, allocation doughnut, holdings table with Buy/Sell actions, recent trades with a link to full history, Reset button with confirm dialog |
| `/portfolio/trades` | auth | paged trades table with symbol filter |
| `/portfolio/what-if` | auth | what today's live portfolio would be worth if bought 1 week, 1 month, 1, 2 or 5 years ago, with a chart |
| `/time-machine` | auth | list of simulations with return; "New simulation" dialog (name, start date picker limited to the allowed range, presets: "2008 financial crisis" = 2007-10-08, "2020 COVID crash" = 2020-01-06, "Dot-com aftermath" = 2006-01-02) |
| `/time-machine/:id` | auth | big "current date" header, buttons **+1 week / +1 month (4) / +3 months (13) / +1 year (52)**, finished banner when at the end, tabs: Market (simulation market table + trade dialog), Portfolio (same components as live, valued at current date), Trades |
| `/strategies` | auth | form: period, up to 4 scenarios (name, initial, monthly, allocation rows symbol+weight%, rebalance, fees); "Run" → comparison line chart (one line per scenario, optional dashed invested line) + summary table. Preset button "Lump sum vs monthly, 60/40" fills two scenarios |
| `/admin` | admin | users table with delete; price status table; refresh button (M8) |
| `**` | — | redirect to `/portfolio` if logged in, else `/login` |

Shared pieces:
- **Shell**: Material toolbar with app name, nav links (Market, Portfolio, Time machine, Strategies, Admin when
  admin), username + logout menu; responsive side nav on small screens; footer disclaimer "Simulated trading for
  learning only. Not financial advice. Prices: weekly adjusted closes from Yahoo Finance."
- **Trade dialog** (used by live and time machine): side toggle, symbol (fixed or select), shares/amount toggle,
  input, live preview (estimated quantity, fee, total, cash after) computed by a backend-free estimate for
  display only, submit → calls the right endpoint, shows success snackbar, refreshes the portfolio.
- **Auth**: `AuthService` with `token`, `user` (decoded `name`, `email`, `role`, `exp`) as signals; persists to
  `localStorage['papertrade.token']`; logs out automatically when `exp` passes (timer) or on any 401 from the
  API. Functional interceptor adds `Authorization: Bearer` only to requests whose URL starts with
  `environment.apiUrl`. Guards: `authGuard`, `guestGuard`, `adminGuard`.
- **Errors**: an interceptor/helper turns ProblemDetails into a snackbar message (`title`/`detail`); forms map
  `errors` dictionary keys (case-insensitive) to form controls. 429 → "Too many attempts, try again in a minute".
  Network error → "Cannot reach the server".
- **Loading states**: progress bar under the toolbar while requests run; skeleton/empty states for empty
  portfolios ("No holdings yet. Visit the market to buy your first ETF").

---

## 12. Deployment preparation (no actual deployment)

Write `docs/DEPLOYMENT.md` covering:

- **Backend on runasp.net**: `dotnet publish backend/PaperTrade.Api -c Release -o publish`, upload via Web Deploy
  / FTP; set environment variables in the control panel (or `web.config` `environmentVariables`, never committed
  with real values): `ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__PostgresConnection`,
  `Jwt__SecretKey`, `Cors__AllowedOrigins__0=https://<app>.vercel.app`, `SeedAdmin__*`.
  Note clearly: **the app uses PostgreSQL. If the runasp.net plan only offers MS SQL Server/MySQL, the owner must
  decide between an external PostgreSQL (e.g. Neon/Supabase free tier) and switching providers.** Do not switch
  providers yourself.
- **Migrations in production**: generate an idempotent script
  (`dotnet ef migrations script --idempotent -o publish/migrate.sql`) and document how to apply it; do not
  auto-migrate on startup.
- **Frontend on Vercel**: add `frontend/vercel.json` with SPA rewrite to `/index.html`, build command
  `npm run build:vercel`, output directory `dist/frontend/browser`. Add `scripts/set-api-url.mjs` that writes
  `src/environments/environment.ts` from the `PAPERTRADE_API_URL` env var at build time (fails the build if it
  is missing); `build:vercel` = that script + `ng build`.
- Production checklist: CORS origin, JWT secret ≥ 32 bytes, HTTPS, seeded admin, price CSVs present in publish
  output, health check URL.

---

## 13. Milestones

Work strictly in order. Each bullet is one commit. Push after each milestone.

### M1: Clean slate
1. Delete the Todo feature: `TodosController`, `Todo` model, Todo DTOs, `User.Todos`, DbContext mapping. Remove
   the old `InitialCreate` migration and snapshot and create a fresh `InitialCreate` (no production DB exists yet,
   so rewriting it is safe; note it in the Decision log).
2. Add `Data/DesignTimeDbContextFactory.cs` (`IDesignTimeDbContextFactory`) using Npgsql + snake case + prefix
   history table with a dummy local connection string, so `dotnet ef migrations add` works without editing
   `Program.cs`; remove the "set useInMemory to false prior to running migrations" comment hack. Verify by
   applying migrations against the Docker PostgreSQL.
3. Add `backend/PaperTrade.Api.Tests` (xUnit, `Microsoft.AspNetCore.Mvc.Testing`, in-memory DB via a custom
   `WebApplicationFactory` that sets `UseInMemory=true`, a test JWT secret and a unique DB name per test class).
   First tests: register → login → profile round trip; `/users` forbidden for non-admin. Make `Program` partial
   public for the factory.
4. Fix all build warnings, then enable `TreatWarningsAsErrors` in both csproj files.
5. Add the run, test and generate-API-types commands to README and `CLAUDE.md`. Push.

### M2: Market data
1. Price importer project (8.2). Run it; commit `etfs.json` and 17 CSVs. Sanity check in the commit body: row
   counts and first/last dates per symbol (SPY should start in 2000 with adjusted close well below today's).
2. `Etf`, `EtfPrice` entities + migration + `PriceSeeder`.
3. `MarketService` + `EtfsController` (`/etfs`, `/etfs/{symbol}`, `/etfs/{symbol}/prices`) + tests (returns
   calculation with fake series; endpoint tests).
4. Regenerate frontend API types. Push.

### M3: Live trading backend
1. `TradingSettings`, `Portfolio`, `Holding`, `Trade` + migration; live portfolio created on register/lazily.
2. `TradeCalculator` (pure) with unit tests covering: buy by quantity, buy by amount, sell partial, sell all,
   average cost with fees, insufficient cash, insufficient shares, sale too small, rounding edges.
3. `PortfolioService` + `PortfolioController` (all `/portfolio` routes) + integration tests.
4. Value history reconstruction + tests. Regenerate types. Push.

### M4: Frontend foundation
1. Folder structure, shell layout with nav and footer, routes with lazy pages (placeholders), `provideCharts`,
   `ng2-charts` + `chart.js` installed.
2. `AuthService`, interceptor, guards, login and register pages, error handling helpers. Tests.
3. Register/login against the running backend manually (curl + `ng build` is enough if no browser is available;
   log what was verified). Push.

### M5: Market and portfolio UI
1. Market list + ETF detail with price chart.
2. Trade dialog.
3. Portfolio page (cards, holdings, history chart, allocation doughnut, reset) and trades history page. Tests.
   Push.

### M6: Time machine
1. Backend: simulation endpoints reusing `TradingService` with a date parameter; future-leak tests (price
   series, market, trades, valuation all cut at currentDate). Regenerate types.
2. Frontend: list + create dialog with presets; simulation page with advance buttons and tabs, reusing
   portfolio/market components (make them accept data inputs instead of fetching themselves where needed).
   Push.

### M7: Strategy simulator
1. `BacktestEngine` with unit tests: lump sum only, DCA only, mixed; rebalance none/quarterly/yearly; trade fees
   and fund fees reduce value as expected; CAGR and max drawdown on a hand-checkable fake series; validation
   errors.
2. Endpoint + rate limit + integration test. Regenerate types.
3. Frontend page with dynamic scenario form array, preset, comparison chart and summary table. Push.

### M8: Admin, polish, deployment prep
1. Admin page (users, price status) and optional refresh endpoint (8.4).
2. UX pass: empty states, loading bar, 375px layout check (inspect templates/SCSS for fixed widths), consistent
   number formatting, keyboard access for dialogs, page titles via router `title`.
3. Deployment prep (section 12): `docs/DEPLOYMENT.md`, `vercel.json`, `set-api-url.mjs`, production example
   config updated (Cors origin placeholder `https://<app>.vercel.app`).
4. GitHub Actions CI `.github/workflows/ci.yml`: on push/PR run backend build+tests and frontend build+tests
   (Node 24, .NET 9). Do not touch `.github/modernize/`.
5. README: update the Status table, features, screenshots section placeholder, how to run/test/import prices.
   Final push.

---

## 14. Out of scope

Real money or brokers, intraday/real-time prices, live price streaming, short selling, margin, options, limit or
stop orders, dividends as separate cash (adjusted close already includes them), multiple currencies, email
verification, password reset, refresh tokens, social login, i18n, dark-mode toggle, SSR, deploying.

---

## 15. Progress log

Update after every step: `- [x] M1.1 Delete Todo feature (commit abc1234)`. Add blockers and the exact next
action when stopping.

- [x] M0 Angular scaffold, Material, API type generation, JwtSettings format-string fix, this spec
- [x] M1.1 Delete Todo feature, fresh InitialCreate (commit 15a0048)
- [x] M1.2 Design-time DbContext factory, verified on Docker postgres:17 (commit 870ebb0)
- [x] M1.3 Backend test project, auth + /users tests (commit 21995f9)
- [x] M1.4 TreatWarningsAsErrors in both csproj; there were no warnings to fix (commit cb22c56)
- [x] M1.5 README and CLAUDE.md commands; M1 pushed (commit 1537c08)
- [x] M2.1 Price importer + 17 CSVs, 22,182 weekly rows ending 2026-12-07 (commit cee49d8)
- [x] M2.2 Etf/EtfPrice + migration `AddEtfPrices` + PriceSeeder; verified on postgres:17 (commit d55bdaa)
- [x] M2.3 MarketService/MarketCalculator + `/etfs` endpoints + tests, 24 backend tests (commit 1d1ca08)
- [x] M2.4 Frontend API types regenerated with market aliases; M2 pushed (commit 166528c)
- [x] M3.1 TradingSettings, Portfolio/Holding/Trade + migration `AddPortfolios`, live portfolio on register/lazily,
  role in auth responses (commit 273eca6)
- [x] M3.2 TradeCalculator + 20 unit tests (commit 70d72b0)
- [x] M3.3 TradingService/PortfolioService/PortfolioController + integration tests (commit b58cd65)
- [x] M3.4 Value history (PortfolioHistoryCalculator) + tests, 70 backend tests; all M3 endpoints smoke-tested on
  postgres:17; types regenerated; M3 pushed (commit 6cf6d35)
- [x] M4.1 Shell (toolbar, responsive drawer, footer), lazy placeholder routes with titles, ng2-charts 11 +
  chart.js 4.6 (commit acf230f)
- [x] M4.2 AuthService, interceptor, guards, login/register pages, ProblemDetails helpers; 38 frontend tests
  (commit d6de3d0)
- [x] M4.3 Verified against the running backend (in-memory) with curl + `ng serve`, no browser available:
  CORS preflights from http://localhost:4200 for /auth/register (content-type) and /portfolio (authorization)
  answer 204 with the origin allowed; register 200 with token/username/role; duplicate email 400
  `errors.Email`; wrong password 401 "Invalid credentials."; login 200; /auth/profile and /portfolio 200 with
  the token; `ng serve` serves /login, /register, /portfolio (SPA fallback). M4 pushed (commit 6660c52)
- [x] M5.1 Market list (sortable/filterable EtfTable) and ETF detail with 1Y/5Y/10Y/Max chart (commit ec68d7d)
- [x] M5.2 Trade dialog with live preview; `tradeFee` added to PortfolioDto (commit 3f64ddd)
- [x] M5.3 Portfolio page (cards, history, allocation, holdings, recent trades, reset) and trade history page;
  62 frontend tests (commit ec9f6dc); M5 pushed
- [x] M6.1 SimulationService + SimulationsController (`/simulations` list/create/get/delete/advance/market/
  prices/trades/history), future-leak tests (market, 1Y change, price series, unlisted fund, trade price,
  valuation, history), ownership/limit/validation/clamp tests; 93 backend tests; smoke-tested on postgres:17
  (2007-10-08 crisis run: −21.1% after 52 weeks); types regenerated (commit 3883e6a)
- [x] M6.2 Time machine list + create dialog (presets, datepicker limited to 2006-01-02…latest−4 weeks) and
  simulation page (current week header, +1w/+1m/+3m/+1y, finished banner, Market/Portfolio/Trades tabs reusing
  EtfTable, PortfolioView, TradesTable and the trade dialog); 75 frontend tests; no browser check; M6 pushed (commit a345dca)
- [x] M7.1 BacktestEngine + 15 unit tests on fake series (commit 583175b)
- [x] M7.2 `POST /strategies/backtest`, `Backtest` rate limit (30/min per user) + integration tests, 112 backend
  tests; checked on postgres:17 (2008–2018 lump sum 60/40: CAGR 7.4%, max drawdown −31.7%, 0.27 s); types
  regenerated (commit 6bc1443)
- [x] M7.3 Strategy simulator page (period, up to 4 scenarios with allocation rows, preset, chart with optional
  dashed invested lines, summary table); 86 frontend tests; M7 pushed
- [x] M8.1 `/admin/prices/status` + `/admin/prices/refresh` (PriceRefresh limit, once per 10 min app-wide), typed
  `/users`, admins cannot delete themselves; admin page (users with delete, price status, refresh); 117 backend
  and 91 frontend tests (commit 6e02061)
- [x] M8.2 Global loading bar under the toolbar (`loadingInterceptor` + `LoadingTracker`, fixed 4px slot in a
  sticky header). Audit found titles, empty states, dialog focus, keyboard rows, number formats and 375px
  layouts (tables scroll, grids ≤ 280px) already in place; 94 frontend tests (commit 9966524)
- [x] M8.3 `docs/DEPLOYMENT.md`, `frontend/vercel.json`, `frontend/scripts/set-api-url.mjs` + `build:vercel`,
  production example config with placeholders; publish and idempotent migration script verified locally
  (commit b6aae4b)
- [x] M8.4 `.github/workflows/ci.yml`: backend (Release build with -warnaserror + tests, .NET 9) and frontend
  (`npm ci`, build, tests, Node 24) jobs on push to master and on pull requests (commit 5898423)
- [x] M8.5 README: features, status table (all done, deployment prepared), CI badge, screenshots placeholder,
  local run, config table additions, deployment section; M8 pushed. **All milestones done.**

- [x] Daily prices for the live game: `EtfDailyPrice` table (migration `AddEtfDailyPrices`), `PriceUpdater` background
  service, `/etfs/{symbol}/daily-prices`, 1D changes, daily portfolio history, 1M/6M charts; 124 backend and 124
  frontend tests; checked with real downloads on PostgreSQL 17 (11,005 days for 44 ETFs)
- [x] Dividends for live portfolios: tables `etf_dividends` and `portfolio_dividends` (migration `AddDividends`),
  `DividendService`, `GET /portfolio/dividends`, `PortfolioDto.dividends`; 129 backend and 124 frontend tests; checked
  on PostgreSQL 17 with the real December 2026 dividends of SPY and VHYD
- [x] "Help me choose" page (`/choose`, `features/choose`): three questions, up to three fund mixes from fixed rules, AI
  explanation through Ollama, buying a mix in the game and comparing the mixes in the strategy simulator; 141 frontend
  tests; checked with real prices and gemma4:12b on the owner's RTX 3060

### Blockers
(none)

### Next action
None open. Migrations up to `AddDividends` were applied to production on 2026-12-27. Live since 2026-12-26: https://papertrade-angular-aspnet-frontend.vercel.app (Vercel), https://papertrade-angular-aspnet-backend.runasp.net
(runasp.net), Aiven PostgreSQL 17. Details in docs/DEPLOYMENT.md.

---

## 16. Decision log

One line each: date, decision, reason.

- 2026-12-19: Yahoo chart API chosen over Stooq: Stooq answers scripts with a JS browser check.
- 2026-12-19: `openapi-typescript` pinned to the project's TypeScript 6 via npm `overrides` (it declares a TS 5 peer).
- 2026-12-19: Dev frontend calls `https://localhost:5001` because HTTP requests are redirected to HTTPS and
  browsers reject redirected CORS preflights.
- 2026-12-20: Old `InitialCreate` deleted and regenerated without the Todo table: no production database exists.
- 2026-12-20: `InMemoryDatabaseName` config key (default `PaperTradeDb`) so each test class gets its own
  in-memory database; tests run in environment `Testing` so `appsettings.Development.json` is not loaded.
- 2026-12-20: Importer uses period1 = 2000-01-03 (a Monday): Yahoo aligns weekly bars to period1's weekday, and
  2000-01-01 gave Saturday dates.
- 2026-12-20: Bar dates are converted with the exchange time zone (`meta.exchangeTimezoneName`), not
  `meta.gmtoffset`: gmtoffset is today's offset and turned summer (EDT) weeks into Sundays.
- 2026-12-20: Yahoo `longName`s used as fund names (several now start with "State Street", e.g. "State Street
  SPDR S&P 500 ETF Trust"; VTI is "Vanguard Morningstar Total Stock Market ETF").
- 2026-12-20: Re-running the importer changes some 4th decimals: Yahoo's adjusted closes carry float noise.
- 2026-12-20: Avast Ransomware Shield blocks the freshly built importer `.exe` from overwriting files in
  Documents; run `dotnet <dll>` instead (README). New files were not blocked.
- 2026-12-20: Changes and returns in market DTOs are fractions (0.05 = 5 %), matching Angular's percent pipe.
- 2026-12-20: Swagger: `RequiredNonNullableSchemaFilter` marks non-nullable properties required, so generated TS
  fields are not all optional. Actions with any `[ProducesResponseType]` also need an explicit
  `[ProducesResponseType(StatusCodes.Status200OK)]`, or the success type disappears from the schema.
- 2026-12-20: Seed files are copied to build output, so the test project's API also seeds the real 17 ETFs.
- 2026-12-20: Trading logic split: `TradingService` works on any portfolio id with an optional date (time machine
  reuses it in M6); `PortfolioService` only resolves/creates the live portfolio.
- 2026-12-20: Error field keys are PascalCase (`Quantity`, `Amount`, `Symbol`, `Side`) like ASP.NET's own
  validation keys; the frontend matches them case-insensitively.
- 2026-12-20: Selling by amount may overshoot the holding by at most $0.01 of value and then sells everything;
  more is "Insufficient shares".
- 2026-12-20: Amounts are truncated to cents and fees rounded to cents before use, so a buy by amount never costs
  more than the amount.
- 2026-12-20: `ValuePointDto.Invested` = cost basis of holdings (quantity × average cost, buy fees included).
- 2026-12-20: Live history starts at the first trade's price week, so it is a single point until new weekly
  prices are imported.
- 2026-12-20: The API's JWT uses full .NET claim URIs (`http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name`
  etc.); `core/auth/jwt.ts` decodes those keys.
- 2026-12-20: Chart.js is registered by the chart wrapper components (`providers: [chartProviders]` in
  `shared/charts`), not in app.config as section 6 says: in app.config it made the initial bundle 861 kB; now
  Chart.js loads with chart pages and the initial bundle is ~650 kB raw / ~148 kB transferred. Initial warning
  budget is 800 kB (the Material shell alone is over the original 500 kB); the 1 MB error budget is unchanged.
- 2026-12-20: Errors are shown by the page, not a global interceptor: forms map validation errors to fields
  (`applyServerErrors`), everything else goes to the snackbar via `Notifier.error`. This avoids showing the
  same error twice.
- 2026-12-20: The interceptor logs out on 401 only if it sent a token (a failed login is also a 401).
  `returnUrl` must be an in-app path, which blocks open redirects.
- 2026-12-20: `PortfolioDto.tradeFee` added so the trade dialog's preview uses the configured fee.
- 2026-12-20: Unit tests run with `src/test-setup.ts`, which makes canvas report no 2D context in jsdom; chart
  wrappers then render a text fallback (no Chart.js in component tests).
- 2026-12-20: Page tests start requests with `TestBed.tick()` and flush them before `whenStable()`, because
  `whenStable()` waits for pending HTTP requests.
- 2026-12-20: Simulation responses wrap the portfolio (`SimulationDto { …dates, isFinished, portfolio }`) rather
  than extending `PortfolioDto`, so the frontend reuses `PortfolioView` as is. Another user's simulation and the
  live portfolio both answer 404 on `/simulations/{id}`.
- 2026-12-20: The simulation prices endpoint ignores `to`; the cutoff is always the current date. A trade sent
  for a week the simulation has already left (it advanced in between) is a 409, not a trade at a stale price.
- 2026-12-20: A simulation stays tradable after it reaches the latest prices; "finished" only stops advancing.
- 2026-12-20: `PortfolioView` gained `resettable` (simulations have no reset; they are deleted instead).
- 2026-12-20: Backtest timing: the start week counts as the first week of its month (it gets a contribution);
  rebalancing never happens on the start week. Fractional shares keep full decimal precision (no 6-dp rounding)
  and money is rounded only in the output. Rebalance trades under max($1, fee per trade) are skipped.
- 2026-12-20: `maxDrawdown` is returned as a negative fraction (−0.32 = −32%) so the UI shows it as a loss;
  `cagr` is null when the period has no length.
- 2026-12-20: The rate limiter moved after `UseAuthentication` so the Backtest policy can partition by user id
  (falls back to IP). The Auth policy is per IP and unaffected.
- 2026-12-20: Strategy weights are edited in percent and sent as fractions; the form checks the 100% ± 0.1 sum
  and duplicates before sending. Server errors keyed `Scenarios[i].…` show under that scenario's card.
- 2026-12-20: Admin refresh shares the importer's `YahooDownloader.cs` as a linked source file in the API csproj
  (no shared library project): one copy of the download and week-snapping rules. It only appends weeks newer than
  the stored latest week; stored weeks are never rewritten (changed on 2026-12-27: they are adjusted for dividends).
- 2026-12-20: `UseRateLimiter` moved after `UseAuthorization`, so a non-admin gets 403 and cannot spend the
  app-wide PriceRefresh permit.
- 2026-12-20: Pages keep their own inline progress bars next to their content; the global bar under the toolbar
  shows any request in flight, as section 11 asks.
- 2026-12-20: `appsettings.Development.json` and `appsettings.Example*.json` are excluded from `dotnet publish`
  (`CopyToPublishDirectory="Never"`): publish used to copy the local secrets file into the upload folder.
- 2026-12-20: `set-api-url.mjs` lives in `frontend/scripts/` (Vercel's root directory is `frontend`) and rejects
  non-http(s) URLs as well as a missing variable. The production example config dropped its `Kestrel` section:
  IIS in-process hosting ignores it.
- 2026-12-26: Production database is the owner's Aiven PostgreSQL, with a dedicated `papertrade` login owning a
  `papertrade` database, so the app never runs as the Aiven admin user.
- 2026-12-26: Pushes to `master` deploy the API to runasp.net from `ci.yml` after both CI jobs pass. It calls
  `msdeploy` directly instead of the third-party action in the host's docs, so no other code sees the password.
- 2026-12-26: Emerald theme at the owner's request: Material system tokens and shared `--app-*` tokens, `.table-wrap`
  panels and `.ticker` pills live in `styles.scss`. Losses stay red; admins get an "admin" label by their name.
  `public/nature.svg` is a fixed decorative landscape behind every page; keep it pale so text stays readable.
- 2026-12-26: Buying starts in `EtfPickerDialog` (list + details) instead of an ETF dropdown; the trade dialog now takes one
  ETF. Its returns are computed from the price series (`shared/price-stats.ts`), so a simulation cannot leak the future.
- 2026-12-26: 15 funds added (32 total) to cover sectors, styles, bond types, Europe, Japan and commodities. Their CSVs
  end at the same week as the older ones: the market list and simulations need one common latest week.
- 2026-12-26: 12 UCITS funds added because the owner (EU) cannot buy the US ones for real. Their US-dollar London lines are
  used (Yahoo suffix `.L`, mapped in `YahooDownloader`), so nothing needs currency conversion; other currencies are
  rejected. ISINs and US-to-EU matches live in `etf-descriptions.ts`. Funds must have Monday-aligned bars at Yahoo
  (IDBT did not). CNDX has no prices for the week of 2025-12-29 at Yahoo: valuations carry the
  previous close and it cannot be traded in that week.
- 2026-12-26: "Explain my portfolio" (`features/explain`, `core/ai/ollama.ts`): the browser calls the user's own Ollama, no
  backend or cloud AI. The app calculates every figure (type/region split, funds with weekly correlation >= 0.9, biggest
  fall of today's mix at fixed weights); the model only words them and must not give advice. Its answer is rendered as
  text, never HTML. Live portfolio only: in the time machine a model would know the future. Qwen 3 needs `think: true`,
  otherwise its reasoning ends up in the answer.
- 2026-12-27: Daily prices added at the owner's request: the live portfolio is a game people check every day. They live in
  their own table and only the live side reads them. The time machine and strategies stay weekly, because their long
  history and rules (weeks, `advance`) depend on it.
- 2026-12-27: Daily closes are Yahoo's real closes, not dividend-adjusted, so prices match what brokers show. A fund split is not handled: stored days and share counts would need adjusting.
- 2026-12-27: `PriceUpdater` runs in the API at startup and every 4 hours (UptimeRobot keeps the free host awake). Off in
  Development and tests. A day counts as closed from 18:00 exchange time; missing days of the last 2 weeks are filled in,
  because Yahoo publishes some London closes late.
- 2026-12-27: Live trades from before daily prices carry a week's Monday but its Friday close; the daily history replays
  them on that Friday.
- 2026-12-27: Live portfolios are paid real dividends in cash, before tax. Shares from trades with a price date before the
  ex-date are entitled; payment waits for the close of the ex-date, because until then people still trade at the price
  that includes it. `DividendService.PayAsync` runs after every price update, and the key (portfolio, ETF, ex-date) prevents
  paying twice.
- 2026-12-27: Only ex-dates from `Trading:DividendsFrom` (2026-12-28) are paid: earlier live trades used dividend-adjusted
  prices. Simulations and backtests get none, since their adjusted prices already include reinvested dividends.
- 2026-12-27: "Help me choose" picks mixes with rules in `mixes.ts`, never with the language model, which only explains the
  calculated figures. Stocks are capped by time frame (20/50/80/100%) and lowered in steps of 10% until the biggest past
  fall is within the user's limit. No predictions anywhere.
- 2026-12-27: Its past figures always use US funds since 2005 (VTI/EFA/VWO 60/30/10, AGG, SHY, GLD), also for EU mixes: VWRA
  starts in 2019 and would hide the 2008 crisis. The page says so. The simulator comparison uses the EU funds themselves.
- 2026-12-27: The AI panel (connect, choose model, stream, setup steps) moved from the explain dialog to `shared/ai-text`.
  `StrategyDraft` hands scenarios to the strategy simulator, which runs them once on opening.
- 2026-12-27: Real trading (Trading 212) is a possible later step. Proposed order: game first, then practice mode. An AI
  should never place real orders; the user confirms each one.
- 2026-12-27: "What if I had started earlier?" puts today's total value into today's mix (cash stays cash) at a past date and
  leaves it alone. Calculated in the browser (`features/what-if/what-if.ts`): daily closes for 1 week and 1 month, otherwise
  dividend-adjusted weekly prices, continued to today with daily closes. Curiosity only, nothing is stored.
- 2026-12-27: Weekly prices are dividend-adjusted, so each dividend changes all earlier weeks. A refresh now updates stored weeks
  from the same download as the new ones (`WeeklyPriceAdjuster`), which also repairs gaps from the append-only time. It
  changes nothing when the download misses a stored week or differs by more than dividends can explain (split, shifted
  weeks, unadjusted closes); the Admin page then shows an error for that ETF. Trades in existing simulations keep their
  old prices, so holdings of distributing funds lose about their dividend yield per real year that the simulation is kept.
