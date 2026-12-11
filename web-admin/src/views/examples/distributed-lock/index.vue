<!-- Redis 分布式锁实验台（Obsidian Precision · 全幅发丝线工作台） -->
<template>
  <div class="obs-lab-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">分布式锁实验</h1>
        <p class="obs-list-sub">
          实测 Redis SetNx + Lua 原子释放与看门狗续期：对比 TryLock（即时返回）与 LockAsync（排队等待）。
        </p>
      </div>
      <div class="flex-c gap-2">
        <ElButton :loading="statusLoading" @click="refreshStatus">
          <ArtSvgIcon icon="ri:refresh-line" class="mr-1 text-sm" />
          刷新状态
        </ElButton>
      </div>
    </header>

    <!-- 状态通栏指标带 -->
    <section class="lab-ribbon">
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">当前锁状态</div>
        <div class="flex-c gap-2 mt-2">
          <span
            class="size-2 rounded-full"
            :class="lockStatus.isLocked ? 'bg-danger' : 'bg-success'"
          />
          <span class="text-lg font-semibold text-g-900">
            {{ lockStatus.isLocked ? '已锁定' : '空闲可用' }}
          </span>
        </div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">锁键名 (Lock Key)</div>
        <div class="art-mono text-sm text-g-800 mt-2 truncate">
          {{ lockStatus.lockKey || 'demo:distributed:lock' }}
        </div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">剩余 TTL</div>
        <div class="art-mono text-lg font-semibold text-g-900 mt-2">
          {{ lockStatus.isLocked ? `${lockStatus.remainingTtlSeconds}s` : '0s' }}
        </div>
      </div>
    </section>

    <!-- 左右发丝线双栏 -->
    <section class="lab-split">
      <!-- 左侧交互操作区 -->
      <div class="lab-col lab-col-left">
        <!-- TryLock -->
        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">TRY LOCK</span>
            <h3 class="lab-block-title">方式一：TryLock（即时返回）</h3>
          </div>
          <p class="lab-block-desc">
            尝试获取锁，无论成功或失败都立即返回，不阻塞等待。适合防重复提交与快速失败场景。
          </p>
          <div class="flex flex-wrap items-center gap-2.5">
            <ElInputNumber
              v-model="tryLockHoldSeconds"
              :min="1"
              :max="30"
              :step="1"
              controls-position="right"
              style="width: 124px"
            />
            <span class="text-xs text-g-500">持有秒数</span>
            <ElButton type="primary" :loading="tryLocking" @click="handleTryLock">
              TryLock 获取锁
            </ElButton>
          </div>
        </div>

        <!-- LockAsync -->
        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">LOCK ASYNC</span>
            <h3 class="lab-block-title">方式二：LockAsync（排队等待）</h3>
          </div>
          <p class="lab-block-desc">
            若锁被占用则轮询重试直至获取成功或超时，并由看门狗自动续期。适合串行关键资源操作。
          </p>
          <div class="flex flex-wrap items-center gap-2.5">
            <ElInputNumber
              v-model="waitLockHoldSeconds"
              :min="1"
              :max="15"
              :step="1"
              controls-position="right"
              style="width: 112px"
            />
            <span class="text-xs text-g-500">持有(s)</span>
            <ElInputNumber
              v-model="waitLockWaitSeconds"
              :min="1"
              :max="30"
              :step="1"
              controls-position="right"
              style="width: 112px"
            />
            <span class="text-xs text-g-500">超时(s)</span>
            <ElButton :loading="waitLocking" @click="handleWaitLock">LockAsync 等待获取</ElButton>
          </div>
        </div>

        <!-- 并发竞争 -->
        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">CONCURRENCY</span>
            <h3 class="lab-block-title">并发竞争演练</h3>
          </div>
          <p class="lab-block-desc">同时发出 3 路并发请求，直观验证互斥与排队行为。</p>
          <div class="flex flex-wrap gap-2">
            <ElButton
              :loading="concurrentTryLocking"
              :disabled="concurrentTryLocking || concurrentWaitLocking"
              @click="handleConcurrentTryLock"
            >
              并发 3 × TryLock
            </ElButton>
            <ElButton
              :loading="concurrentWaitLocking"
              :disabled="concurrentTryLocking || concurrentWaitLocking"
              @click="handleConcurrentWaitLock"
            >
              并发 3 × WaitLock
            </ElButton>
          </div>
        </div>

        <!-- 终端输出面板 -->
        <div class="lab-block lab-block-last">
          <div class="flex-cb mb-2">
            <span class="text-xs font-semibold uppercase tracking-wider text-g-500">
              实时执行回执
            </span>
            <button
              v-if="logs.length"
              type="button"
              class="text-xs text-g-500 hover:text-g-900 cursor-pointer bg-transparent border-0"
              @click="logs = []"
            >
              清空
            </button>
          </div>
          <div class="lab-terminal art-mono">
            <div v-if="!logs.length" class="text-g-500">待命：触发上方任一操作查看 Redis 锁回执…</div>
            <div
              v-for="(line, idx) in logs"
              :key="idx"
              class="lab-terminal-line"
              :class="line.ok ? 'text-success' : 'text-warning'"
            >
              <span class="text-g-500 mr-2">[{{ line.time }}]</span>
              <span>{{ line.text }}</span>
            </div>
          </div>
        </div>
      </div>

      <!-- 右侧 C# 参考代码区 -->
      <div class="lab-col">
        <div class="mb-4">
          <h3 class="text-sm font-semibold text-g-900">后端 C# 调用参考</h3>
          <p class="text-xs text-g-500 mt-1">基于 FreeRedis + Lua 原子脚本，支持 using 自动释放</p>
        </div>

        <div class="mb-5">
          <div class="text-xs font-medium text-g-700 mb-2">TryLock（立即返回）</div>
          <pre class="lab-code art-mono"><code>using var locker = _cache.TryLock("my-resource", timeoutSeconds: 30);
