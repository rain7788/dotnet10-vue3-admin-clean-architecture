# Docker Deployment

Art Admin uses **multi-stage builds** for both backend API and frontend Admin.

## Backend Docker

```dockerfile
# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY Art.sln .
COPY Art.Api/Art.Api.csproj Art.Api/
COPY Art.Core/Art.Core.csproj Art.Core/
COPY Art.Domain/Art.Domain.csproj Art.Domain/
COPY Art.Infra/Art.Infra.csproj Art.Infra/
RUN dotnet restore
COPY . .
RUN dotnet publish Art.Api/Art.Api.csproj -c Release -o /app/publish

# Stage 2: Runtime (Alpine minimal)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
ENV TZ=Asia/Shanghai
ENV ASPNETCORE_URLS=http://+:80
COPY --from=build /app/publish .
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:80/health || exit 1
ENTRYPOINT ["dotnet", "Art.Api.dll"]
```

### Build & Run

```bash
cd backend && docker build -t art-api:latest .

docker run -d -p 5055:80 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection="server=host.docker.internal;..." \
  -e ConnectionStrings__Redis="host.docker.internal:6379" \
  --name art-api art-api:latest
```

## Frontend Docker

```dockerfile
FROM node:22-alpine AS build
WORKDIR /app
RUN corepack enable && corepack prepare pnpm@latest --activate
COPY package.json pnpm-lock.yaml ./
RUN pnpm install --frozen-lockfile
COPY . .
RUN pnpm build   # vite build + vue-tsc type check

FROM nginx:alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
```

### Build & Run

```bash
cd web-admin && docker build -t art-web-admin:latest .
docker run -d -p 8080:80 --name art-web-admin art-web-admin:latest
```

## Docker Compose

```yaml
version: '3.8'
services:
  api:
    build: ./backend
    ports: ["5055:80"]
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ConnectionStrings__DefaultConnection=server=mysql;...
      - ConnectionStrings__Redis=redis:6379
    depends_on: [mysql, redis]

  web-admin:
    build: ./web-admin
    ports: ["8080:80"]
    depends_on: [api]

  mysql:
    image: mysql:8.0
    environment:
      MYSQL_ROOT_PASSWORD: aaaaaa
      MYSQL_DATABASE: art
    volumes: [mysql-data:/var/lib/mysql]

  redis:
    image: redis:7-alpine

volumes:
  mysql-data:
```

## Integration Tests

Unit tests use an in-memory SQLite database and an in-memory cache, which cannot cover InnoDB row locks, Pomelo's SQL translation or Redis scripts. Tests that need a real MySQL and Redis live in `backend/tests/Art.Tests/Integration/` under `Category=Integration`. They are skipped automatically when no connection settings are provided, so a regular `dotnet test` is unaffected.

`backend/tests/docker-compose.integration.yml` starts MySQL (with `database/schemas` and `database/seeds` imported), Redis, the API and a test runner in containers. It maps no host ports and keeps database data on tmpfs, so nothing needs to be installed locally:

```bash
docker compose -f backend/tests/docker-compose.integration.yml build
docker compose -f backend/tests/docker-compose.integration.yml run --rm tests
# Remove the containers, network and images built for the run
docker compose -f backend/tests/docker-compose.integration.yml down --rmi local
```

Coverage:

- Concurrent session revocation and refresh on separate connections (including a 200-round randomized stress test and a refresh in the middle of a password change)
- Permission queries as translated for MySQL (disabled menus, codes unique across tables, concurrent writes of the same code)
- The Redis Lua script for login failures, revocation markers and the cache backfill race
- End-to-end smoke tests against the API container: readiness probe and logout (including logout after the AccessToken expires and an empty body)

You can also run them against your own environment by setting these variables and running `dotnet test backend/Art.sln --filter Category=Integration`:

| Variable | Description |
| --- | --- |
| `ART_IT_MYSQL` | MySQL connection string; the database must already have `database/schemas` imported |
| `ART_IT_REDIS` | Redis connection string (FreeRedis format); a dedicated database is recommended |
| `ART_IT_API` | API address; the end-to-end tests log in with the seed account `admin / 123456` |

::: warning
Integration tests write test data. Never point them at production.
:::

## Security Practices

- Non-root user for running apps
- Connection strings via environment variables or K8s Secrets
- Health checks for container liveness
- Alpine base images for minimal attack surface
