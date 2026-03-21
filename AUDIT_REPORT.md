# OpenBudgeteer Audit Report

_Audited from the repository snapshot on 2026-03-20._

## 1. Executive summary

OpenBudgeteer is a multi-project **.NET 9** solution centered on a **Blazor Server** application (`OpenBudgeteer.Blazor`) with an additional **minimal API** project (`OpenBudgeteer.API`). The application follows a layered structure:

- **UI / host**: Blazor Server app with MudBlazor components
- **Domain / MVVM**: `OpenBudgeteer.Core`
- **Data contracts**: `OpenBudgeteer.Core.Data.Contracts`
- **Data access + business services**: repository and EF Core service projects
- **Persistence**: EF Core entities and provider-specific migrations for **MySQL/MariaDB** and **PostgreSQL**
- **State/config cache**: **Redis**, used by the Blazor app for settings, theme state, and authentication/session support

### Current health snapshot

- Solution restore/build/test is healthy from source.
- `dotnet test OpenBudgeteer.sln --nologo` completed successfully during this audit.
- Test summary observed during audit: **139 total / 138 passed / 1 skipped / 0 failed**.
- One xUnit analyzer warning is present in `OpenBudgeteer.Core.Test/Tests/PageViewModels/TransactionPageViewModelTest.cs`.

### High-level conclusion

The codebase is in a generally maintainable state and has a sensible separation of concerns, but the operational story is currently weaker than the code structure:

- the shipped Docker examples appear **out of date** relative to the current runtime requirements,
- Redis is now a **hard dependency** for the Blazor app,
- there are a few signs of drift or partial modernization,
- and a small number of configuration / deployment inconsistencies should be fixed before relying on the repo as self-documenting.

---

## 2. Scope and evidence reviewed

The audit is based on direct inspection of these areas of the repository:

- solution and project files: `OpenBudgeteer.sln`, `*.csproj`
- runtime entrypoints: `OpenBudgeteer.Blazor/Program.cs`, `OpenBudgeteer.API/Program.cs`
- configuration: `OpenBudgeteer.Blazor/appsettings.json`, `OpenBudgeteer.Core.Data/ConfigurationKeyConstants.cs`, `examples/example.env`
- persistence: `OpenBudgeteer.Core.Data.Entities/DatabaseContext.cs`, entity models under `OpenBudgeteer.Core.Data.Entities/Models/`
- database bootstrap and connectors: `OpenBudgeteer.Core.Data/Initialization/*`, `OpenBudgeteer.Core.Data/Connection/*`
- service layer: `OpenBudgeteer.Core.Data.Services/*`
- Docker assets: `Dockerfile`, `API.Dockerfile`, `examples/compose-*.yaml`
- tests: `OpenBudgeteer.Core.Test/*`

Note: the `README.md` references GitHub Actions workflow badges, but workflow definitions were **not present in the provided workspace snapshot**, so CI/CD implementation was not audited directly.

---

## 3. Solution structure

## 3.1 Projects in the solution

From `OpenBudgeteer.sln`, the main projects are:

- `OpenBudgeteer.Blazor` — primary web application
- `OpenBudgeteer.API` — separate minimal API host
- `OpenBudgeteer.Core` — domain/view model logic
- `OpenBudgeteer.Core.Test` — unit tests
- `OpenBudgeteer.Core.Data` — database initialization/configuration layer
- `OpenBudgeteer.Core.Data.Contracts` — service/repository interfaces
- `OpenBudgeteer.Core.Data.Repository` — repository implementations
- `OpenBudgeteer.Core.Data.Services` — EF Core backed service implementations
- `OpenBudgeteer.Core.Data.Entities` — entity model + `DatabaseContext`
- `OpenBudgeteer.Core.Data.MySql.Migrations` — MySQL/MariaDB EF migrations
- `OpenBudgeteer.Core.Data.Postgres.Migrations` — PostgreSQL EF migrations

There is also an additional `OpenBudgeteer.Core.Data.Sqlite.Migrations` project in the repo, but it is not part of the audited runtime path and is not wired into the current database initialization logic.

## 3.2 Architectural style

The repository is effectively split into these layers:

1. **Host/UI layer**
   - Blazor Server app and components
   - API host for external CRUD-style access
2. **Application/domain layer**
   - MVVM-style page/entity view models
   - business rules around buckets, rules, imports, recurring transactions
3. **Persistence abstraction layer**
   - repository and service contracts
4. **Persistence implementation layer**
   - EF Core repositories/services
   - provider-specific connection/bootstrap logic
5. **Infrastructure/state layer**
   - relational database
   - Redis
   - Docker images

This is a clear and understandable structure for a self-hosted line-of-business app.

---

## 4. How the software is built

## 4.1 Target framework and libraries

### Core platform

