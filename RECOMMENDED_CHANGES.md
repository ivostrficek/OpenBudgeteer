# Recommended Changes for OpenBudgeteer

_Recommendations based on the repository audit performed on 2026-03-20._

## Prioritization legend

- **P0** — should be addressed first because it affects basic operability or safety
- **P1** — important correctness/maintainability issue
- **P2** — useful cleanup or medium-term improvement
- **P3** — optional refinement

---

## Summary priority list

| Priority | Recommendation | Why it matters |
|---|---|---|
| P0 | Refresh Docker assets and ship an official local compose stack including Redis | Current examples likely do not match the current runtime requirements |
| P0 | Decide and document the API security posture | The API appears unauthenticated in the inspected startup path |
| P1 | Fix the `APPSETTINGS_THEME` configuration constant typo | Current constant points to the culture key |
| P1 | Make auth/session expiry consistently honor configuration | One part of the login flow is hard-coded to 7 days |
| P1 | Add explicit health checks / startup readiness to containerized deployment | Startup currently relies on retry loops and implicit timing |
| P2 | Resolve the stale SQLite path: fully support it or remove/archive it | The repository currently signals mixed support |
| P2 | Refactor API service wiring to use endpoint injection / DI consistently | Reduces manual construction and clarifies lifetimes |
| P2 | Improve automated test hygiene | There is a skipped test and an analyzer warning |
| P3 | Consolidate and publish an explicit architecture/ops document set | The code is ahead of the docs |

---

## 1. P0 — Refresh Docker assets and ship an official local compose stack

### Evidence

- `OpenBudgeteer.Blazor/Program.cs` always registers Redis.
- `OpenBudgeteer.Blazor/Common/Extensions/RedisInitializationExtension.cs` throws if Redis is not online.
- `examples/compose-*.yaml` define a relational database but no Redis.
- `Dockerfile` exposes `8080` and `8081`, while example compose files map host `8081` to container `80`.

### Recommendation

Replace or supplement the current example compose files with an officially maintained local stack that includes:

- OpenBudgeteer app
- PostgreSQL or MariaDB/MySQL
- Redis
- correct container port mapping for the current image
- optional health checks
- a source-build path (`build:`) in addition to prebuilt image examples

### Expected impact

- removes onboarding friction
- reduces “works on paper but not from source” problems
- makes the repo self-serve for local evaluation

### Suggested implementation

- add `compose.local.yaml`
- update `README.md` quick start to point to it
- optionally keep provider-specific examples, but mark them as variants of the official local stack

---

## 2. P0 — Decide and document the API security posture

### Evidence

`OpenBudgeteer.API/Program.cs` exposes CRUD endpoints but the inspected startup code does not configure authentication or authorization.

### Recommendation

Choose one of these explicit positions:

1. **Internal-only API**
   - document that it is intended only behind trusted network controls
   - keep it disabled by default in public/self-hosted docs

2. **Supported external API**
   - add authentication/authorization
   - add input validation and rate limiting
   - document versioning and security expectations

### Expected impact

- prevents accidental unsafe exposure
- clarifies whether API hardening is required now or later

### Suggested implementation

- if public-facing: add token- or cookie-based auth, authorization policies, and security headers/rate limiting
- if internal-only: make that explicit in docs and container examples

---

## 3. P1 — Fix the `APPSETTINGS_THEME` constant typo

### Evidence

`OpenBudgeteer.Core.Data/ConfigurationKeyConstants.cs` contains:

- `public const string APPSETTINGS_THEME = "APPSETTINGS_CULTURE";`

### Recommendation

Change it to:

- `public const string APPSETTINGS_THEME = "APPSETTINGS_THEME";`

Then search for all theme-related configuration usage and align names/documentation.

### Expected impact

- removes a correctness bug
- prevents confusion for anyone trying to configure theme through constants or environment variables

---

## 4. P1 — Make authentication/session duration consistently honor configuration

### Evidence

- auth setup reads `APPSETTINGS_AUTH_SESSION_DAYS`
- `AuthenticationEndpoints.cs` hard-codes `ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)` during login

