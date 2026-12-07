/**
 * 运行时配置文件
 * 容器启动时会通过 envsubst 替换 ${VAR} 占位符
 */
window.__APP_CONFIG__ = {
    VITE_API_URL: '${VITE_API_URL}',
    // 登录页预填的演示账号，未设置时不预填
    VITE_DEMO_USERNAME: '${VITE_DEMO_USERNAME}',
    VITE_DEMO_PASSWORD: '${VITE_DEMO_PASSWORD}'
}
