# PaperTrade

ETF paper trading simulator: ASP.NET Core 9 API in `backend/`, Angular 22 app in `frontend/`.

**The build plan, fixed decisions, conventions and progress log are in [AGENT_SPEC.md](AGENT_SPEC.md). Read it
before making changes and keep its Progress log and Decision log up to date.**

Key commands (repo root, Git Bash):

- Backend run: `cd backend/PaperTrade.Api && ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile`
  (`https://localhost:5001`, Swagger at `/swagger`)
- Backend build/test: `dotnet build backend/PaperTrade.sln` / `dotnet test backend/PaperTrade.sln`
- Frontend: `cd frontend && npx ng serve` / `npx ng build` / `npx ng test --watch=false`
- Regenerate API types (backend must be running): `cd frontend && npm run api:generate`
- Migrations (always PostgreSQL via `Data/DesignTimeDbContextFactory.cs`), from `backend/PaperTrade.Api`:
  `dotnet ef migrations add <Name>`; apply with `dotnet ef database update --connection "<conn>"`
- Backend warnings are errors (`TreatWarningsAsErrors` in both csproj files)
