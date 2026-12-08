/**
 * 路由工具函数
 *
 * 提供路由相关的工具函数
 *
 * @module utils/router
 */
import { RouteLocationNormalized, RouteRecordRaw } from 'vue-router'
import AppConfig from '@/config'
import NProgress from 'nprogress'
import 'nprogress/nprogress.css'
import i18n, { $t } from '@/locales'

/** 扩展的路由配置类型 */
export type AppRouteRecordRaw = RouteRecordRaw & {
  hidden?: boolean
}

/** 顶部进度条配置 */
export const configureNProgress = () => {
  NProgress.configure({
    easing: 'ease',
    speed: 600,
    showSpinner: false,
    parent: 'body'
  })
}

/**
 * 设置页面标题，根据路由元信息和系统信息拼接标题
 * @param to 当前路由对象
 */
export const setPageTitle = (to: RouteLocationNormalized): void => {
  const { title } = to.meta
  if (title) {
    setTimeout(() => {
      document.title = `${formatMenuTitle(String(title))} - ${AppConfig.systemInfo.name}`
    }, 150)
  }
}

/**
 * 格式化菜单标题
 * @param title 菜单标题，可以是 i18n 的 key，也可以是字符串
 * @returns 格式化后的菜单标题
 */
export const formatMenuTitle = (title: string): string => {
  if (title) {
    if (title.startsWith('menus.')) {
      // 使用 te() 方法检查翻译键值是否存在，避免控制台警告
      if (i18n.global.te(title)) {
        return $t(title)
      } else {
        // 如果翻译不存在，返回键值的最后部分作为fallback
        return title.split('.').pop() || title
      }
    }
    return title
  }
  return ''
}

const CHUNK_RELOAD_KEY = 'art-chunk-reload-guard'
const CHUNK_RELOAD_COOLDOWN_MS = 15_000
const VERSION_CHECK_INTERVAL_MS = 60_000
const VERSION_CHECK_VISIBILITY_INTERVAL_MS = 15_000
const VERSION_CHECK_POLL_MS = 5 * 60_000
const VERSION_FETCH_TIMEOUT_MS = 2_000

const CHUNK_ERROR_PATTERNS = [
  /Failed to fetch dynamically imported module/i,
  /Importing a module script failed/i,
  /error loading dynamically imported module/i,
  /Loading chunk [\w-]+ failed/i,
  /Loading CSS chunk [\w-]+ failed/i,
  /Unable to preload CSS/i,
  /Failed to load module script/i,
  /Expected a JavaScript(?:-or-Wasm)? module script/i,
  /Strict MIME type checking/i,
  /\bLoad failed\b/i
]

let pendingNavigationFullPath: string | undefined
let updateAvailable = false
let lastVersionCheckAt = 0
let inFlightVersionCheck: Promise<boolean> | null = null
let updateDetectorInitialized = false

/**
 * 记录当前正在进行的路由导航目标路径，供 vite:preloadError / ComponentLoader 兜底定位
 */
export const setPendingNavigationPath = (fullPath?: string): void => {
  pendingNavigationFullPath = fullPath
}

/**
 * 获取当前正在进行的路由导航目标路径
 */
export const getPendingNavigationPath = (): string | undefined => {
  return pendingNavigationFullPath
}

