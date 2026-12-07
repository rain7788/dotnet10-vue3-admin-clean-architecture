# 快速开始

## 环境要求

| 依赖 | 版本 |
| --- | --- |
| .NET SDK | 10.0+ |
| Node.js | 20+ |
| pnpm | 10+ |
| MySQL | 8.0+ |
| Redis | 6.0+ |

## 1. 克隆项目

```bash
git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git
cd dotnet10-vue3-admin-clean-architecture
```

## 2. 初始化数据库

```bash
# 创建数据库
mysql -u root -p -e "CREATE DATABASE art DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;"

# 导入表结构
mysql -u root -p art < database/schemas/01_core_tables.sql

# 导入种子数据
mysql -u root -p art < database/seeds/01_sys_user.sql
```

`schemas/` 和 `seeds/` 始终是最新的完整结构，全新安装只需执行这两步。`migrations/` 用于升级已有数据库，按文件名顺序执行上次升级之后新增的脚本，详见[数据库迁移](/zh/database/migration)。

## 3. 启动后端

```bash
cd backend/Art.Api

# 修改 MySQL 和 Redis 连接（默认 localhost）。Redis 是必需依赖，未配置时启动失败
# vim appsettings.json

# 启动
ASPNETCORE_ENVIRONMENT=Development dotnet run
```

后端运行在 `http://localhost:5055`，Swagger UI 地址 `http://localhost:5055/swagger`。

## 4. 启动前端

```bash
cd web-admin

# 安装依赖
pnpm install

# 启动开发服务器
pnpm dev
```

前端运行在 `http://localhost:5173`。

::: tip 文档站
本文档站（docs 目录）的开发服务器运行在 `http://localhost:5174`，与前端项目端口不冲突。  
启动文档：`cd docs && pnpm dev`
:::

## 5. 登录系统

默认管理员账号：

| 账号 | 密码 |
| --- | --- |
| `admin` | `123456` |

::: warning
初始密码仅用于本地体验，部署到正式环境后请立即修改。开发环境登录页会自动预填该账号（`.env.development` 中的 `VITE_DEMO_USERNAME` / `VITE_DEMO_PASSWORD`），生产构建默认不预填。
:::

## 目录结构速览

```
art-admin/
├── backend/                # 后端 .NET 项目
│   ├── Art.Api/            # API 入口层（路由、中间件配置）
│   ├── Art.Core/           # 核心业务层（Service、Worker）
│   ├── Art.Domain/         # 领域层（实体、枚举、异常，零依赖）
│   └── Art.Infra/          # 基础设施层（DbContext、缓存、框架）
├── web-admin/              # 前端 Vue 3 项目
├── database/               # 数据库脚本
│   ├── schemas/            # 表结构
│   ├── seeds/              # 种子数据
│   └── migrations/         # 增量迁移
├── deploy/                 # 部署配置（Docker、K8s）
└── docs/                   # 文档站（本站）
```
