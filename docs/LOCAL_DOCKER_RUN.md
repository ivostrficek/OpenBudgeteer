# Running OpenBudgeteer Locally with Docker

This repository now includes:

- `compose.local.yaml` for the main local stack,
- `compose.feature-test.yaml` for an isolated feature-testing stack that can run alongside it.

This guide also includes backup and restore steps for both PostgreSQL environments.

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

### Docker Compose project name

When started from the repository root, `compose.local.yaml` runs under Docker Compose's default project name for this folder:

- project: `openbudgeteer`

That is expected and is kept as the main local environment.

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

---

## 12. Run a second feature-testing stack alongside the local stack

Use `compose.feature-test.yaml` when you want to test new features without interfering with the main local stack.

This second stack is isolated by:

- Docker Compose project name: `openbudgeteer-dev`
- distinct container names
- distinct host ports
- distinct PostgreSQL database name and credentials
- distinct Redis prefix
- distinct volumes
- distinct Docker network

### Feature stack defaults

- app URL: `http://localhost:18081`
- PostgreSQL host port: `15432`
- Redis host port: `16379`
- DB name: `openbudgeteer_feature`

### Start the main stack

```bash
docker compose -f compose.local.yaml up --build -d
```

### Start the feature stack

```bash
docker compose -f compose.feature-test.yaml up --build -d
```

### Check both stacks independently

```bash
docker compose -f compose.local.yaml ps
docker compose -f compose.feature-test.yaml ps
```

### Watch logs independently

```bash
docker compose -f compose.local.yaml logs -f app
docker compose -f compose.feature-test.yaml logs -f app
```

### Stop only one stack

```bash
docker compose -f compose.local.yaml down
docker compose -f compose.feature-test.yaml down
```

### Remove only one stack's volumes

```bash
docker compose -f compose.local.yaml down -v
docker compose -f compose.feature-test.yaml down -v
```

### Notes

- main stack app URL: `http://localhost:8081`
- feature stack app URL: `http://localhost:18081`
- both stacks can run at the same time
- the feature stack is intended for testing changes before you replace the main local environment

---

## 13. Back up the PostgreSQL database before risky changes

The safest routine before testing migrations or new features is to create a PostgreSQL dump with `pg_dump` from inside the running database container.

The examples below store backups in a local `backups/` folder under the repository root.

### Create a backup folder

```bash
mkdir -p backups
```

### Back up the main local database

Container and database used by `compose.local.yaml`:

- container: `openbudgeteer-db`
- database: `openbudgeteer`
- user: `openbudgeteer`

```bash
docker exec -t openbudgeteer-db \
  pg_dump -U openbudgeteer -d openbudgeteer -Fc \
  > "backups/openbudgeteer-$(date +%Y-%m-%d_%H-%M-%S).dump"
```

### Back up the feature-testing database

Container and database used by `compose.feature-test.yaml`:

- container: `openbudgeteer-feature-db`
- database: `openbudgeteer_feature`
- user: `openbudgeteer_feature`

```bash
docker exec -t openbudgeteer-feature-db \
  pg_dump -U openbudgeteer_feature -d openbudgeteer_feature -Fc \
  > "backups/openbudgeteer-feature-$(date +%Y-%m-%d_%H-%M-%S).dump"
```

### Verify backups were created

```bash
ls -lh backups
```

### Optional: plain SQL backup instead of custom dump format

Use this only if you specifically want a human-readable SQL file.

```bash
docker exec -t openbudgeteer-db \
  pg_dump -U openbudgeteer -d openbudgeteer \
  > "backups/openbudgeteer-$(date +%Y-%m-%d_%H-%M-%S).sql"

docker exec -t openbudgeteer-feature-db \
  pg_dump -U openbudgeteer_feature -d openbudgeteer_feature \
  > "backups/openbudgeteer-feature-$(date +%Y-%m-%d_%H-%M-%S).sql"
```

For actual recovery, the custom `.dump` format is recommended.

---

## 14. Restore a PostgreSQL backup

If something goes wrong, stop the app first, recreate the database, then restore the dump.

### Restore the main local database

```bash
docker compose -f compose.local.yaml stop app

docker exec -i openbudgeteer-db \
  dropdb -U openbudgeteer --if-exists openbudgeteer

docker exec -i openbudgeteer-db \
  createdb -U openbudgeteer openbudgeteer

docker exec -i openbudgeteer-db \
  pg_restore -U openbudgeteer -d openbudgeteer \
  --clean --if-exists --no-owner --no-privileges \
  < "backups/YOUR_FILE.dump"

docker compose -f compose.local.yaml start app
```

### Restore the feature-testing database

```bash
docker compose -f compose.feature-test.yaml stop app

docker exec -i openbudgeteer-feature-db \
  dropdb -U openbudgeteer_feature --if-exists openbudgeteer_feature

docker exec -i openbudgeteer-feature-db \
  createdb -U openbudgeteer_feature openbudgeteer_feature

docker exec -i openbudgeteer-feature-db \
  pg_restore -U openbudgeteer_feature -d openbudgeteer_feature \
  --clean --if-exists --no-owner --no-privileges \
  < "backups/YOUR_FILE.dump"

docker compose -f compose.feature-test.yaml start app
```

### Recommended routine before testing risky changes

```bash
mkdir -p backups

docker exec -t openbudgeteer-db \
  pg_dump -U openbudgeteer -d openbudgeteer -Fc \
  > "backups/openbudgeteer-$(date +%Y-%m-%d_%H-%M-%S).dump"

docker exec -t openbudgeteer-feature-db \
  pg_dump -U openbudgeteer_feature -d openbudgeteer_feature -Fc \
  > "backups/openbudgeteer-feature-$(date +%Y-%m-%d_%H-%M-%S).dump"

ls -lh backups
```

If you care about the backup long-term, also copy it somewhere outside the repository, for example:

```bash
mkdir -p "$HOME/Backups/OpenBudgeteer"
cp backups/*.dump "$HOME/Backups/OpenBudgeteer/"
```


