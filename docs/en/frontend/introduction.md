# Frontend Overview

Art Admin frontend is deeply customized from **[art-design-pro](https://www.artd.pro)** 3.0.2, featuring a bespoke **Cobalt Air desktop-app shell**, refined login/table/pagination/dialog styling, and production-grade seamless release update detection (`version.json` + stale chunk recovery).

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
├── assets/         # Static resources
├── components/     # Global components (ArtTable, ArtSearchBar...)
├── composables/    # Composable functions
├── directives/     # Custom directives (v-auth)
├── enums/          # Static enums
├── hooks/          # Core hooks (useTable, useAuth)
├── router/         # Route config
├── store/          # Pinia stores
├── utils/          # Utilities (http, dict...)
└── views/          # Page views
```

## Backend Routing Mode

::: warning Important
Art Admin uses **backend routing mode** — menus are driven by the `sys_menu` database table. **Do not modify frontend static route files** (`asyncRoutes.ts`, `routesAlias.ts`). New pages must have corresponding `sys_menu` records.
:::

## Customizations & Seamless Release Updates

- **Cobalt Air Desktop UI**: Unified light/dark design tokens, inset rounded window shell, compact `32px` CRUD controls, and clean right-aligned pagination.
- **Zero-Refresh-Pain Releases**: Production builds emit an uncached `dist/version.json` manifest; stale browser tabs detect new deployments on tab focus or route transitions and reload seamlessly straight to the clicked menu/worktab, backed by `vite:preloadError` and `router.onError` chunk recovery.

## More Documentation

For upstream art-design-pro primitives (theme engine, layout modes, i18n), refer to the official docs:

- [art-design-pro Docs](https://www.artd.pro)
- [GitHub Repository](https://github.com/Jeremystu/art-design-pro)
