/**
 * 应用运行时配置
 * 优先从 window.__APP_CONFIG__ 读取（容器部署时注入）
 * 回退到 import.meta.env（本地开发时使用）
 */

declare global {
  interface Window {
    __APP_CONFIG__?: {
      VITE_API_URL?: string
      VITE_DEMO_USERNAME?: string
      VITE_DEMO_PASSWORD?: string
    }
  }
}

type RuntimeConfigKey = 'VITE_API_URL' | 'VITE_DEMO_USERNAME' | 'VITE_DEMO_PASSWORD'

/**
 * 读取配置：运行时配置存在且不是未替换的占位符时优先使用，否则回退到 Vite 构建时环境变量
 */
function getConfigValue(key: RuntimeConfigKey): string {
  const runtimeValue = window.__APP_CONFIG__?.[key]
  if (runtimeValue && !runtimeValue.startsWith('${')) {
    return runtimeValue
  }
  return import.meta.env[key] || ''
}

/**
 * 获取 API 基础地址
 */
export function getApiUrl(): string {
  return getConfigValue('VITE_API_URL')
}

/**
 * 获取登录页预填的演示账号（仅用于本地开发和公开演示站点）
 * 未配置 VITE_DEMO_USERNAME / VITE_DEMO_PASSWORD 时返回 null，登录表单保持为空
 */
export function getDemoAccount(): { username: string; password: string } | null {
  const username = getConfigValue('VITE_DEMO_USERNAME')
  const password = getConfigValue('VITE_DEMO_PASSWORD')
  return username && password ? { username, password } : null
}