if (locker == null)
    throw new BadRequestException("操作正在进行中，请稍后再试");

await DoSomethingAsync();</code></pre>
        </div>

        <div class="mb-5">
          <div class="text-xs font-medium text-g-700 mb-2">LockAsync（排队 + 看门狗续期）</div>
          <pre class="lab-code art-mono"><code>await using var locker = await _cache.LockAsync(
    "my-resource",
    timeout: TimeSpan.FromSeconds(30),
    waitTimeout: TimeSpan.FromSeconds(10),
    retryInterval: 200,
    enableWatchdog: true);

if (locker == null)
    throw new BadRequestException("获取锁超时");

await DoSomethingAsync();</code></pre>
        </div>

        <div class="lab-spec-list">
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">SetNx</span>
            <span>原子抢锁，严格保证单实例互斥</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">Lua Release</span>
            <span>校验唯一持有 Token 后释放，杜绝误删他人锁</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">Watchdog</span>
            <span>每 timeout/3 自动续租，防止长耗时任务提前过期</span>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
  import { ref, onMounted, onUnmounted } from 'vue'
  import { fetchTryLock, fetchWaitLock, fetchLockStatus } from '@/api/demo'

  defineOptions({ name: 'DistributedLock' })

  const tryLockHoldSeconds = ref(5)
  const waitLockHoldSeconds = ref(3)
  const waitLockWaitSeconds = ref(10)

  const tryLocking = ref(false)
  const waitLocking = ref(false)
  const statusLoading = ref(false)
  const concurrentTryLocking = ref(false)
  const concurrentWaitLocking = ref(false)

  const logs = ref<{ time: string; text: string; ok: boolean }[]>([])
  const lockStatus = ref({ isLocked: false, lockKey: '', remainingTtlSeconds: 0 })

  let refreshTimer: number | null = null

  const appendLog = (text: string, ok: boolean) => {
    const time = new Date().toLocaleTimeString('zh-CN', { hour12: false })
    logs.value.unshift({ time, text, ok })
    if (logs.value.length > 20) logs.value.pop()
  }

  const refreshStatus = async () => {
    statusLoading.value = true
    try {
      lockStatus.value = await fetchLockStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      statusLoading.value = false
    }
  }

  const handleTryLock = async () => {
    tryLocking.value = true
    try {
      const res = await fetchTryLock({ holdSeconds: tryLockHoldSeconds.value })
      appendLog(
        `TryLock: ${res.message}${res.acquired ? ` (持有 ${res.heldForMs}ms)` : ''}`,
        Boolean(res.acquired)
      )
      await refreshStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      tryLocking.value = false
    }
  }

  const handleWaitLock = async () => {
    waitLocking.value = true
    try {
      const res = await fetchWaitLock({
        holdSeconds: waitLockHoldSeconds.value,
        waitSeconds: waitLockWaitSeconds.value
      })
      appendLog(
        `LockAsync: ${res.message}${res.acquired ? ` (持有 ${res.heldForMs}ms)` : ''}`,
        Boolean(res.acquired)
      )
      await refreshStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      waitLocking.value = false
    }
  }

  const handleConcurrentTryLock = async () => {
    if (concurrentTryLocking.value || concurrentWaitLocking.value) return
    concurrentTryLocking.value = true
    try {
      const results = await Promise.all(
        Array.from({ length: 3 }, () =>
          fetchTryLock({ holdSeconds: 5 }).catch(() => ({
            acquired: false,
            message: '请求失败',
            lockKey: '',
            heldForMs: 0
          }))
        )
      )
      results.forEach((r, i) => appendLog(`并发 TryLock #${i + 1}: ${r.message}`, Boolean(r.acquired)))
      await refreshStatus()
    } finally {
      concurrentTryLocking.value = false
    }
  }

  const handleConcurrentWaitLock = async () => {
    if (concurrentTryLocking.value || concurrentWaitLocking.value) return
    concurrentWaitLocking.value = true
    try {
      const results = await Promise.all(
        Array.from({ length: 3 }, () =>
          fetchWaitLock({ holdSeconds: 2, waitSeconds: 15 }).catch(() => ({
            acquired: false,
            message: '请求失败',
            lockKey: '',
            heldForMs: 0
          }))
        )
      )
      results.forEach((r, i) =>
        appendLog(`并发 WaitLock #${i + 1}: ${r.message}`, Boolean(r.acquired))
      )
      await refreshStatus()
    } finally {
      concurrentWaitLocking.value = false
    }
  }

  onMounted(() => {
    void refreshStatus()
    refreshTimer = window.setInterval(() => void refreshStatus(), 2000)
  })

  onUnmounted(() => {
    if (refreshTimer) clearInterval(refreshTimer)
  })