- Target framework: **`net9.0`** for the primary solution projects
- C# language version: **13**
- Nullable reference types: enabled in the main projects

### Notable libraries

- **MudBlazor** for the Blazor UI
- **Blazor-ApexCharts** for reporting visuals
- **DotNetEnv** for `.env` loading
- **Entity Framework Core 9** for data access
- **Pomelo.EntityFrameworkCore.MySql** for MySQL/MariaDB
- **Npgsql.EntityFrameworkCore.PostgreSQL** for PostgreSQL
- **StackExchange.Redis** for Redis integration
- **Microsoft.Extensions.Identity.Core** for password hashing/auth helpers
- **xUnit** for tests
- **Scalar.AspNetCore** + OpenAPI support for API documentation

## 4.2 Build entrypoints

### Blazor application

`OpenBudgeteer.Blazor/Program.cs` builds the main application. It:

- loads `.env` plus standard configuration,
- adds Razor Pages and interactive server components,
- configures logging,
- registers the relational database,
- registers a hosted migration service,
- registers Redis,
- registers authentication,
- registers the service manager and UI-facing singleton services.

### API application

`OpenBudgeteer.API/Program.cs` is a separate minimal API host. It:

- enables OpenAPI generation,
- registers the relational database,
- registers `IServiceManager` backed by `EFCoreServiceManager`,
- maps CRUD endpoints for accounts, transactions, recurring transactions, buckets, groups, rules, movements, and import profiles.

## 4.3 Configuration sources

The Blazor app explicitly composes configuration in this order:

1. `.env` via `DotNetEnv`
2. default host configuration / `appsettings.json`
3. environment variables / CLI overrides already present in the builder configuration

This means the app is well suited to container deployment and local `.env`-based development.

## 4.4 Docker build pipeline

### `Dockerfile`

The default root `Dockerfile` builds the **Blazor application**:

- base image: `mcr.microsoft.com/dotnet/aspnet:9.0`
- build image: `mcr.microsoft.com/dotnet/sdk:9.0`
- publishes `OpenBudgeteer.Blazor.csproj`
- final entrypoint: `dotnet OpenBudgeteer.dll`

### `API.Dockerfile`

Builds the **API application** separately:

- base image: `mcr.microsoft.com/dotnet/aspnet:9.0-alpine`
- installs ICU data/libraries for globalization
- publishes `OpenBudgeteer.API.csproj`
- final entrypoint: `dotnet OpenBudgeteer.API.dll`

---

## 5. Runtime architecture

## 5.1 Primary runtime: Blazor Server

The application appears to be intended primarily as a **server-side rendered interactive Blazor app**.

Navigation/modules visible from `OpenBudgeteer.Blazor/Shared/NavMenu.razor`:

- Home
- Account
- Transaction
- Bucket
- Import
- Report
- Rules
- Data Consistency
- Settings
- Info

The UI is paired with MVVM-style page view models in `OpenBudgeteer.Core/ViewModels/PageViewModels/`.

## 5.2 Optional runtime: separate API

`OpenBudgeteer.API` exposes direct CRUD-style endpoints under groups such as:

- `/account`
- `/transaction`
- `/recurring`
- `/bucket`
- `/group`
- `/rules`
- `/movement`
- `/import`

The API also exposes OpenAPI/Scalar docs.

### Observation

The API currently appears functionally useful, but it does **not** show any authentication or authorization setup in the inspected `Program.cs`. If this is intended for anything beyond trusted internal use, that is a significant hardening gap.

## 5.3 Service composition

The data access path is:

- UI/API host
- `IServiceManager`
- EF Core service classes in `OpenBudgeteer.Core.Data.Services/EFCore`
- generic business services in `OpenBudgeteer.Core.Data.Services/Generic`
- repositories in `OpenBudgeteer.Core.Data.Repository`
- EF Core `DatabaseContext`

This is more layered than strictly necessary, but it keeps business rules out of the host projects.

---

## 6. Data structure and persistence model

## 6.1 Supported databases in the active runtime

The current runtime initialization supports:

- **MariaDB**
- **MySQL**
- **PostgreSQL**

This is implemented in `OpenBudgeteer.Core.Data/Initialization/DatabaseInitializationExtensions.cs` through provider selection and connector binding.

### Important note

Although there is a `OpenBudgeteer.Core.Data.Sqlite.Migrations` project in the repository, **SQLite is not supported by the currently wired runtime provider selection**.

## 6.2 Database bootstrap behavior

The app does more than just open a connection:

1. Reads provider and connection info from config
2. Validates connectivity via raw TCP checks
3. Validates database accessibility
4. Optionally creates the database/user when a root password is supplied
5. Registers EF Core provider and migrations assembly
6. For the Blazor app, runs `context.Database.MigrateAsync()` on startup
7. Optionally loads demo data when `APPSETTINGS_DEMO_DATA=true`