const resolveReloadTarget = (targetFullPath?: string): string => {
  return targetFullPath || pendingNavigationFullPath || window.location.hash.replace(/^#/, '') || '/'
}

/**
 * 判断错误是否属于前端发版后旧版动态 Chunk 失效（404 / MIME 回退 / 预加载失败）
 */
export const isChunkLoadError = (error: unknown): boolean => {
  if (!error) return false
  const message =
    error instanceof Error
      ? `${error.name}: ${error.message}`
      : typeof error === 'string'
        ? error
        : typeof error === 'object' && 'message' in error
          ? String((error as { message?: unknown }).message ?? '')
          : ''

  return CHUNK_ERROR_PATTERNS.some((pattern) => pattern.test(message))
}

/**
 * 检查当前是否允许触发发版重载（冷却期内返回 false，避免断网或缓存异常时死循环）
 */
export const canReloadOnChunkError = (targetFullPath?: string): boolean => {
  const target = resolveReloadTarget(targetFullPath)
  const now = Date.now()

  try {
    const raw = sessionStorage.getItem(CHUNK_RELOAD_KEY)
    if (!raw) return true
    const parsed = JSON.parse(raw) as { target?: string; timestamp?: number }
    if (
      parsed.target === target &&
      typeof parsed.timestamp === 'number' &&
      now - parsed.timestamp < CHUNK_RELOAD_COOLDOWN_MS
    ) {
      return false
    }
  } catch {
    return true
  }

  return true
}

/**
 * 写入冷却标记、对齐目标 Hash 并刷新拉取新版资源
 * @returns 是否已触发重载
 */
export const reloadForAppUpdate = (targetFullPath?: string): boolean => {
  const target = resolveReloadTarget(targetFullPath)
  if (!canReloadOnChunkError(target)) {
    return false
  }

  try {
    sessionStorage.setItem(CHUNK_RELOAD_KEY, JSON.stringify({ target, timestamp: Date.now() }))
  } catch {
    // 隐私模式禁用 sessionStorage 时跳过写入，仍尝试单次刷新
  }

  // 使用 Hash 路由时先更新目标 Hash，刷新后直接进入用户点击的菜单/标签页
  const normalizedHash = target.startsWith('/') ? `#${target}` : `#/${target}`
  if (window.location.hash !== normalizedHash) {
    window.location.hash = normalizedHash
  }

  window.location.reload()
  return true
}

/**
 * 检测到发版导致旧 Chunk 失效时，自动刷新拉取新版资源并直达目标路由
 * 使用 sessionStorage 冷却窗口防止断网时出现无限刷新循环
 * @returns 是否已触发自动重载
 */
export const tryReloadOnChunkError = (error: unknown, targetFullPath?: string): boolean => {
  if (!isChunkLoadError(error)) {
    return false
  }

  return reloadForAppUpdate(targetFullPath)
}

/**
 * 是否已检测到服务端发布了新版本前端
 */
export const hasNewBuildAvailable = (): boolean => updateAvailable

/**
 * 请求 version.json 检测服务端是否发布了新版本前端（仅生产构建生效）
 */
export const checkForAppUpdate = async (force = false): Promise<boolean> => {
  if (!import.meta.env.PROD || typeof __APP_BUILD_ID__ !== 'string' || __APP_BUILD_ID__ === 'dev') {
    return false
  }

  if (updateAvailable) {
    return true
  }

  const now = Date.now()
  if (!force && now - lastVersionCheckAt < VERSION_CHECK_INTERVAL_MS) {
    return false
  }

  if (inFlightVersionCheck) {
    return inFlightVersionCheck
  }

  lastVersionCheckAt = now
  const baseUrl = import.meta.env.BASE_URL || '/'
  const manifestUrl = `${baseUrl.endsWith('/') ? baseUrl : `${baseUrl}/`}version.json?_t=${now}`

  inFlightVersionCheck = (async () => {
    const controller = typeof AbortController !== 'undefined' ? new AbortController() : null
    const timeoutId = controller
      ? window.setTimeout(() => controller.abort(), VERSION_FETCH_TIMEOUT_MS)
      : undefined

    try {
      const response = await fetch(manifestUrl, {
        cache: 'no-store',
        headers: {
          'Cache-Control': 'no-cache'
        },
        signal: controller?.signal
      })

      if (!response.ok) {
        return false
      }

      const data = (await response.json()) as { buildId?: string }
      if (data?.buildId && data.buildId !== __APP_BUILD_ID__) {
        updateAvailable = true
        return true
      }
      return false
    } catch {
      return false
    } finally {
      if (timeoutId !== undefined) {
        window.clearTimeout(timeoutId)
      }
      inFlightVersionCheck = null
    }
  })()

  return inFlightVersionCheck
}

/**
 * 启动前端发版检测：标签页切回前台与定时静默检查，发现新版本后在下次路由跳转时无缝切换
 */
export const setupAppUpdateDetector = (): void => {
  if (
    updateDetectorInitialized ||
    !import.meta.env.PROD ||
    typeof __APP_BUILD_ID__ !== 'string' ||
    __APP_BUILD_ID__ === 'dev'
  ) {
    return
  }

  updateDetectorInitialized = true

  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') {
      const elapsed = Date.now() - lastVersionCheckAt
      if (elapsed >= VERSION_CHECK_VISIBILITY_INTERVAL_MS) {
        void checkForAppUpdate(true)
      }
    }
  })

  window.setInterval(() => {
    if (document.visibilityState === 'visible') {
      void checkForAppUpdate(true)
    }
  }, VERSION_CHECK_POLL_MS)
}
