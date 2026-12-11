import { AppRouteRecord } from '@/types/router'

export const examplesRoutes: AppRouteRecord = {
  path: '/demo',
  name: 'Demo',
  component: '/index/index',
  meta: {
    title: '基础设施',
    icon: 'ri:server-line'
  },
  children: [
    {
      path: '/demo/lab',
      name: 'DemoLab',
      component: '',
      meta: {
        title: '分布式实验室',
        icon: 'ri:flask-line'
      },
      children: [
        {
          path: '/demo/distributed-lock',
          name: 'DistributedLock',
          component: '/examples/distributed-lock/index',
          meta: {
            title: '分布式锁',
            icon: 'ri:lock-line',
            keepAlive: true
          }
        },
        {
          path: '/demo/delay-queue',
          name: 'DelayQueue',
          component: '/examples/delay-queue/index',
          meta: {
            title: '延迟队列',
            icon: 'ri:timer-line',
            keepAlive: true
          }
        },
        {
          path: '/demo/message-queue',
          name: 'MessageQueue',
          component: '/examples/message-queue/index',
          meta: {
            title: '消息队列',
            icon: 'ri:mail-send-line',
            keepAlive: true
          }
        }
      ]
    }
  ]
}