## 6.3 Core entities

The data model is relatively compact and easy to follow.

### `Account`

Represents a bank/account container.

Fields:
- `Id`
- `Name`
- `IsActive`

### `BankTransaction`

Represents a concrete imported/manual transaction.

Fields:
- `Id`
- `AccountId`
- `TransactionDate`
- `Payee`
- `Memo`
- `Amount`
- child collection: `BudgetedTransactions`

### `RecurringBankTransaction`

Recurring template that can generate future `BankTransaction` instances.

Fields:
- `Id`
- `AccountId`
- `RecurrenceType`
- `RecurrenceAmount`
- `FirstOccurrenceDate`
- `Payee`
- `Memo`
- `Amount`

Behavior:
- computes future occurrence dates,
- can materialize itself into a concrete `BankTransaction`.

### `BucketGroup`

Logical grouping/order container for buckets.

Fields:
- `Id`
- `Name`
- `Position`
- child collection: `Buckets`

### `Bucket`

Core budgeting category.

Fields:
- `Id`
- `Name`
- `BucketGroupId`
- `ColorCode`
- `TextColorCode`
- `ValidFrom`
- `IsInactive`
- `IsInactiveFrom`
- `IsHiddenFromSummaries`
- non-mapped helper: `CurrentVersion`
- child collections: `BucketVersions`, `BudgetedTransactions`, `BucketMovements`

### `BucketVersion`

Versioned budgeting configuration for a bucket.

Fields:
- `Id`
- `BucketId`
- `Version`
- `BucketType`
- `BucketTypeXParam`
- `BucketTypeYParam`
- `BucketTypeZParam`
- `Notes`
- `ValidFrom`

This is one of the more interesting design choices in the system: **bucket configuration is versioned over time**, which allows month-sensitive behavior/history.

### `BudgetedTransaction`

Join/assignment entity connecting a `BankTransaction` to a `Bucket` with an amount.

Fields:
- `Id`
- `TransactionId`
- `BucketId`
- `Amount`

This lets a single transaction be split across multiple buckets.

### `BucketMovement`

Represents direct balance movement affecting a bucket.

Fields:
- `Id`
- `BucketId`
- `Amount`
- `MovementDate`

### `ImportProfile`

Stores CSV import mapping rules.

Fields include:
- profile/account identity
- header row and delimiters
- date and number formats
- source column names
- credit column handling
- amount cleanup settings

### `BucketRuleSet`

Represents an auto-categorization ruleset targeting a bucket.

Fields:
- `Id`
- `Priority`
- `Name`
- `TargetBucketId`
- child collection: `MappingRules`

### `MappingRule`

Atomic comparison rule used by a ruleset.

Fields:
- `Id`
- `BucketRuleSetId`
- `ComparisonField`
- `ComparisonType`
- `ComparisonValue`

The code documents comparison semantics inline, e.g. payee/memo/amount matching and equal/contains-style operators.

## 6.4 Entity relationships

At a conceptual level:

- one `Account` → many `BankTransaction`
- one `Account` → many `RecurringBankTransaction`
- one `BucketGroup` → many `Bucket`
- one `Bucket` → many `BucketVersion`
- one `Bucket` → many `BudgetedTransaction`
- one `Bucket` → many `BucketMovement`
- one `BankTransaction` → many `BudgetedTransaction`
- one `BucketRuleSet` → many `MappingRule`
- one `BucketRuleSet` → one target `Bucket`
- one `ImportProfile` → one `Account`

## 6.5 Business-rule observations from the service layer

The generic service classes capture several domain rules:

- **Bucket versioning** is created/updated based on `ValidFrom` month boundaries.
- **System buckets** are identified by fixed GUIDs.
- **Buckets with history** cannot simply be deleted; some are closed/inactivated instead.
- **Transactions** can carry bucket assignments, and updates replace previous assignments.
- **Recurring transactions** can generate pending concrete transactions for a selected month.
- **Rulesets** support mapping-rule lifecycle management.

This indicates the domain logic is mostly concentrated in the service layer rather than in the Blazor pages.

---

## 7. Redis and state management

The Blazor app requires Redis through `AddRedis(...)` in `OpenBudgeteer.Blazor/Program.cs`.

Redis is used for:

- app settings persistence (`AppSettingService`)
- theme persistence (`MudThemeService`)
- authentication/session storage (`AppAuthenticationService`)

### Operational implication

**Redis is not optional for the current Blazor app startup path.** If Redis is offline, startup throws `InvalidOperationException("Redis database is not online.")`.

This is the main reason the existing Docker examples deserve scrutiny: they provision a database, but not Redis.

---

## 8. Authentication model

