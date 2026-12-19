
# Environments

One image, promoted by digest. Everything below comes from the environment,
never from the image.

| Setting                                | Development (Compose)           | Staging                                                                                                              | Production                                                                     | Source                         |
| -------------------------------------- | ------------------------------- | -------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------ | ------------------------------ |
| `ASPNETCORE_ENVIRONMENT`             | Development                     | Staging                                                                                                              | Production                                                                     | environment **variable** |
| Host port (public proxy)               | 8080                            | 8081 (`API_PORT`)                                                                                                  | 8082 (`API_PORT`)                                                            | environment **variable** |
| Blue colour port (`127.0.0.1` only)  | —                              | 8181                                                                                                                 | 8182                                                                           | `deploy/compose.yml`         |
| Green colour port (`127.0.0.1` only) | —                              | 8281                                                                                                                 | 8282                                                                           | `deploy/compose.yml`         |
| Database password                      | `.env` (git-ignored)          | `MSSQL_SA_PASSWORD`                                                                                                | `MSSQL_SA_PASSWORD` (a different value)                                      | environment **secret**   |
| Demo data (`SEED_DEMO_DATA`)         | always seeded                   | always seeded                                                                                                        | `true` (set on purpose)                                                      | environment **variable** |
| Database                               | Compose volume `devopslab_…` | volume `devopslab-staging_mssql-data`                                                                              | volume `devopslab-production_mssql-data`                                     | —                             |
| Who can deploy                         | anyone                          | any green `main` run, automatically                                                                                | **named reviewers** approve each run                                     | environment protection rules   |
| Required reviewers                     | —                              | none                                                                                                                 | 2500IT10010, Kaung-Satt-Win  (the person who triggered the run cannot approve) | environment `production`     |
| Wait timer                             | —                              | none                                                                                                                 | 1 minute                                                                       | environment `production`     |
| Deployment branches                    | —                              | `main` only                                                                                                        | `main` only                                                                  | environment rules              |
| Image (digest running on 2026-12-18)   | built locally                   | `ghcr.io/khinthuzaraung131/starterproject@sha256:dd992ba4967b52cdf6fd4f64d0530b7a6dbf969f5510d35d37318f830ae23958` | **the same digest**                                                      | `publish` job output         |

## How a change reaches Staging and Production

1. A pull request is merged to `main`
2. `build-and-test`, `sast`, `supply-chain` — any red one ends it here
3. `publish` pushes the scanned image and outputs its **digest**
4. `deploy-staging` (self-hosted runner, environment `staging`):
   verify provenance → `scripts/deploy.sh staging <image>@<digest>`
   → smoke test → verify the previous version (standby colour) still works next to the new one
   → record `bluegreen.sh status staging` in the run summary
5. Any red step → the job fails → nothing is promoted further
6. `deploy-production` only starts after `deploy-staging` is green, and then **waits**
   for a named reviewer (Review deployments → `production` → Approve and deploy)
7. After approval and the wait timer: the same `scripts/deploy.sh production <image>@<digest>`,
   the same digest, the same migration bundle, then the smoke test

`deploy.sh` runs Blue-Green deployments behind an Nginx reverse proxy (`proxy` owns the
public port; `api-blue` and `api-green` share the single database). Traffic moves with
`nginx -s reload` without dropping connections, and the previous colour stays running as
the standby for instant rollback: `bash scripts/bluegreen.sh switch <environment> <standby colour>`.

Host: MacBook Air, runner **Khins-MacBook-Air**, label `devopslab-host`. Staging and
Production run side by side on that machine (proxy ports 8081 and 8082; internal colour
ports 8181/8281 and 8182/8282).
To see what is running: `bash scripts/bluegreen.sh status staging`, `docker ps`, or the
latest *Staging deployment* / *Production deployment* run summary.

## Session 8 configuration audit notes

- `appsettings.json` — `Server=localhost,1433;...Encrypt=False`: local default with no
  password. Overridden everywhere else by `ConnectionStrings__Default`, which carries
  the real server and password from a secret.
- `launchSettings.json` — `http://localhost:5080`: used only by `dotnet run` on a
  developer machine. Not part of the image; the container listens on 8080.
- `Program.cs` (since Session 10) — the application migrates its own database only in
  Development. In Staging and Production the pipeline applies migrations before the new
  version starts (`/app/efbundle`, after a verified backup). Demo data is seeded outside
  Production, and in Production only when `SEED_DEMO_DATA` is `true`.
- Remaining matches for `prod` are the word `Product` (class and table names) and the
  EF Core `ProductVersion` annotation. Not environment settings.
