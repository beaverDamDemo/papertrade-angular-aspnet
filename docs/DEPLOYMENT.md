# Deployment

PaperTrade deploys as two parts: the ASP.NET Core API on **runasp.net** (Windows/IIS) and the Angular app on
**Vercel**, with the database on **Aiven** (PostgreSQL). All three are live since 2026-12-26:

| Part | Where |
|---|---|
| Frontend | https://papertrade-angular-aspnet-frontend.vercel.app |
| API | https://papertrade-angular-aspnet-backend.runasp.net (check `/health`) |
| Database | Aiven PostgreSQL 17, database and login `papertrade` |

A push to `master` redeploys both apps. The rest of this guide describes the setup, for changes or a new host.

Run every command from the repo root in Git Bash.

> **Database:** the API needs **PostgreSQL** (Npgsql) and connects to an external host, so runasp.net only runs the
> app. Give it its own login and database instead of the provider's admin user, each statement run separately:
> `CREATE ROLE papertrade LOGIN PASSWORD '…'; GRANT papertrade TO CURRENT_USER;` then
> `CREATE DATABASE papertrade OWNER papertrade;`

---

## 1. Backend on runasp.net

### Publish

```bash
dotnet publish backend/PaperTrade.Api -c Release -o publish
```

`publish/` then contains `PaperTrade.Api.dll`, a generated `web.config` for IIS, `appsettings.json` and
`Data/Seed/` (`etfs.json` and 44 price CSVs). The project never publishes `appsettings.Development.json` or the
`appsettings.Example*.json` files, so local secrets stay on your machine.

Upload the contents of `publish/` to the site root, with Web Deploy (a publish profile from the runasp.net
control panel) or FTP. If an upload replaces DLLs while the site is running, stop the site first or put an
`app_offline.htm` file in the root.

### Automatic deployment (GitHub Actions)

Every push to `master` runs CI, and if the backend and frontend jobs pass, the `deploy-backend` job in
`.github/workflows/ci.yml` publishes the API, uploads it with Web Deploy and checks `/health`. One-time setup:

1. In the hosting control panel, open the website, then **Deploy** > **Visual Studio access**, and enable
   **WebDeploy**. The card shows the site name (`siteXXXX`) and the password.
2. In GitHub, under **Settings > Secrets and variables > Actions**, add two repository secrets:
   `RUNASP_SITE` (the `siteXXXX` name) and `RUNASP_PASSWORD` (the Web Deploy password).

Each deployment makes the site folder identical to the package, so keep settings in the panel's environment
variables: edits to files on the server are lost. Migrations are **not** applied automatically (section 2).

### Settings

Set these as environment variables in the runasp.net control panel (**Scripting > Environment variables**), then
restart the application. A double underscore stands for `:` in
the config key. If the panel has no environment variables, add them to `web.config` under
`<aspNetCore><environmentVariables>` **on the server only**. Never commit a `web.config` or
`appsettings.Production.json` that contains real values; both are gitignored for that reason.

| Variable | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__PostgresConnection` | `Host=…;Port=5432;Database=…;Username=…;Password=…;SSL Mode=Require` |
| `Jwt__SecretKey` | a random secret of at least 32 bytes, e.g. `openssl rand -base64 48` |
| `Cors__AllowedOrigins__0` | `https://<app>.vercel.app`: the exact frontend origin, with no trailing slash |
| `SeedAdmin__Email` | email of the first admin account |
| `SeedAdmin__Password` | its password |
| `SeedAdmin__Username` | optional, defaults to `admin` |

`appsettings.ExampleProduction.json` shows the same settings in file form, with placeholders only.

Optional settings: `Trading__StartingCash` (default 10000), `Trading__TradeFee` (default 1.00) and
`Trading__MaxSimulationsPerUser` (default 5).

`UseInMemory` must stay unset or `false` in production.

`SeedAdmin__Email` takes exactly **one** address. To add another admin, restart with the next address, or change the
role in the database; existing admins keep their role. The password is only used when the account is created. Once
you can sign in, both `SeedAdmin__` settings can be removed.

### On first start

On startup the API:

- checks its settings and **refuses to start** if `Jwt:SecretKey` is missing or shorter than 32 bytes;
- creates the `SeedAdmin` user, or promotes them to Admin if they already exist;
- seeds the ETFs and every weekly price from `Data/Seed/` when the tables are empty. On later starts it only
  adds CSV weeks newer than those already stored.

