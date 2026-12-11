import { AppRouteRecord } from '@/types/router'

export const systemRoutes: AppRouteRecord = {
  path: '/system',
  name: 'System',
  component: '/index/index',
  meta: {
    title: 'menus.system.title',
    icon: 'ri:settings-3-line'
  },
  children: [
    {
      path: '/system/access',
      name: 'SystemAccess',
      component: '',
      meta: {
        title: '组织与权限',
        icon: 'ri:shield-user-line'
      },
      children: [
        {
          path: '/system/user',
          name: 'User',
          component: '/system/user',
          meta: {
            title: 'menus.system.user',
            icon: 'ri:user-line',
            keepAlive: true
          }
        },
        {
          path: '/system/role',
          name: 'Role',
          component: '/system/role',
          meta: {
            title: 'menus.system.role',
            icon: 'ri:shield-keyhole-line',
            keepAlive: true
          }
        }
      ]
    },
    {
      path: '/system/menu',
      name: 'Menus',
      component: '/system/menu',
      meta: {
        title: '菜单编排',
        icon: 'ri:menu-line',
        keepAlive: true
      }
    },
    {
      path: '/system/log',
      name: 'SystemLog',
      component: '/system/log',
      meta: {
        title: 'menus.system.log',
        icon: 'ri:history-line',
        keepAlive: true
      }
    }
  ]
}
