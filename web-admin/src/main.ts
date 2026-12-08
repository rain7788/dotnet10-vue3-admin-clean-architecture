import App from './App.vue'
import { createApp } from 'vue'
import { initStore } from './store'                 // Store
import { initRouter } from './router'               // Router
import language from './locales'                    // 国际化
import '@styles/core/tailwind.css'                  // tailwind
import '@styles/index.scss'                         // 样式
import '@utils/sys/console.ts'                      // 控制台输出内容
import '@utils/ui/iconify-loader'                   // 离线图标加载
import { setupGlobDirectives } from './directives'
import { setupErrorHandle } from './utils/sys/error-handle'
import { setupAppUpdateDetector, tryReloadOnChunkError } from './utils/router'

// 发版后旧版页面动态预加载失效 chunk（JS/CSS 404）时，自动刷新拉取新版资源并直达目标路由
window.addEventListener('vite:preloadError', (event) => {
  const preloadEvent = event as Event & { payload?: unknown }
  if (tryReloadOnChunkError(preloadEvent.payload ?? new Error('Unable to preload CSS'))) {
    preloadEvent.preventDefault()
  }
})

// 生产环境检测新版本发布（切回标签页/定时静默检查，下次导航无缝切到新版）
setupAppUpdateDetector()

document.addEventListener(
  'touchstart',
  function () { },
  { passive: false }
)

const app = createApp(App)
initStore(app)
initRouter(app)
setupGlobDirectives(app)
setupErrorHandle(app)

app.use(language)
app.mount('#app')