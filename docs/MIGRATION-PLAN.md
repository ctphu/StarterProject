
# Migration Plan — `pricing`: `Price` → `ListPrice`, `SalePrice`

Team: Team 2 — Pricing   Authors: khinthuzaraung   Reviewed by: yuyukhine, kaungsattwin

---

## 1. The change

|                                         |                                                                                                                         |
| --------------------------------------- | ----------------------------------------------------------------------------------------------------------------------- |
| Table                                   | `Products`                                                                                                            |
| Old column                              | `Price`                                                                                                               |
| New column(s)                           | `ListPrice`, `SalePrice`                                                                                            |
| Why the change is needed (one sentence) | A promotion overwrites the regular price, so ending the promotion looks like a +66% change and the 50% rule rejects it. |

**What would happen if we did it in one step and then rolled the image back?**

> We drop `Price` (or make `ListPrice` NOT NULL) and deploy. We roll the image back to the previous version, which still reads and writes `Price`. The first request, `GET /api/products`, fails with a SQL error `Invalid column name 'Price'` (HTTP 500). Creating a product with the old version fails the same way.

## 2. Phase 1 · Expand

|                              |                                                                                         |
| ---------------------------- | --------------------------------------------------------------------------------------- |
| Pull request title           | `feat(pricing): add ListPrice and SalePrice (expand)`                                 |
| Migration name               | `ExpandPricing` (`20261218025045_ExpandPricing`)                                    |
| DDL we expect EF to generate | `ALTER TABLE Products ADD ListPrice decimal(18,2) NULL, SalePrice decimal(18,2) NULL` |
| Nullable? Default?           | Both nullable, no default                                                               |
| Application behaviour change | **None**                                                                          |

**How we prove the previous version still works** (command and expected last line):

```bash
bash scripts/verify-backward-compat.sh staging ghcr.io/khinthuzaraung131/starterproject@sha256:473af8a9e13a984c5e0913684278afe9fd0b054fcc7818002a3f5da1ce4de5f8
# expected: PASS  the previous version still works on the new schema.
```

Previous digest (from the Staging deployment record): `sha256:473af8a9e13a984c5e0913684278afe9fd0b054fcc7818002a3f5da1ce4de5f8`

## 3. Phase 2 · Migrate

|                                         |                                                                                                                            |
| --------------------------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| Pull request title                      | `feat(pricing): sale price and list price (migrate)`                                                                     |
| Backfill statement                      | `UPDATE Products SET ListPrice = Price WHERE ListPrice IS NULL`                                                          |
| Is the backfill safe to run twice? Why? | Yes. It only touches rows where `ListPrice IS NULL`; after the first run none are left, so a second run changes nothing. |
| What the new code **writes**      | old column: `Price = COALESCE(SalePrice, ListPrice)` ; new columns: `ListPrice`, `SalePrice`                         |
| What the new code **reads**       | `ListPrice`, `SalePrice`; when `ListPrice` is `NULL`, falls back to `Price`                                      |

**Why the old version keeps working during this phase:**

> `Price` is still present and is always kept equal to the effective price, so the old version reads a correct value and its writes succeed. The new columns are nullable, so the old version never has to supply them.

## 4. Phase 3 · Contract

|                    |                                                                                       |
| ------------------ | ------------------------------------------------------------------------------------- |
| Pull request title | `refactor(pricing): drop Price (contract)`                                          |
| DDL                | `ALTER COLUMN ListPrice decimal(18,2) NOT NULL`; `DROP COLUMN Price`              |
| Earliest date      | ____-__-__ (after Migrate has run in Production and the old version is retired) |

**Preconditions — every box ticked, with evidence, before the pull request is merged:**

- [ ] No version that reads `Price` is deployed in any environment — evidence: ________
- [ ] Drift query returns 0 in Staging — run on ________ by ________
- [ ] Drift query returns 0 in Production — run on ________ by ________
- [ ] Verified backup from the deployment that runs the Contract — file: ________

## 5. Drift

**Drift query:**

```sql
SELECT COUNT(*) FROM Products
WHERE ListPrice IS NULL
   OR Price <> COALESCE(SalePrice, ListPrice);
```

**If it returns rows:** which column is the truth, and which statement repairs them?

> Decision (team to confirm): while old and new versions run side by side, the old version handles some `price` calls and changes only `Price`. We decide the caller meant to change the **list price**, because in the new model `POST /price` changes the list price. So `Price` is the truth for those rows. The new list price replaces `ListPrice`; if the sale price is no longer below it, the sale ends.
>
> ```sql
> UPDATE Products
> SET ListPrice = Price,
>     SalePrice = CASE WHEN SalePrice < Price THEN SalePrice ELSE NULL END
> WHERE ListPrice IS NULL OR Price <> COALESCE(SalePrice, ListPrice);
>
> UPDATE Products SET Price = COALESCE(SalePrice, ListPrice)
> WHERE Price <> COALESCE(SalePrice, ListPrice);
> ```
>
> Then re-run the drift query; it must return 0.

