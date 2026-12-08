import type { App } from 'vue'
import { createRouter, createWebHashHistory } from 'vue-router'
import { staticRoutes } from './routes/staticRoutes'
import { configureNProgress, tryReloadOnChunkError } from '@/utils/router'
import { setupBeforeEachGuard, cleanupRouteErrorState } from './guards/beforeEach'
import { setupAfterEachGuard } from './guards/afterEach'

// 创建路由实例
export const router = createRouter({
  history: createWebHashHistory(),
  routes: staticRoutes // 静态路由
})

// 路由懒加载遇到发版后旧 Chunk 404 时，自动无感重载并直达目标路由
router.onError((error, to) => {
  const reloaded = tryReloadOnChunkError(error, to?.fullPath)
  if (!reloaded) {
    cleanupRouteErrorState()
  }
})

// 初始化路由
export function initRouter(app: App<Element>): void {
  configureNProgress() // 顶部进度条
  setupBeforeEachGuard(router) // 路由前置守卫
  setupAfterEachGuard(router) // 路由后置守卫
  app.use(router)
}

// 主页路径，默认使用菜单第一个有效路径，配置后使用此路径
export const HOME_PAGE_PATH = ''
