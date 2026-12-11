# 前端概述

Art Admin 前端基于 **Vue 3 + TypeScript + Element Plus + TailwindCSS 4** 构建，采用 **松林青石（Nordic Emerald Slate）全幅无框发丝线工作台**设计，聚焦真实后台业务（总览指挥舱、系统管理 CRUD、菜单编排与分布式能力实验室），并内置生产发版无感检测（`version.json`）与动态 Chunk 失效直达重载机制。

## 技术栈

| 技术 | 版本 | 说明 |
| --- | --- | --- |
| Vue 3 | 3.5+ | `<script setup>` 组合式 API |
| Vite | 7.x | 极速构建工具 |
| Element Plus | 2.x | UI 组件库 |
| TailwindCSS | 4.x | 原子化 CSS |
| Pinia | 2.x | 状态管理 |
| Axios | 1.x | HTTP 客户端 |
| TypeScript | 5.x | 类型系统 |

## 自动导入

以下 API 无需手动 `import`，由 `unplugin-auto-import` 自动处理：

```ts
// Vue 核心
ref, reactive, computed, watch, watchEffect
onMounted, onUnmounted, nextTick

// Vue Router
useRouter, useRoute

// VueUse
useStorage, useDebounceFn, useThrottleFn
```

## 路径别名

| 别名 | 实际路径 |
| --- | --- |
| `@` | `src/` |
| `@views` | `src/views/` |

```ts
import request from '@/utils/http'
import { fetchGetUserList } from '@/api/system-manage'
```

## 目录结构

```
src/
├── api/            # API 封装
├── assets/         # 静态资源与全局样式
├── components/     # 全局基础组件（ArtTable, ArtSvgIcon, 布局壳层...）
├── config/         # 应用与主题配置
├── directives/     # 自定义指令（v-auth, v-roles, v-ripple）
├── enums/          # 固定枚举
├── hooks/          # 核心 hooks（useTable, useAuth, useTheme）
├── locales/        # 中英文国际化
├── router/         # 动态路由加载与守卫
├── store/          # Pinia 状态管理
├── types/          # TypeScript 类型定义
├── utils/          # 工具函数（http, dict, router, format...）
└── views/          # 业务页面视图（dashboard, system, examples, auth, exception）
```

## 代码声明路由与菜单编排（Code-First）

::: warning 重要
Art Admin 采用 **Code-First 后端路由与权限声明**——内置菜单、路由、组件与按钮权限编码统一在后端 `BuiltinMenuManifest`（配合 `PermissionCodes`）中声明，应用启动时自动幂等同步至 `sys_menu` / `sys_permission`（保留后台调整过的显示名称、图标、分组、排序与可见性）。**禁止修改前端静态路由文件**（`asyncRoutes.ts`、`routesAlias.ts`），新增业务页面只需在后端清单与路由中声明，无需在后台手工填路由或手写菜单 SQL。
:::

## 核心特性与发版保护

- **松林青石全幅视觉（Nordic Emerald Slate）**：跟随系统深浅色（暗色松林青石 `#171F21` / 亮色 `#FFFFFF` + 极光翡翠青强调色）、三层静态分组侧栏、`1px` 发丝线直分全幅画布、按需 `+ 筛选` 芯片与右侧贴边抽屉。
- **零模板包袱**：仅保留核心系统功能与后端分布式能力实验页，不含静态演示页和冗余重型依赖，生产构建秒级完成。
- **真实遥测指挥舱**：首页直连 `/common/health/ready`、RBAC 统计、Serilog 当日接口脉搏与 Redis 队列/锁状态。
- **发版无感更新**：生产构建自动生成 `dist/version.json`（Nginx 禁缓存），未刷新页面的旧标签页在切回前台或下次点击菜单时无缝重载到新版本并直达目标路由，配合 `vite:preloadError` / `router.onError` 兜底消除发版后旧 Chunk 404 问题。
