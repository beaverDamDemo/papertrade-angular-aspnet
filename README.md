# asp-net-demo-portal-api

REST API (ASP.NET Core, .NET 9) that works with Aiven PostgreSQL.

## Features

- login and register (JWT)
- todos per user
- admin-only user list
- websocket with simulated pilot/tower messages (`/pilot-tower/pilot-tower-messages`)
- health check at `/health` (includes a database check)

## Environments

- **Development**: in-memory database (`"UseInMemory": true`), Swagger at `/swagger`.
- **Production**: Aiven PostgreSQL (`"UseInMemory": false`), no Swagger.

## Configuration

`appsettings.Development.json` and `appsettings.Production.json` are not in git because they hold secrets.
Copy `appsettings.ExampleDevelopment.json` / `appsettings.ExampleProduction.json` and fill them in,
or use user-secrets / environment variables (`Jwt__SecretKey`, `ConnectionStrings__PostgresConnection`, ...).

| Setting | Where | Notes |
|---|---|---|
| `Jwt:SecretKey` | secret | at least 32 bytes; the app will not start without it |
| `Jwt:Issuer`, `Jwt:Audience` | `appsettings.json` | tokens with other values are rejected |
| `Jwt:ExpiryHours` | optional | default 24 |
| `ConnectionStrings:PostgresConnection` | secret | only when `UseInMemory` is false |
| `Cors:AllowedOrigins` | per environment | list of frontend URLs; in Development an empty list allows any origin |
| `RateLimiting:AuthPermitsPerMinute` | optional | login/register requests per IP per minute, default 10 |
| `SeedAdmin:Email`, `SeedAdmin:Password`, `SeedAdmin:Username` | secret, optional | creates (or promotes) an Admin user at startup |

## Database migrations (PostgreSQL)

Migrations are in `Migrations/`. They are not applied automatically. Apply them with:

```
dotnet ef database update
```

The command uses your normal configuration, so `UseInMemory` must be `false` and the connection string set,
for example with environment variables:

```
$env:UseInMemory="false"; $env:ConnectionStrings__PostgresConnection="<connection string>"; dotnet ef database update
```

After changing a model, add a migration the same way: `dotnet ef migrations add <Name>`.

If your database already has the tables from before the migrations existed, see the note in the
`InitialCreate` section below before running `database update`.

### InitialCreate on an existing database

`InitialCreate` creates `AspNetUsers` and `Todos`. On a database that already has these tables it will fail
with "relation already exists". In that case either:

- start from an empty database, or
- add the unique email index by hand (`CREATE UNIQUE INDEX "IX_AspNetUsers_Email" ON "AspNetUsers" ("Email");`),
  make sure the `Todos.UserId` foreign key has `ON DELETE CASCADE`, and then mark the migration as applied:
  `INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('<migration id>', '9.0.9');`
  where `<migration id>` is the file name of the migration without `.cs` (for example `20261219191211_InitialCreate`).

## Errors

All error responses use the standard ProblemDetails format (`application/problem+json`):
`{ "title": "...", "status": 400, ... }`. Validation errors also have an `errors` object with messages per field,
for example `{ "errors": { "Email": ["Email is already registered."] } }`.
