# Environments

One image, promoted by digest. Everything below comes from the environment,
never from the image.

| Setting                    | Development (Compose)           | Staging                                                                                                              | Production (Session 10)   | Source                         |
| -------------------------- | ------------------------------- | -------------------------------------------------------------------------------------------------------------------- | ------------------------- | ------------------------------ |
| `ASPNETCORE_ENVIRONMENT` | Development                     | Staging                                                                                                              | Production                | environment **variable** |
| Host port                  | 8080                            | 8081 (`API_PORT`)                                                                                                  | 8082                      | environment **variable** |
| Database password          | `.env` (git-ignored)          | `MSSQL_SA_PASSWORD`                                                                                                | `MSSQL_SA_PASSWORD`     | environment **secret**   |
| Database                   | Compose volume `devopslab_…` | volume `devopslab-staging_mssql-data`                                                                              | its own volume            | —                             |
| Image                      | built locally                   | `ghcr.io/khinthuzaraung131/starterproject@sha256:26ef2f248b8a495856a0362b846d1388d11670af20e82607201d8a4a66354409` | **the same digest** | `publish` job output         |

## How a change reaches Staging

1. A pull request is merged to `main`
2. `build-and-test`, `sast`, `supply-chain` — any red one ends it here
3. `publish` pushes the scanned image and outputs its **digest**
4. `deploy-staging` (self-hosted runner, environment `staging`):
   verify provenance → `scripts/deploy.sh staging <image>@<digest>` → smoke test
5. Smoke test red → the job fails → nothing is promoted further

Staging host: MacBook Air, runner **Khins-MacBook-Air**, label `devopslab-host`.
To see what is running: `docker ps`, or the latest *Staging deployment* run summary.

## Session 8 configuration audit notes

- `appsettings.json` — `Server=localhost,1433;...Encrypt=False`: local default with no
  password. Overridden everywhere else by `ConnectionStrings__Default`, which carries
  the real server and password from a secret.
- `launchSettings.json` — `http://localhost:5080`: used only by `dotnet run` on a
  developer machine. Not part of the image; the container listens on 8080.
- `Program.cs` — `if (!app.Environment.IsProduction())`: migrations and seed data run
  automatically in Development and Staging, never in Production. The behaviour is chosen
  by `ASPNETCORE_ENVIRONMENT`, not by anything baked into the image, so the same
  image behaves correctly in each environment.
- Remaining matches for `prod` are the word `Product` (class and table names) and the
  EF Core `ProductVersion` annotation. Not environment settings.
