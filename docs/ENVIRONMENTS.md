# Environments

One image, promoted by digest. Everything that differs between environments
comes from the environment, **never from the image**.

| Setting | Development (Compose) | Staging (Session 9) | Production (Session 10) | Source |
|---|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development` | `Staging` | `Production` | environment variable |
| `ConnectionStrings__Default` | built by `docker-compose.yml` from `.env` | built by `deploy/compose.yml` from the Environment secret `MSSQL_SA_PASSWORD` | the same, with Production's own secret | secret |
| Database password (`MSSQL_SA_PASSWORD`) | `.env` (git-ignored) | GitHub Environment `staging` — secret | GitHub Environment `production` — secret | secret |
| `ASPNETCORE_HTTP_PORTS` | `8080` | `8080` | `8080` | environment variable (image default) |
| Published port | `8080` (`API_PORT`) | `8081` | `8082` | environment variable |
| Image | built locally (`devopslab-api:local`) | `ghcr.io/ctphu/starterproject@sha256:<digest>` | **the same digest** that passed Staging | registry |

## What the search found, and what we decided

Search used: `grep -rn -i -E 'localhost|staging|production|prod|\.internal|:1433' src/ --include=*.cs --include=*.json`
(hits for the word *Product* are noise and are not listed).

| Hit | Decision |
|---|---|
| `src/DevOpsLab.WebApi/appsettings.json` — `Server=localhost,1433;…` (no password) | A **default for local development**. Every other environment overrides it with `ConnectionStrings__Default`. The password is never in the file. |
| `src/DevOpsLab.WebApi/Properties/launchSettings.json` — `http://localhost:5080` | Used only by `dotnet run` on a developer machine. Not part of the image. |
| `src/DevOpsLab.WebApi/Program.cs` — `if (!app.Environment.IsProduction())` migrates and seeds at startup | Acceptable **until Session 10**. From Session 10 migrations are promoted through the pipeline, and this block must stop running outside Development. |
| `src/DevOpsLab.WebApi/Program.cs` — `app.Environment.EnvironmentName` returned by `GET /` | Reads the environment name; does not branch on it. Good: it lets a smoke test confirm *where* it is talking to. |

## How a change reaches each environment

| Environment | How | Status |
|---|---|---|
| Development | `docker compose up -d --build` on a developer machine | in use |
| Staging | merge to `main` → `publish` → `deploy-staging` deploys the digest | **Session 9** — update this row when the job exists |
| Production | the same digest, after Staging is green and a reviewer approves | **Session 10** |
