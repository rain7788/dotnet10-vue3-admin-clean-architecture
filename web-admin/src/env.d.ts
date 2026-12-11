/// <reference types="vite/client" />

declare module 'nprogress'

// 全局变量声明
declare const __APP_VERSION__: string // 版本号
declare const __APP_BUILD_ID__: string // 构建唯一标识（用于检测前端发版更新）
