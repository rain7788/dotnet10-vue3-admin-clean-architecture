<!-- 总览指挥舱（Obsidian Precision · 全幅发丝线 + 真实后端遥测） -->
<template>
  <div class="obs-console">
    <!-- 编辑部页头 -->
    <header class="obs-page-head">
      <div>
        <h1 class="obs-title">系统运行总览</h1>
        <p class="obs-sub">
          实时呈现 .NET 10 后端健康、Serilog 审计脉搏与 RBAC 权限资产。
        </p>
      </div>
      <div class="obs-head-actions">
        <ElButton :loading="refreshing" @click="loadCockpitData">
          <ArtSvgIcon icon="ri:refresh-line" class="mr-1 text-sm" />
          刷新遥测
        </ElButton>
        <ElButton @click="goPath('/demo/distributed-lock')">分布式实验室</ElButton>
        <ElButton type="primary" @click="goPath('/system/user')">
          管理用户与访问
          <ArtSvgIcon icon="ri:arrow-right-line" class="ml-1 text-sm" />
        </ElButton>
      </div>
    </header>

    <!-- 4 列全幅发丝线 KPI 指标带（无卡片套娃） -->
    <section class="obs-kpi-ribbon">
      <div class="obs-kpi-cell" @click="goPath('/system/user')">
        <div class="obs-kpi-top">
          <span>系统用户数</span>
          <span class="art-mono">RBAC</span>
        </div>
        <div class="obs-kpi-val art-mono">{{ metrics.userTotal }}</div>
        <div class="obs-kpi-foot">
          <span class="obs-delta-ok">{{ metrics.roleTotal }} 个角色组</span>
          <span>点击进入 →</span>
        </div>
      </div>

      <div class="obs-kpi-cell" @click="goPath('/system/menu')">
        <div class="obs-kpi-top">
          <span>路由与权限点</span>
          <span class="art-mono">MENU</span>
        </div>
        <div class="obs-kpi-val art-mono">{{ metrics.menuCount }}</div>
        <div class="obs-kpi-foot">
          <span class="obs-delta-ok">{{ metrics.permissionCount }} 项按钮权限</span>
          <span>动态注册</span>
        </div>
      </div>

      <div class="obs-kpi-cell" @click="goPath('/system/log')">
        <div class="obs-kpi-top">
          <span>今日审计请求</span>
          <span class="art-mono">SERILOG</span>
        </div>
        <div class="obs-kpi-val art-mono">{{ metrics.todayLogTotal.toLocaleString() }}</div>
        <div class="obs-kpi-foot">
          <span class="obs-delta-ok">{{ metrics.successRateText }}</span>
          <span class="art-mono">avg {{ metrics.avgElapsed }}ms</span>
        </div>
      </div>

      <div class="obs-kpi-cell" @click="goPath('/demo/distributed-lock')">
        <div class="obs-kpi-top">
          <span>Redis 分布式组件</span>
          <span class="art-mono">REDIS</span>
        </div>
        <div class="obs-kpi-val art-mono">{{ metrics.queuePending }}</div>
        <div class="obs-kpi-foot">
          <span :class="metrics.isLocked ? 'text-warning font-medium' : 'obs-delta-ok'">
            锁：{{ metrics.isLocked ? '占用中' : '空闲' }}
          </span>
          <span class="art-mono">延迟 {{ metrics.delayTotal }}</span>
        </div>
      </div>
    </section>

    <!-- 左右 1px 发丝线双栏主体 -->
    <section class="obs-split-grid">
      <!-- 左栏：审计接口脉搏 + 实时请求流 -->
      <div class="obs-col obs-col-left">
        <div class="obs-sec-head">
          <div>
            <h2 class="obs-sec-title">近 12 小时接口审计脉搏</h2>
            <p class="obs-sec-meta">数据来源：sys_log 当日分表实时聚合</p>
          </div>
          <span class="obs-sec-meta art-mono">avg {{ metrics.avgElapsed }} ms</span>
        </div>

        <div class="obs-bars-wrap">
          <div
            v-for="bar in hourlyBars"
            :key="bar.hour"
            class="obs-bar-col"
            :class="{ 'is-peak': bar.isPeak && bar.count > 0 }"
            :title="`${bar.hour}:00 · ${bar.count} 条记录`"
          >
            <span class="obs-bar-count art-mono">{{ bar.count || '' }}</span>
            <div class="obs-bar-track">
              <div class="obs-bar-fill" :style="{ height: `${bar.heightPct}%` }" />
            </div>
            <span class="obs-bar-hour art-mono">{{ bar.hour }}</span>
          </div>
        </div>

        <div class="obs-stream-head">
          <span class="obs-sec-title text-xs uppercase tracking-wider text-g-500">近期审计请求</span>
          <button type="button" class="obs-link-btn" @click="goPath('/system/log')">
            查看全部日志 →
          </button>
        </div>

        <div v-if="recentLogs.length > 0" class="obs-stream-list">
          <div
            v-for="item in recentLogs"
            :key="item.id"
            class="obs-stream-row"
            @click="goPath('/system/log')"
          >
            <span class="obs-method art-mono" :class="getMethodClass(item.requestMethod)">
              {{ item.requestMethod || 'LOG' }}
            </span>
            <div class="obs-stream-path">
              <span class="art-mono font-medium text-g-900">
                {{ item.requestPath || item.message }}
              </span>
              <span class="obs-stream-sub">
                {{ item.userName || 'System' }}
                <template v-if="item.ipAddress"> · {{ item.ipAddress }}</template>
              </span>
            </div>
            <span class="obs-stream-time art-mono">
              {{ item.elapsed != null ? `${Math.round(item.elapsed)}ms · ` : ''
              }}{{ formatShortTime(item.timestamp) }}
            </span>
          </div>
        </div>
        <div v-else class="obs-empty-stream">今日暂无接口审计记录，操作后将实时呈现在此。</div>
      </div>

      <!-- 右栏：基础设施节点健康 + 分布式实验快捷入口 -->
      <div class="obs-col">
        <div class="obs-sec-head">
          <div>
            <h2 class="obs-sec-title">基础设施节点状态</h2>
            <p class="obs-sec-meta">探针接口：/common/health/ready</p>
          </div>
          <span class="obs-sec-meta art-mono">RTT {{ metrics.healthLatency }}ms</span>
        </div>

        <div class="obs-infra-list">
          <div v-for="node in infraNodes" :key="node.name" class="obs-infra-row">
            <div class="obs-infra-left">
              <span
                class="obs-pulse-dot"
                :class="node.healthy ? 'is-ok' : 'is-err'"
              />
              <div>
                <div class="obs-infra-name">{{ node.name }}</div>
                <div class="obs-infra-desc">{{ node.desc }}</div>
              </div>
            </div>
            <span class="obs-infra-val art-mono" :class="node.healthy ? 'is-ok' : 'is-err'">
              {{ node.statusText }}
            </span>
          </div>
        </div>

        <div class="obs-quick-block">
          <div class="obs-quick-label">快捷能力实验室</div>
          <button
            type="button"
            class="obs-quick-row"
            @click="goPath('/demo/distributed-lock')"
          >
            <span class="obs-quick-left">
              <span class="obs-ql-tag art-mono">LOCK</span>
              <span class="obs-ql-title">分布式锁实验</span>
              <span class="obs-ql-sub">SetNx + 看门狗续期</span>
            </span>
            <span class="text-g-500">→</span>
          </button>

          <button type="button" class="obs-quick-row" @click="goPath('/demo/delay-queue')">
            <span class="obs-quick-left">
              <span class="obs-ql-tag art-mono">DELAY</span>
              <span class="obs-ql-title">原子延迟队列</span>
              <span class="obs-ql-sub">ZSet + Lua 消费</span>
            </span>
            <span class="text-g-500">→</span>
          </button>

          <button type="button" class="obs-quick-row" @click="goPath('/demo/message-queue')">
            <span class="obs-quick-left">
              <span class="obs-ql-tag art-mono">QUEUE</span>
              <span class="obs-ql-title">轻量消息队列</span>
              <span class="obs-ql-sub">RPUSH / RPOP 异步解耦</span>
            </span>
            <span class="text-g-500">→</span>
          </button>

          <button type="button" class="obs-quick-row" @click="openExternal(WEB_LINKS.SWAGGER)">
            <span class="obs-quick-left">
              <span class="obs-ql-tag art-mono">OPENAPI</span>
              <span class="obs-ql-title">Swagger API 文档</span>
              <span class="obs-ql-sub">多端路由在线调试</span>
            </span>
            <span class="text-g-500">↗</span>
          </button>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
  import { fetchGetUserList, fetchGetRoleList, fetchGetMenuTree } from '@/api/system-manage'
  import { fetchLogList, type SysLogItem } from '@/api/system-log'
  import { fetchLockStatus, fetchQueueStatus, fetchDelayQueueStatus } from '@/api/demo'
  import { WEB_LINKS } from '@/utils/constants'
  import request from '@/utils/http'

  defineOptions({ name: 'Console' })

  const router = useRouter()
  const refreshing = ref(false)

  const metrics = reactive({
    userTotal: 0,
    roleTotal: 0,
    menuCount: 0,
    permissionCount: 0,
    todayLogTotal: 0,
    avgElapsed: 0,
    successRateText: '100% 2xx',
    isLocked: false,
    queuePending: 0,
    delayTotal: 0,
    healthLatency: 0
  })

  interface InfraNode {
    name: string
    desc: string
    healthy: boolean
    statusText: string
  }

  const infraNodes = ref<InfraNode[]>([
    {
      name: '.NET 10 Minimal API',
      desc: '四层清洁架构 · 自动 DI 与路由扫描',
      healthy: true,
      statusText: 'Healthy'
    },
    {
      name: 'MySQL 8.0 · EF Core 9',
      desc: '零外键设计 · 全局租户 QueryFilter',
      healthy: true,
      statusText: 'Healthy'
    },
    {
      name: 'Redis · FreeRedis',
      desc: '会话缓存 · 分布式锁 · Lua 延迟队列',
      healthy: true,
      statusText: 'Healthy'
    }
  ])

  const recentLogs = ref<SysLogItem[]>([])

  interface HourlyBar {
    hour: string
    count: number
    heightPct: number
    isPeak: boolean
  }

  const hourlyBars = ref<HourlyBar[]>([])

  const buildEmptyHourlyBars = (): HourlyBar[] => {
    const nowHour = new Date().getHours()
    const bars: HourlyBar[] = []
    for (let offset = 11; offset >= 0; offset--) {
      const h = (nowHour - offset + 24) % 24
      bars.push({
        hour: String(h).padStart(2, '0'),
        count: 0,
        heightPct: 8,
        isPeak: false
      })
    }
    return bars
  }

  const buildHourlyBarsFromLogs = (logs: SysLogItem[]): HourlyBar[] => {
    const bars = buildEmptyHourlyBars()
    const countMap = new Map<string, number>()
    for (const log of logs) {
      if (!log.timestamp) continue
      const d = new Date(log.timestamp)
      if (Number.isNaN(d.getTime())) continue
      const key = String(d.getHours()).padStart(2, '0')
      countMap.set(key, (countMap.get(key) || 0) + 1)
    }

    let maxCount = 0
    for (const bar of bars) {
      bar.count = countMap.get(bar.hour) || 0
      if (bar.count > maxCount) maxCount = bar.count
    }

    for (const bar of bars) {
      bar.heightPct = maxCount > 0 ? Math.max(10, Math.round((bar.count / maxCount) * 100)) : 10
      bar.isPeak = maxCount > 0 && bar.count === maxCount
    }
    return bars
  }

  const countMenusAndPerms = (
    nodes: Api.SystemManage.MenuTreeItem[]
  ): { menus: number; perms: number } => {
    let menus = 0
    let perms = 0
    const walk = (list: Api.SystemManage.MenuTreeItem[]) => {
      for (const item of list) {
        menus += 1
        if (Array.isArray(item.permissions)) {
          perms += item.permissions.length
        }
        if (Array.isArray(item.children) && item.children.length > 0) {
          walk(item.children)
        }
      }
    }
    walk(nodes)
    return { menus, perms }
  }

  const getLocalToday = (): string => {
    const now = new Date()
    const y = now.getFullYear()
    const m = String(now.getMonth() + 1).padStart(2, '0')
    const d = String(now.getDate()).padStart(2, '0')
    return `${y}-${m}-${d}`
  }

  const loadCockpitData = async () => {
    refreshing.value = true
    const healthStart = performance.now()

    const [userRes, roleRes, menuRes, logRes, healthRes, lockRes, queueRes, delayRes] =
      await Promise.allSettled([
        fetchGetUserList({ pageIndex: 1, pageSize: 1 }),
        fetchGetRoleList({ pageIndex: 1, pageSize: 1 }),
        fetchGetMenuTree(),
        fetchLogList({ queryDate: getLocalToday(), pageIndex: 1, pageSize: 100 }),
        request.get<{ status?: string; checks?: Record<string, { status?: string }> }>({
          url: '/common/health/ready',
          showErrorMessage: false
        }),
        fetchLockStatus(),
        fetchQueueStatus(),
        fetchDelayQueueStatus()
      ])

    if (userRes.status === 'fulfilled') {
      metrics.userTotal = userRes.value?.total ?? 0
    }
    if (roleRes.status === 'fulfilled') {
      metrics.roleTotal = roleRes.value?.total ?? 0
    }
    if (menuRes.status === 'fulfilled' && Array.isArray(menuRes.value)) {
      const counts = countMenusAndPerms(menuRes.value)
      metrics.menuCount = counts.menus
      metrics.permissionCount = counts.perms
    }
    if (logRes.status === 'fulfilled' && logRes.value) {
      const list = Array.isArray(logRes.value.data) ? logRes.value.data : []
      metrics.todayLogTotal = logRes.value.total ?? list.length
      recentLogs.value = list.slice(0, 6)
      hourlyBars.value = buildHourlyBarsFromLogs(list)

      const withElapsed = list.filter((x) => typeof x.elapsed === 'number')
      if (withElapsed.length > 0) {
        const sum = withElapsed.reduce((acc, x) => acc + (x.elapsed || 0), 0)
        metrics.avgElapsed = Math.round(sum / withElapsed.length)
      } else {
        metrics.avgElapsed = 0
      }

      if (list.length > 0) {
        const errorCount = list.filter(
          (x) =>
            (typeof x.statusCode === 'number' && x.statusCode >= 500) ||
            x.level === 'Error' ||
            x.level === 'Fatal'
        ).length
        const pct = (((list.length - errorCount) / list.length) * 100).toFixed(1)
        metrics.successRateText = errorCount === 0 ? '100% 正常' : `${pct}% 正常`
      } else {
        metrics.successRateText = '运行正常'
      }
    } else {
      hourlyBars.value = buildEmptyHourlyBars()
    }

    metrics.healthLatency = Math.max(1, Math.round(performance.now() - healthStart))
    if (healthRes.status === 'fulfilled' && healthRes.value) {
      const checks = healthRes.value.checks || {}
      const apiHealthy = String(healthRes.value.status || '').toLowerCase() === 'healthy'
      const mysqlEntry = Object.entries(checks).find(([k]) => k.toLowerCase().includes('mysql'))
      const redisEntry = Object.entries(checks).find(([k]) => k.toLowerCase().includes('redis'))
      const mysqlOk = mysqlEntry
        ? String(mysqlEntry[1]?.status || '').toLowerCase() === 'healthy'
        : apiHealthy
      const redisOk = redisEntry
        ? String(redisEntry[1]?.status || '').toLowerCase() === 'healthy'
        : apiHealthy

      infraNodes.value = [
        {
          name: '.NET 10 Minimal API',
          desc: '四层清洁架构 · 自动 DI 与路由扫描',
          healthy: apiHealthy,
          statusText: apiHealthy ? 'Healthy' : 'Degraded'
        },
        {
          name: 'MySQL 8.0 · EF Core 9',
          desc: '零外键设计 · 全局租户 QueryFilter',
          healthy: mysqlOk,
          statusText: mysqlOk ? 'Healthy' : 'Unhealthy'
        },
        {
          name: 'Redis · FreeRedis',
          desc: '会话缓存 · 分布式锁 · Lua 延迟队列',
          healthy: redisOk,
          statusText: redisOk ? 'Healthy' : 'Unhealthy'
        }
      ]
    }

    if (lockRes.status === 'fulfilled' && lockRes.value) {
      metrics.isLocked = Boolean(lockRes.value.isLocked)
    }
    if (queueRes.status === 'fulfilled' && queueRes.value) {
      metrics.queuePending = queueRes.value.queueLength ?? 0
    }
    if (delayRes.status === 'fulfilled' && delayRes.value) {
      metrics.delayTotal = delayRes.value.totalCount ?? 0
    }

    refreshing.value = false
  }

  const getMethodClass = (method?: string): string => {
    const m = (method || '').toUpperCase()
    if (m === 'POST' || m === 'PUT') return 'is-post'
    if (m === 'DELETE') return 'is-del'
    return 'is-get'
  }

  const formatShortTime = (timestamp?: string): string => {
    if (!timestamp) return '-'
    const d = new Date(timestamp)
    if (Number.isNaN(d.getTime())) return timestamp
    const hh = String(d.getHours()).padStart(2, '0')
    const mm = String(d.getMinutes()).padStart(2, '0')
    const ss = String(d.getSeconds()).padStart(2, '0')
    return `${hh}:${mm}:${ss}`
  }

  const goPath = (path: string) => {
    router.push(path)
  }

  const openExternal = (url: string) => {
    window.open(url, '_blank', 'noopener,noreferrer')
  }

  onMounted(() => {
    hourlyBars.value = buildEmptyHourlyBars()
    void loadCockpitData()
  })