</script>

<style lang="scss" scoped>
  .obs-lab-page {
    width: 100%;

    :deep(.el-button + .el-button) {
      margin-left: 0;
    }
  }

  .lab-ribbon {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    border-top: 1px solid var(--art-card-border);
    border-bottom: 1px solid var(--art-card-border);
  }

  .lab-ribbon-cell {
    padding: 18px 32px;
    border-right: 1px solid var(--art-card-border);

    &:last-child {
      border-right: none;
    }
  }

  .lab-ribbon-label {
    font-size: 11.5px;
    color: var(--art-gray-500);
  }

  .lab-split {
    display: grid;
    grid-template-columns: 1.25fr 1fr;
  }

  .lab-col {
    padding: 24px 32px 36px;
  }

  .lab-col-left {
    border-right: 1px solid var(--art-card-border);
  }

  .lab-block {
    padding-bottom: 20px;
    margin-bottom: 20px;
    border-bottom: 1px solid var(--art-card-border);

    &.lab-block-last {
      padding-bottom: 0;
      margin-bottom: 0;
      border-bottom: none;
    }
  }

  .lab-block-head {
    display: flex;
    gap: 8px;
    align-items: center;
    margin-bottom: 6px;
  }

  .lab-tag {
    padding: 2px 6px;
    font-size: 10px;
    font-weight: 600;
    color: var(--theme-color);
    background: var(--art-el-active-color);
    border-radius: 4px;
  }

  .lab-block-title {
    margin: 0;
    font-size: 13.5px;
    font-weight: 620;
    color: var(--art-gray-900);
  }

  .lab-block-desc {
    margin: 0 0 12px;
    font-size: 12.5px;
    color: var(--art-gray-600);
  }

  .lab-terminal {
    min-height: 116px;
    max-height: 220px;
    padding: 12px 14px;
    overflow-y: auto;
    font-size: 12px;
    line-height: 1.65;
    background: var(--art-surface-subtle);
    border: 1px solid var(--art-card-border);
    border-radius: 8px;
  }

  .lab-code {
    padding: 12px 14px;
    margin: 0;
    overflow-x: auto;
    font-size: 12px;
    line-height: 1.6;
    color: var(--art-gray-800);
    background: var(--art-surface-subtle);
    border: 1px solid var(--art-card-border);
    border-radius: 8px;
  }

  .lab-spec-list {
    display: flex;
    flex-direction: column;
    border-top: 1px solid var(--art-card-border);
  }

  .lab-spec-item {
    display: flex;
    gap: 12px;
    align-items: baseline;
    padding: 10px 0;
    font-size: 12.5px;
    color: var(--art-gray-600);
    border-bottom: 1px solid var(--art-card-border);
  }

  @media (width <= 960px) {
    .lab-ribbon,
    .lab-split {
      grid-template-columns: 1fr;
    }

    .lab-ribbon-cell,
    .lab-col-left {
      border-right: none;
      border-bottom: 1px solid var(--art-card-border);
    }
  }

  @media (width <= 640px) {
    .lab-ribbon-cell,
    .lab-col {
      padding-right: 16px;
      padding-left: 16px;
    }
  }
</style>
