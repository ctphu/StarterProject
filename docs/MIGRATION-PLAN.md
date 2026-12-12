# Database Migration Plan

## Principles

1. **One image across all environments:** EF Core migrations are compiled into the
   application image and never edited per environment.
2. **Behavior controlled by `ASPNETCORE_ENVIRONMENT`:**
   - **Development & Staging:** `Program.cs` runs `db.Database.MigrateAsync()` and
     seeds initial data automatically on startup when `!app.Environment.IsProduction()`.
   - **Production (Session 10):** Automatic migrations and seeding do not run on
     application startup. Migrations are applied explicitly as a controlled release step
     before or during deployment after taking a backup.

## Safe Rollout Rule (Expand / Contract)

Because the new container starts and serves traffic alongside or immediately after the old
container, every schema change must be **backward-compatible** with the previous image digest:

1. **Expand:** Add new nullable columns, tables, or indexes first in a PR and deploy to
   Staging (`smoke-test.sh` verifies schema + seed + API endpoints).
2. **Migrate & Switch:** Backfill data and update application code to read/write the new
   schema.
3. **Contract:** Remove deprecated columns or tables only in a later release after no
   running container references them.

## Handling Destructive Changes & Rollback

- **No destructive changes in a single step:** Dropping columns, renaming columns in place,
  or adding non-nullable columns without defaults is forbidden in one release because rolling
  back to the previous image digest would fail against the altered schema.
- **Recovery in Staging:** If a bad migration corrupts Staging data, reset the
  `devopslab-staging_mssql-data` volume and re-deploy the last known-good digest.
- **Recovery in Production:** Restore from the pre-migration database backup and re-deploy
  the previous known-good digest.

## Phase 1 · Expand Evidence

- **Pull Request:** `#27` — `feat(product-subtitle): add nullable Subtitle column to Products (expand)`
- **Migration:** `20261212053146_AddProductSubtitleToProducts` (adds nullable `Subtitle` column to `Products`)
- **Promoted Image Digest:** `sha256:b82e6a9fdc0138a68b578dbb1d1b9c239621ce80de937d64413b7d19ad3d6704`
- **Staging Deployment Date:** `2026-12-12`
- **Production Deployment Date:** `2026-12-12`
- **Backward-Compatibility Proof:** `PASS  the previous version still works on the new schema.` (verified against `sha256:b733a73575ef88158d232067036421e28f82ac34ed99b016f96b141204b11c0f`)

## Phase 2 · Migrate

- **Branch:** `feat/product-subtitle-migrate`
- **Idempotent Backfill Query:**
  ```sql
  UPDATE Products
  SET Subtitle = Name
  WHERE Subtitle IS NULL;
  ```

## Phase 3 · Contract

- **Branch:** `feat/product-subtitle-contract`
- **Pull Request:** `#29` — `feat: enforce non-null product subtitle in Phase 3 contract`
- **Migration:** `20261212164205_MakeProductSubtitleRequired` (tightens `Products.Subtitle` to `nvarchar(200) NOT NULL`)
- **Pre-Migration Staging Backup:** `/var/opt/mssql/backup/DevOpsLab-staging-20261212T171451Z-before-5ecdc0bc6331.bak`
- **Promoted Image Digest:** `sha256:5ecdc0bc6331a972630d6b381156c44234f4ffd24f622f7febb8bec587071a42`
- **Staging Deployment Date:** `2026-12-12`
- **Schema Verification (`sys.columns`):** `Subtitle` (`nvarchar`, `max_length = 400`, `is_nullable = 0`)
- **Backward-Compatibility Proof:** `PASS` against previous Phase 2 digest (`sha256:5f42527354300c4f4519b08038098f12e60add245db832fa260d8621100c0e01`)