### Recommendation

Use a single source of truth for session length across:

- cookie expiration
- Redis session TTL
- any login/refresh logic

### Expected impact

- reduces configuration surprises
- avoids drift between cookie and server-side session behavior

### Suggested implementation

- inject/read `APPSETTINGS_AUTH_SESSION_DAYS` in the login endpoint or centralize auth options in a dedicated configuration object

---

## 5. P1 — Add explicit health checks and readiness-aware container startup

### Evidence

- database and Redis startup are guarded by retry loops in code
- compose examples do not express readiness for all required services

### Recommendation

Add:

- app health endpoint
- DB and Redis container health checks
- compose `depends_on` conditions tied to healthy services

### Expected impact

- more predictable startup
- fewer transient boot failures
- clearer operational status in local and hosted environments

---

## 6. P2 — Resolve the SQLite support story

### Evidence

- `OpenBudgeteer.Core.Data.Sqlite.Migrations` exists
- it targets `net8.0`
- it is not part of the active solution path
- runtime provider selection does not include SQLite

### Recommendation

Pick one:

1. **Restore SQLite as a supported runtime**
   - upgrade to `net9.0`
   - add provider wiring and tests
   - document it

2. **Retire SQLite artifacts**
   - archive or remove the project
   - remove ambiguous references in docs if any exist elsewhere

### Expected impact

- reduces support ambiguity
- lowers maintenance confusion

---

## 7. P2 — Refactor API startup to use DI consistently

### Evidence

`OpenBudgeteer.API/Program.cs` manually creates an `EFCoreServiceManager` after building the app, then captures service instances from it to map endpoints.

### Recommendation

Prefer endpoint injection or a DI-resolved manager/service pattern inside route handlers.

### Expected impact

- cleaner lifetimes
- easier testing and future cross-cutting concerns
- more idiomatic ASP.NET Core minimal API style

### Suggested implementation

- inject `IServiceManager` into handlers or map endpoints through extension methods/classes
- avoid manual service manager construction in startup

---

## 8. P2 — Improve automated test hygiene

### Evidence

During audit execution of `dotnet test OpenBudgeteer.sln --nologo`:

- tests passed
- one test is skipped as `Work in progress`
- one xUnit analyzer warning reports a public method not marked as `[Fact]`

### Recommendation

- fix the analyzer warning
- either complete or remove the skipped WIP test
- consider adding a small integration test that verifies startup config for Blazor + DB + Redis assumptions

### Expected impact

- cleaner CI signal
- fewer false positives in build health
- better confidence in operational behavior

---

## 9. P3 — Publish and maintain repo-local architecture/ops documentation

### Evidence

The current codebase is more informative than the top-level repo docs in this snapshot. The README is intentionally brief and redirects to external documentation.

### Recommendation

Keep a minimum set of documentation in-repo for:

- architecture overview
- supported databases
- required environment variables
- local Docker startup
- API security/support statement

### Expected impact

- easier onboarding
- easier contribution/review
- less drift between code and how people try to run it

---

## Suggested implementation order

### First pass

1. Fix Docker/local run assets
2. Clarify API security posture
3. Fix the theme constant typo
4. Align auth session expiry behavior

### Second pass

5. Add health checks/readiness
6. Clean up SQLite support ambiguity
7. Refactor API startup wiring
8. Clean up tests

### Third pass

9. Refresh README / in-repo architecture docs

---

## What I would change first if this were my project

If I were doing the first maintenance pass, I would make these concrete changes immediately:

1. Ship one official `compose.local.yaml` that actually runs the current Blazor app.
2. Fix the `APPSETTINGS_THEME` typo.
3. Make the login cookie expiry use `APPSETTINGS_AUTH_SESSION_DAYS`.
4. State clearly whether the API is public, internal, or experimental.
5. Either restore or retire SQLite support so the repo tells one consistent story.

Those five changes would deliver the biggest improvement in clarity and operator confidence for the least amount of engineering risk.