</script>

<style lang="scss" scoped>
  .obs-console {
    width: 100%;
    min-height: 100%;
  }

  .obs-page-head {
    display: flex;
    flex-wrap: wrap;
    gap: 16px;
    align-items: flex-end;
    justify-content: space-between;
    padding: 22px 32px 20px;
  }

  .obs-title {
    margin: 0;
    font-size: 23px;
    font-weight: 660;
    line-height: 1.2;
    color: var(--art-gray-900);
    letter-spacing: -0.028em;
  }

  .obs-sub {
    margin: 6px 0 0;
    font-size: 13px;
    color: var(--art-gray-600);
  }

  .obs-head-actions {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    align-items: center;
  }

  /* 4 列全幅发丝线 KPI 指标带 */
  .obs-kpi-ribbon {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    border-top: 1px solid var(--art-card-border);
    border-bottom: 1px solid var(--art-card-border);
  }

  .obs-kpi-cell {
    padding: 20px 32px;
    cursor: pointer;
    border-right: 1px solid var(--art-card-border);
    transition: background-color 0.14s ease;

    &:last-child {
      border-right: none;
    }

    &:hover {
      background-color: var(--art-hover-color);
    }
  }

  .obs-kpi-top {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 10px;
    font-size: 12px;
    color: var(--art-gray-600);
  }

  .obs-kpi-val {
    font-size: 28px;
    font-weight: 680;
    line-height: 1.08;
    color: var(--art-gray-900);
    letter-spacing: -0.03em;
  }

  .obs-kpi-foot {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-top: 9px;
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  .obs-delta-ok {
    font-weight: 550;
    color: var(--art-success);
  }

  /* 左右发丝线双栏 */
  .obs-split-grid {
    display: grid;
    grid-template-columns: 1.5fr 1fr;
    min-height: 440px;
  }

  .obs-col {
    padding: 24px 32px 36px;
  }

  .obs-col-left {
    border-right: 1px solid var(--art-card-border);
  }

  .obs-sec-head {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    margin-bottom: 18px;
  }

  .obs-sec-title {
    margin: 0;
    font-size: 13.5px;
    font-weight: 630;
    color: var(--art-gray-900);
  }

  .obs-sec-meta {
    margin: 2px 0 0;
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  /* 近 12 小时柱状脉搏 */
  .obs-bars-wrap {
    position: relative;
    display: flex;
    gap: 10px;
    align-items: flex-end;
    height: 158px;
    padding: 6px 0 8px;
    background-image:
      linear-gradient(to bottom, transparent 33%, var(--art-card-border) 33%, var(--art-card-border) calc(33% + 1px), transparent calc(33% + 1px)),
      linear-gradient(to bottom, transparent 66%, var(--art-card-border) 66%, var(--art-card-border) calc(66% + 1px), transparent calc(66% + 1px));
    border-bottom: 1px solid var(--art-card-border);
  }

  .obs-bar-col {
    display: flex;
    flex: 1;
    flex-direction: column;
    gap: 5px;
    align-items: center;
    height: 100%;
  }

  .obs-bar-count {
    height: 14px;
    font-size: 10px;
    color: var(--art-gray-500);
  }

  .obs-bar-track {
    display: flex;
    flex: 1;
    align-items: flex-end;
    width: 100%;
  }

  .obs-bar-fill {
    width: 100%;
    background: var(--art-active-color);
    border-radius: 4px 4px 1px 1px;
    transition:
      height 0.25s cubic-bezier(0.22, 1, 0.36, 1),
      background-color 0.16s ease;
  }

  .obs-bar-col:hover .obs-bar-fill {
    background: var(--art-el-active-color);
    box-shadow: inset 0 0 0 1px var(--theme-color);
  }

  .obs-bar-col.is-peak .obs-bar-fill {
    background: linear-gradient(180deg, var(--theme-color) 0%, color-mix(in srgb, var(--theme-color) 76%, transparent) 100%);
    box-shadow: 0 0 18px color-mix(in srgb, var(--theme-color) 28%, transparent);
  }

  .obs-bar-hour {
    font-size: 10.5px;
    color: var(--art-gray-500);
  }

  /* 近期审计请求流 */
  .obs-stream-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-top: 18px;
    margin-bottom: 6px;
  }

  .obs-link-btn {
    padding: 0;
    font-size: 12px;
    color: var(--art-gray-600);
    cursor: pointer;
    background: transparent;
    border: none;
    outline: none;
    transition: color 0.14s;

    &:hover {
      color: var(--art-gray-900);
    }
  }

  .obs-stream-row {
    display: grid;
    grid-template-columns: 54px minmax(0, 1fr) auto;
    gap: 12px;
    align-items: center;
    padding: 10px 6px;
    margin: 0 -6px;
    font-size: 12.5px;
    cursor: pointer;
    border-bottom: 1px solid var(--art-card-border);
    border-radius: 6px;
    transition: background-color 0.12s;

    &:last-child {
      border-bottom: none;
    }

    &:hover {
      background-color: var(--art-hover-color);
    }
  }

  .obs-method {
    padding: 2px 6px;
    font-size: 10.5px;
    font-weight: 600;
    text-align: center;
    border-radius: 4px;

    &.is-get {
      color: var(--art-success);
      background: color-mix(in srgb, var(--art-success) 12%, transparent);
    }

    &.is-post {
      color: var(--theme-color);
      background: var(--art-el-active-color);
    }

    &.is-del {
      color: var(--art-danger);
      background: color-mix(in srgb, var(--art-danger) 12%, transparent);
    }
  }

  .obs-stream-path {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .obs-stream-sub {
    margin-left: 8px;
    font-size: 12px;
    color: var(--art-gray-500);
  }

  .obs-stream-time {
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  .obs-empty-stream {
    padding: 24px 0;
    font-size: 12.5px;
    color: var(--art-gray-500);
    text-align: center;
  }

  /* 基础设施健康列表 */
  .obs-infra-row {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 13px 0;
    border-bottom: 1px solid var(--art-card-border);
  }

  .obs-infra-left {
    display: flex;
    gap: 10px;
    align-items: center;
  }

  .obs-pulse-dot {
    width: 7px;
    height: 7px;
    border-radius: 99px;

    &.is-ok {
      background: var(--art-success);
      box-shadow: 0 0 0 3px color-mix(in srgb, var(--art-success) 18%, transparent);
    }

    &.is-err {
      background: var(--art-danger);
      box-shadow: 0 0 0 3px color-mix(in srgb, var(--art-danger) 18%, transparent);
    }
  }

  .obs-infra-name {
    font-size: 13px;
    font-weight: 600;
    color: var(--art-gray-900);
  }

  .obs-infra-desc {
    margin-top: 2px;
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  .obs-infra-val {
    font-size: 12px;
    font-weight: 550;

    &.is-ok {
      color: var(--art-success);
    }

    &.is-err {
      color: var(--art-danger);
    }
  }

  /* 快捷能力实验室 */
  .obs-quick-block {
    display: flex;
    flex-direction: column;
    gap: 2px;
    margin-top: 22px;
  }

  .obs-quick-label {
    margin-bottom: 6px;
    font-size: 10.5px;
    font-weight: 650;
    color: var(--art-gray-500);
    text-transform: uppercase;
    letter-spacing: 0.07em;
  }

  .obs-quick-row {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 10px;
    margin: 0 -10px;
    text-align: left;
    cursor: pointer;
    background: transparent;
    border: none;
    border-radius: 8px;
    outline: none;
    transition: background-color 0.14s;

    &:hover {
      background-color: var(--art-hover-color);
    }
  }

  .obs-quick-left {
    display: flex;
    gap: 9px;
    align-items: center;
  }

  .obs-ql-tag {
    display: inline-block;
    flex-shrink: 0;
    min-width: 58px;
    padding: 2px 6px;
    font-size: 10px;
    font-weight: 600;
    color: var(--theme-color);
    text-align: center;
    background: var(--art-el-active-color);
    border-radius: 4px;
  }

  .obs-ql-title {
    font-size: 13px;
    font-weight: 550;
    color: var(--art-gray-900);
  }

  .obs-ql-sub {
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  @media (width <= 1080px) {
    .obs-kpi-ribbon {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }

    .obs-kpi-cell:nth-child(2n) {
      border-right: none;
    }

    .obs-kpi-cell:nth-child(-n + 2) {
      border-bottom: 1px solid var(--art-card-border);
    }

    .obs-split-grid {
      grid-template-columns: 1fr;
    }

    .obs-col-left {
      border-right: none;
      border-bottom: 1px solid var(--art-card-border);
    }
  }

  @media (width <= 640px) {
    .obs-page-head,
    .obs-kpi-cell,
    .obs-col {
      padding-right: 16px;
      padding-left: 16px;
    }

    .obs-kpi-ribbon {
      grid-template-columns: 1fr;
    }

    .obs-kpi-cell {
      border-right: none;
      border-bottom: 1px solid var(--art-card-border);

      &:last-child {
        border-bottom: none;
      }
    }
  }
</style>
