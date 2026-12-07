# Quick Start

## Requirements

| Dependency | Version |
| --- | --- |
| .NET SDK | 10.0+ |
| Node.js | 20+ |
| pnpm | 10+ |
| MySQL | 8.0+ |
| Redis | 6.0+ |

## 1. Clone the Project

```bash
git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git
cd dotnet10-vue3-admin-clean-architecture
```

## 2. Initialize Database

```bash
mysql -u root -p -e "CREATE DATABASE art DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;"
mysql -u root -p art < database/schemas/01_core_tables.sql
mysql -u root -p art < database/seeds/01_sys_user.sql
```

`schemas/` and `seeds/` always hold the latest complete structure, so a fresh install only needs these two steps. `migrations/` is for upgrading an existing database: run the scripts added since your last upgrade in file name order. See [Database Migration](/en/database/migration).

## 3. Start Backend

```bash
cd backend/Art.Api
# Set the MySQL and Redis connections in appsettings.json (default localhost). Redis is required; startup fails without it
ASPNETCORE_ENVIRONMENT=Development dotnet run
```

Backend runs at `http://localhost:5055`, Swagger UI at `http://localhost:5055/swagger`.

## 4. Start Frontend

```bash
cd web-admin
pnpm install
pnpm dev
```

Frontend runs at `http://localhost:5173`.

::: tip Documentation Site
The documentation site (docs directory) runs on `http://localhost:5174`, no port conflict with the frontend.  
Start docs: `cd docs && pnpm dev`
:::

## 5. Login

Default admin credentials:

| Username | Password |
| --- | --- |
| `admin` | `123456` |

::: warning
The initial password is for local evaluation only. Change it right after deploying to a real environment. In development the login page prefills this account (`VITE_DEMO_USERNAME` / `VITE_DEMO_PASSWORD` in `.env.development`); production builds don't prefill by default.
:::