## 6. Evidence log

| Phase    | Pull request | Digest promoted                                                             | Staging    | Production | Proof                                 |
| -------- | ------------ | --------------------------------------------------------------------------- | ---------- | ---------- | ------------------------------------- |
| Expand   | #34          | `sha256:dd992ba4967b52cdf6fd4f64d0530b7a6dbf969f5510d35d37318f830ae23958` | 2026-12-18 | 2026-12-18 | `verify-backward-compat.sh` PASS    |
| Migrate  | #37          | `sha256:b2571e79ec7793bbaa55ba7611d08c65b9f3c4ffdbbdd6262b017ef73073def9` | 2026-12-18 | 2026-12-18 | drift = 0 (after 1 repair in Staging) |
| Contract | #            | `sha256:…`                                                               | date       | date       | preconditions ticked                  |

Expand: commit `c052820`, run #87 (staging and production green). Same digest in both environments (`docker ps`: image `dd992ba4967b`). The production deployment of run #87 was **not gated**: the environment's reviewers had not been saved yet. The gate is shown on run #90 (see the appendix).

Migrate: PR #37, commit `411383b`, run #94 (staging and production green). Migration `20261218075708_MigratePricing` (data only: the backfill statement of section 3). Production deployment approved by 2500IT10010 (no comment on the approval) after the 1 minute wait timer.

Drift query after the Migrate release, 2026-12-18: Staging = 1, Production = 0. The one row was `COMPAT-1797588858` (price 1.00, ListPrice NULL): a probe product that `verify-backward-compat.sh` created through the previous (Expand) version after the backfill had run. Repaired in Staging with the drift-repair statement of section 5 (1 row affected). Second check: Staging = 0, Production = 0.

Fault-injection switch (Session 11): PR #38, commit `2957f0b`, run #97, digest `sha256:f182fb3587460d93a13e9d98fe337e352d5776420cd267803803dc7465b21936`. It contains the Migrate phase. Production deployment approved by 2500IT10010 (comment: "Checked that the switch is off by default and that /healthz is not affected.").

Output of the manual proof on 2026-12-18:

```
== Backward compatibility on staging
      schema   as migrated for  sha256:dd992ba4967b52cdf6fd4f64d0530b7a6dbf969f5510d35d37318f830ae23958
      old app  sha256:473af8a9e13a984c5e0913684278afe9fd0b054fcc7818002a3f5da1ce4de5f8
      port     8089 (temporary)
-- 1. old version, smoke test (reads)
  5 passed, 0 failed
  SMOKE TEST PASSED
-- 2. old version writes a product; current version reads it back
      created COMPAT-1797563900 through the old version, read back through the current version
PASS  the previous version still works on the new schema.
      Rolling the IMAGE back is still possible after this migration.
```

Migrations in Production after the Expand:
`20261003034021_InitialCreate`, `20261212053146_AddProductSubtitleToProducts`,
`20261212164205_MakeProductSubtitleRequired`, `20261218025045_ExpandPricing`.

## General rules

1. **One image across all environments:** EF Core migrations are compiled into the image
   and applied by the pipeline (`/app/efbundle`, after a verified backup), before the new
   version starts. The application migrates itself only in Development.
2. **Every migration must leave the previous version working.** A migration may add; it may
   not rename, drop or tighten until no running version depends on the old shape.
3. **Expand → Migrate → Contract are three separate pull requests and three separate
   promotions to Production.**
4. **Recovery:** Staging: reset the `devopslab-staging_mssql-data` volume and re-deploy the
   last known-good digest. Production: restore the pre-migration backup and re-deploy the
   previous known-good digest.

## Appendix — practice run: Subtitle (not Team 2's track)

Before the Pricing work, the team practised the three phases on a made-up `Subtitle`
column. It was merged and deployed in Staging and Production on 2026-12-12 and stays in the schema.

- Expand: PR #27 `feat(product-subtitle): add nullable Subtitle column to Products (expand)`, migration `20261212053146_AddProductSubtitleToProducts`, digest `sha256:b82e6a9fdc0138a68b578dbb1d1b9c239621ce80de937d64413b7d19ad3d6704`; proof `PASS` against `sha256:b733a73575ef88158d232067036421e28f82ac34ed99b016f96b141204b11c0f`.
- Migrate: backfill `UPDATE Products SET Subtitle = Name WHERE Subtitle IS NULL;` (idempotent).
- Contract: migration `20261212164205_MakeProductSubtitleRequired` (`Subtitle` is now NOT NULL); fix #31 defaults a missing subtitle to the product name on create.

Production deployment of the Expand (run #87) ran before the environment's reviewers were saved, so it was not gated. The gate was then enabled and shown on run #90 (re-run of deploy-production, same image): approved by Kaung-Satt-Win ("reviewed") after the 1 minute wait timer.
