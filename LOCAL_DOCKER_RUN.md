# Running OpenBudgeteer Locally with Docker

This repository now includes a local stack file at `compose.local.yaml` that is aligned with the current Blazor application requirements.

## Why use this file instead of the older examples?

The older provider-specific examples under `examples/` are useful historically, but for the current codebase they have two important gaps:

- they do **not** start Redis, while the current Blazor app requires Redis at startup,
- they map host `8081` to container port `80`, while the current root `Dockerfile` exposes `8080`/`8081`.

For local use from source, prefer `compose.local.yaml`.

---

## 1. Prerequisites

You need:

- Docker Desktop or a compatible Docker engine with Compose support
- free local port `8081`
- internet access for the first image pull/build

Optional but useful:

- `curl`
- a database UI tool if you want to inspect PostgreSQL contents manually

---

## 2. What the local stack starts

`compose.local.yaml` starts three containers:

- `app` — OpenBudgeteer Blazor app built from the local source tree
- `db` — PostgreSQL database
- `redis` — Redis for app settings, theme state, and optional auth/session support

### Chosen defaults

- database provider: PostgreSQL
- app URL: `http://localhost:8081`
- auth: disabled by default for easiest local startup

---

## 3. Start the application

From the repository root, run:

```bash
docker compose -f compose.local.yaml up --build -d
```

To watch startup logs:

```bash
docker compose -f compose.local.yaml logs -f app
```

### First startup behavior

On first boot, expect the application to:

1. wait for PostgreSQL and Redis,
2. apply EF Core migrations automatically,
3. start the Blazor server app.

Once the app is up, open:

```text
http://localhost:8081
```

---

## 4. Stop and clean up

Stop containers but keep data:

```bash
docker compose -f compose.local.yaml down
```

Stop containers and delete database/Redis volumes too:

```bash
docker compose -f compose.local.yaml down -v
```

---

## 5. Useful day-2 commands

Rebuild after code changes:

```bash
docker compose -f compose.local.yaml up --build -d
```

See all logs:

```bash
docker compose -f compose.local.yaml logs -f
```

Restart only the app:

```bash
docker compose -f compose.local.yaml restart app
```

Check container status:

```bash
docker compose -f compose.local.yaml ps
```

---

## 6. Configuration used by the local stack

The compose file sets these important environment values for the app:

- `CONNECTION_PROVIDER=postgres`
- `CONNECTION_SERVER=db`
- `CONNECTION_PORT=5432`
- `CONNECTION_DATABASE=openbudgeteer`
- `CONNECTION_USER=openbudgeteer`
- `CONNECTION_PASSWORD=openbudgeteer`
- `CONNECTION_REDIS_SERVER=redis`
- `CONNECTION_REDIS_PORT=6379`
- `CONNECTION_REDIS_PREFIX=openbudgeteer`
- `APPSETTINGS_CULTURE=en-US`
- `APPSETTINGS_AUTH_ENABLED=false`

Because the PostgreSQL container creates the database and user directly, no root DB password is needed for this local stack.

---

## 7. Enabling local login/authentication

If you want the app to require login locally, edit `compose.local.yaml` and change/add these environment values under `app`:

```yaml
APPSETTINGS_AUTH_ENABLED: "true"
APPSETTINGS_AUTH_USERNAME: admin
APPSETTINGS_AUTH_PASSWORD: changeme
APPSETTINGS_AUTH_SESSION_DAYS: 7
```

Then recreate the stack:

```bash
docker compose -f compose.local.yaml up --build -d
```

After that, browse to:

```text
http://localhost:8081/login
```

Note: if you enable authentication and later recreate the `app` container, existing login cookies may become invalid because ASP.NET Data Protection keys are not persisted by this simple local stack.

---

## 8. Switching to MariaDB or MySQL locally

The included local compose file uses PostgreSQL because it is simple and current, but the runtime code also supports:

- `mariadb`
- `mysql`

If you want one of those instead, update:

- `CONNECTION_PROVIDER`
- DB image/service definition
- DB port if you expose it
- DB-specific environment variables

The app’s provider wiring is in `OpenBudgeteer.Core.Data/Initialization/DatabaseInitializationExtensions.cs` and the concrete connectors are under `OpenBudgeteer.Core.Data/Connection/`.

---

## 9. Troubleshooting

## App container exits immediately

Check logs:

```bash
docker compose -f compose.local.yaml logs app
```

Common causes:
- PostgreSQL is not healthy yet
- Redis is not healthy yet
- a previous partial startup left stale containers/volumes in a bad state

Try:

```bash
docker compose -f compose.local.yaml down -v
docker compose -f compose.local.yaml up --build -d
```

## Port `8081` is already in use

Change this line in `compose.local.yaml`:

```yaml
- "8081:8080"
```

For example:

```yaml
- "9090:8080"
```

Then browse to `http://localhost:9090`.

## I want to inspect the database

Open a shell inside PostgreSQL:

```bash
docker exec -it openbudgeteer-db psql -U openbudgeteer -d openbudgeteer
```

## I want a clean reset

```bash
docker compose -f compose.local.yaml down -v
docker compose -f compose.local.yaml up --build -d
```

---

## 10. Optional: run the API separately

This repository also includes `API.Dockerfile` for the separate API project. That runtime is distinct from the main Blazor app path covered by `compose.local.yaml`.

If you want to experiment with it, build it from the repository root:

```bash
docker build -f API.Dockerfile -t openbudgeteer-api .
```

You would then need to run it with compatible database configuration environment variables. Unlike the Blazor app, the inspected API startup path does not use Redis.

---

## 11. Recommended local workflow

For a quick local evaluation:

1. start the stack,
2. wait for `app`, `db`, and `redis` to become healthy/running,
3. open `http://localhost:8081`,
4. use `docker compose ... logs -f app` if startup seems slow,
5. tear down with `down -v` when you want a clean database reset.


