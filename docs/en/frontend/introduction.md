# Frontend Overview

Art Admin frontend is built with **Vue 3 + TypeScript + Element Plus + TailwindCSS 4** as a **Nordic Emerald Slate full-bleed hairline workspace**, focused exclusively on production admin capabilities (live telemetry cockpit, system CRUD, Code-First menu orchestration, and distributed infrastructure demos) with seamless release update detection (`version.json` + stale chunk recovery).

## Tech Stack

| Tech | Version | Purpose |
| --- | --- | --- |
| Vue 3 | 3.5+ | `<script setup>` Composition API |
| Vite | 7.x | Lightning-fast build tool |
| Element Plus | 2.x | UI component library |
| TailwindCSS | 4.x | Utility-first CSS |
| Pinia | 2.x | State management |
| Axios | 1.x | HTTP client |
| TypeScript | 5.x | Type system |

## Auto Imports

The following APIs are available without explicit `import`, handled by `unplugin-auto-import`:

```ts
// Vue core
ref, reactive, computed, watch, watchEffect
onMounted, onUnmounted, nextTick

// Vue Router
useRouter, useRoute

// VueUse
useStorage, useDebounceFn, useThrottleFn
```

## Path Aliases

| Alias | Actual Path |
| --- | --- |
| `@` | `src/` |
| `@views` | `src/views/` |

## Directory Structure

```
src/
├── api/            # API wrappers
├── assets/         # Static assets and global styles
├── components/     # Core UI components (ArtTable, ArtSvgIcon, layout shell...)
├── config/         # App and theme configuration
├── directives/     # Custom directives (v-auth, v-roles, v-ripple)
├── enums/          # Static enums
├── hooks/          # Core hooks (useTable, useAuth, useTheme)
├── locales/        # Chinese / English i18n
├── router/         # Dynamic route loader and guards
├── store/          # Pinia stores
├── types/          # TypeScript definitions
├── utils/          # Utilities (http, dict, router, format...)
└── views/          # Feature views (dashboard, system, examples, auth, exception)
```

## Code-First Menu Manifest & Layout Orchestration

::: warning Important
Art Admin uses a **Code-First menu & permission registry** — built-in routes, components, and button permission codes are declared in backend `BuiltinMenuManifest` (alongside `PermissionCodes`) and idempotently synced into `sys_menu` / `sys_permission` on startup while preserving admin-customized display names, icons, grouping, ordering, and visibility. **Do not modify frontend static route files** (`asyncRoutes.ts`, `routesAlias.ts`); the admin Menu page focuses strictly on safe layout orchestration instead of hand-typing routes or permission codes.
:::

## Highlights & Seamless Release Updates

- **Nordic Emerald Slate Full-Bleed UI**: Auto light/dark tokens (`#171F21` Nordic Emerald Slate dark / `#FFFFFF` light with Aurora Teal accent), 3-level static-group sidebar navigation, `1px` hairline-divided full-bleed canvas, on-demand `+ Filter` chips, and flush right drawers.
- **Zero Template Bloat**: Ships only real admin modules and Redis infrastructure demos with no unused gallery pages or heavy legacy dependencies, keeping production builds fast and lean.
- **Live Engineering Cockpit**: Home dashboard wired directly to `/common/health/ready`, RBAC counts, daily Serilog request pulse, and Redis queue/lock telemetry.
- **Zero-Refresh-Pain Releases**: Production builds emit an uncached `dist/version.json` manifest; stale browser tabs detect new deployments on tab focus or route transitions and reload seamlessly straight to the clicked menu/worktab, backed by `vite:preloadError` and `router.onError` chunk recovery.