Authentication is optional and configuration-driven.

Relevant settings:
- `APPSETTINGS_AUTH_ENABLED`
- `APPSETTINGS_AUTH_USERNAME`
- `APPSETTINGS_AUTH_PASSWORD`
- `APPSETTINGS_AUTH_SESSION_DAYS`

Behavior:

- when disabled, a permissive fallback auth policy is registered so `[Authorize]` does not break routing,
- when enabled, cookie auth is configured,
- credentials are validated against configured username + password hash cached in Redis,
- login/logout endpoints are mapped under `/auth/login` and `/auth/logout`.

### Observation

The session duration is configurable in service setup, but `AuthenticationEndpoints.cs` currently hard-codes cookie expiration to **7 days** during sign-in instead of using the configured value. That is a correctness/consistency issue.

---

## 9. Testing and quality signals

## 9.1 Tests present

`OpenBudgeteer.Core.Test` contains:

- database-oriented tests
- page view model tests
- repository/service mocks
- test data/resources for import handling

This is a good sign: the project has meaningful automated test coverage for core logic.

## 9.2 Verified test result during audit

Command run:

```bash
dotnet test OpenBudgeteer.sln --nologo
```

Observed result:

- build succeeded
- 0 test failures
- 1 skipped test (`Work in progress`)
- 1 analyzer warning about a public method not marked with `[Fact]`

---

## 10. Deployment and operations audit

## 10.1 Existing container assets

The repository includes:

- `Dockerfile` for the Blazor app
- `API.Dockerfile` for the API
- example compose files for MariaDB/MySQL/Postgres under `examples/`

## 10.2 Findings on Docker examples

### Finding A — Redis dependency is missing

The example compose files define:
- the OpenBudgeteer container
- a relational database
- a database admin UI

But they **do not define Redis**, while the current Blazor application startup always registers Redis and fails if it is unavailable.

### Finding B — application port mapping appears stale

The example files map host port `8081` to container port `80`, but the current root `Dockerfile` exposes **`8080`** and **`8081`**, not `80`.

That suggests the examples were authored for an older container/runtime shape and may not work unchanged with the current image.

### Finding C — examples use prebuilt image naming, not a reproducible local build path

The examples use `image: openbudgeteer:pre-release`, which is not the most direct path for local reproducible development from source.

---

## 11. Risks, gaps, and notable inconsistencies

## 11.1 Confirmed inconsistencies

### 1. Incorrect theme configuration constant

In `OpenBudgeteer.Core.Data/ConfigurationKeyConstants.cs`:

- `APPSETTINGS_THEME` is defined as `"APPSETTINGS_CULTURE"`

That is almost certainly a typo and means theme configuration cannot be addressed through a distinct constant.

### 2. Docker examples lag behind current app requirements

See section 10.2.

### 3. SQLite migration project appears stale / partially disconnected

- `OpenBudgeteer.Core.Data.Sqlite.Migrations.csproj` targets **net8.0**, unlike the rest of the main solution on net9.0
- current runtime provider selection does not support SQLite
- solution file does not include the SQLite migrations project

This suggests historical or partial support rather than an active supported path.

### 4. API auth hardening is absent in the inspected startup path

The API is easy to use, but presently looks unauthenticated from the inspected code.

### 5. Manual service manager instantiation in API startup

`OpenBudgeteer.API/Program.cs` creates a manual `EFCoreServiceManager` instance outside normal endpoint injection. It works, but it is less idiomatic and makes lifetime/observability patterns less consistent.

## 11.2 Operational risks

- startup is sensitive to both DB and Redis availability
- app/database startup ordering depends on connectivity retry logic rather than explicit health orchestration
- container examples are likely to confuse first-time local operators
- auth credentials are config-based and simple, appropriate for self-hosted use but not strong enough for exposed/public deployment without additional controls
- the validated container run emitted ASP.NET Data Protection warnings indicating encryption keys are stored inside the container filesystem and are not persisted by default, so cookie/session continuity may be lost across container recreation

---

## 12. Overall assessment

## Strengths

- clean multi-project layering
- EF Core-backed data model is compact and understandable
- business rules are separated from UI hosts
- test suite is present and currently green
- both UI and API runtimes exist
- provider-specific migrations are organized clearly

## Weaknesses

- deployment docs/assets are behind the code
- Redis is effectively mandatory but not reflected in shipped examples
- a few stale or inconsistent artifacts remain (theme constant, SQLite path, port assumptions)
- API exposure/security posture needs clarification and likely tightening

## Audit verdict

**Code structure: good**

**Runtime/deployment clarity: needs improvement**

**Local operability from repository assets alone: currently weaker than it should be**

The repository would benefit most from a pass focused on **operational correctness and documentation alignment**, not from a major architectural rewrite.