The API does **not** run migrations on startup. Apply them first (section 2), or seeding fails because the tables
do not exist.

### Check

- `Unhealthy` means the API runs but cannot reach the database: check the name and value of
  `ConnectionStrings__PostgresConnection`. Error 500.30 means it did not start, usually a missing `Jwt__SecretKey`.
- `https://<api-host>/health` answers `200 Healthy`. It also checks the database connection.
- Swagger is only enabled in Development, so `/swagger` returns 404 in production. That is expected.

---

## 2. Database migrations in production

Generate an idempotent SQL script. It is safe to run on a database at any migration level, because it only
applies the migrations that are missing:

```bash
cd backend/PaperTrade.Api
dotnet ef migrations script --idempotent -o ../../publish/migrate.sql
```

The script is always generated for PostgreSQL, through `Data/DesignTimeDbContextFactory.cs`, and does not need a
database connection. Apply it with any PostgreSQL client, for example:

```bash
psql "host=<host> port=5432 dbname=<database> user=<user> sslmode=require" -f publish/migrate.sql
```

You can also paste it into the SQL editor of Neon or Supabase. Apply it **before** you upload a new version of
the API that includes new migrations.

All tables are prefixed `papertrade_`, so the app can share a database with other applications.

---

## 3. Frontend on Vercel

The repository is ready for Vercel:

- `frontend/vercel.json`: build command `npm run build:vercel`, output `dist/frontend/browser`, and a rewrite of
  every path to `/index.html` so deep links such as `/portfolio` work.
- `frontend/scripts/set-api-url.mjs`: at build time, writes `src/environments/environment.ts` from the
  `PAPERTRADE_API_URL` environment variable. The build **fails** if the variable is missing or is not an http(s)
  URL.
- `npm run build:vercel` runs that script and then `ng build` (production configuration).

Steps:

1. Import the GitHub repository in Vercel and set **Root Directory** to `frontend`. Vercel detects the build
   settings from `vercel.json`.
2. Under Environment Variables, add `PAPERTRADE_API_URL` = `https://<api-host>`: the API origin, with no
   path and no trailing slash.
3. Deploy, then set the API's `Cors__AllowedOrigins__0` to the resulting `https://<app>.vercel.app` origin.

Preview deployments have different origins and are not in the CORS list, so they cannot call the API. To allow
them, add each preview origin as `Cors__AllowedOrigins__1`, `__2`, and so on.

To try the build locally:

```bash
cd frontend
PAPERTRADE_API_URL=https://localhost:5001 npm run build:vercel
git checkout src/environments/environment.ts   # undo the generated file
```

---

## 4. Production checklist

- [ ] PostgreSQL database and login created, and `migrate.sql` applied.
- [ ] `ASPNETCORE_ENVIRONMENT=Production`.
- [ ] `Jwt__SecretKey` is random, at least 32 bytes, and not reused from development.
- [ ] `Cors__AllowedOrigins__0` is exactly the Vercel origin (`https://`, no trailing slash).
- [ ] The API is served over HTTPS (runasp.net provides a certificate for its subdomain) and the frontend's
      `PAPERTRADE_API_URL` uses `https://`.
- [ ] `SeedAdmin__Email` and `SeedAdmin__Password` are set, and signing in as that user shows the Admin menu.
- [ ] `publish/Data/Seed/prices/` contains 44 CSV files and `publish/Data/Seed/etfs.json` exists.
- [ ] `https://<api-host>/health` answers 200.
- [ ] From the deployed frontend: register, buy an ETF, open the time machine and run a backtest.
- [ ] No real secrets in git (`git grep -i password` shows placeholders only).

### Updating prices later

Prices update themselves: the API downloads new daily and weekly prices from Yahoo Finance at startup and every 4 hours
(`PriceRefresh__IntervalHours`; switch off with `PriceRefresh__Automatic` = `false`). The Admin page shows the latest day
per ETF. This needs the app to stay awake, so keep an uptime monitor on `/health`. A new database gets only the weekly
CSVs at first, and its daily prices within a few minutes.

You can also add prices by hand:

- **Weekly CSV files:** run the importer locally (see README), commit the updated CSVs and redeploy. On startup the
  API appends only the new weeks. The next download from Yahoo adjusts the older ones for dividends.
- **From the app:** on the Admin page, **Download new prices** downloads from Yahoo Finance directly into the
  database, at most once per 10 minutes. Those weeks are not in the CSVs, so commit refreshed CSVs eventually
  as well.
