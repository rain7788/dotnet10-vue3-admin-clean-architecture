import { AppRouteRecord } from '@/types/router'
import { dashboardRoutes } from './dashboard'
import { systemRoutes } from './system'
import { examplesRoutes } from './examples'

/**
 * 导出所有模块化路由（前端模式兜底；后端模式由 BuiltinMenuManifest 同步驱动）
 */
export const routeModules: AppRouteRecord[] = [dashboardRoutes, systemRoutes, examplesRoutes]
