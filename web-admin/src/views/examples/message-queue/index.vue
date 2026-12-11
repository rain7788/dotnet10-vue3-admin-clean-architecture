<!-- Redis 消息队列实验台（Obsidian Precision · 全幅发丝线工作台） -->
<template>
  <div class="obs-lab-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">轻量异步消息队列</h1>
        <p class="obs-list-sub">
          基于 Redis List（LPUSH 入队 + RPOP 消费）与长运行后台任务实现削峰填谷与业务解耦。
        </p>
      </div>
      <div class="flex-c gap-2">
        <ElButton :loading="refreshing" @click="refreshQueueStatus">
          <ArtSvgIcon icon="ri:refresh-line" class="mr-1 text-sm" />
          刷新长度
        </ElButton>
      </div>
    </header>

    <section class="lab-ribbon">
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">待消费队列长度 (LLEN)</div>
        <div class="art-mono text-2xl font-semibold text-g-900 mt-1.5">{{ queueLength }}</div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">后台消费者</div>
        <div class="art-mono text-sm font-medium text-success mt-2.5">
          DemoMessageQueueWorker · Active
        </div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">单轮窗口 / 处理间隔</div>
        <div class="art-mono text-sm font-medium text-g-800 mt-2.5">30s / 20ms</div>
      </div>
    </section>

    <section class="lab-split">
      <div class="lab-col lab-col-left">
        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">LPUSH</span>
            <h3 class="lab-block-title">单条入队</h3>
          </div>
          <div class="flex flex-wrap items-center gap-2.5 mt-3">
            <ElInput
              v-model="messageInput"
              placeholder="输入消息负载，回车立即入队…"
              style="width: 300px"
              @keyup.enter="handleEnqueue"
            />
            <ElButton type="primary" :loading="sending" @click="handleEnqueue">发送消息</ElButton>
          </div>
        </div>

        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">BATCH</span>
            <h3 class="lab-block-title">批量压测推送</h3>
          </div>
          <p class="lab-block-desc">一次性批量推入多条测试消息，观察上方 LLEN 实时归零过程。</p>
          <div class="flex flex-wrap gap-2">
            <ElButton :loading="sending" @click="handleBatchSend(5)">推送 5 条</ElButton>
            <ElButton :loading="sending" @click="handleBatchSend(20)">推送 20 条</ElButton>
            <ElButton :loading="sending" @click="handleBatchSend(100)">推送 100 条</ElButton>
          </div>
        </div>

        <div class="lab-block lab-block-last">
          <div class="text-xs font-semibold uppercase tracking-wider text-g-500 mb-2">
            操作回执
          </div>
          <div class="lab-terminal art-mono">
            <div v-if="!logs.length" class="text-g-500">
              待命：发送消息后，后台 Worker 每秒自动 RPOP 消费（日志关键字 [DemoQueue]）…
            </div>
            <div v-for="(line, i) in logs" :key="i" class="text-g-800">
              <span class="text-g-500 mr-2">[{{ line.time }}]</span>
              <span>{{ line.text }}</span>
            </div>
          </div>
        </div>
      </div>

      <div class="lab-col">
        <div class="mb-4">
          <h3 class="text-sm font-semibold text-g-900">后端接口与调度机制</h3>
          <p class="text-xs text-g-500 mt-1">零额外 MQ 中间件依赖，直接复用 Redis 与内置任务调度器</p>
        </div>

        <div class="lab-spec-list">
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">POST /enqueue</span>
            <span>使用 Redis LPUSH 从左侧写入消息，支持批量 100 条</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">GET /status</span>
            <span>使用 Redis LLEN 实时查询当前堆积长度</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">AddLongRunningTask</span>
            <span>分布式锁保护单 Pod 消费，30s 窗口后自动轮换释放</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">适用场景</span>
            <span>邮件/短信异步推送、请求削峰填谷、服务间轻量解耦</span>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
  import { ref, onMounted, onUnmounted } from 'vue'
  import { ElMessage } from 'element-plus'
  import { fetchEnqueueMessage, fetchBatchEnqueueMessage, fetchQueueStatus } from '@/api/demo'

  defineOptions({ name: 'MessageQueue' })

  const messageInput = ref('')
  const queueLength = ref(0)
  const sending = ref(false)
  const refreshing = ref(false)
  const logs = ref<{ time: string; text: string }[]>([])
  let refreshTimer: number | null = null

  const appendLog = (text: string) => {
    const time = new Date().toLocaleTimeString('zh-CN', { hour12: false })
    logs.value.unshift({ time, text })
    if (logs.value.length > 20) logs.value.pop()
  }

  const handleEnqueue = async () => {
    if (!messageInput.value.trim()) {
      ElMessage.warning('请输入消息内容')
      return
    }

    sending.value = true
    try {
      const payload = messageInput.value
      await fetchEnqueueMessage({ message: payload })
      ElMessage.success('消息已入队')
      appendLog(`LPUSH 成功: "${payload}"`)
      messageInput.value = ''
      await refreshQueueStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      sending.value = false
    }
  }

  const refreshQueueStatus = async () => {
    refreshing.value = true
    try {
      const res = await fetchQueueStatus()
      queueLength.value = res.queueLength || 0
    } catch (error) {
      console.error('获取队列状态失败', error)
    } finally {
      refreshing.value = false
    }
  }

  const handleBatchSend = async (count: number) => {
    sending.value = true
    try {
      const messages = Array.from(
        { length: count },
        (_, i) => `批量测试消息 ${i + 1}/${count} - ${new Date().toLocaleTimeString()}`
      )
      await fetchBatchEnqueueMessage({ messages })
      ElMessage.success(`已批量发送 ${count} 条消息`)
      appendLog(`BATCH LPUSH × ${count} 完成`)
      await refreshQueueStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      sending.value = false
    }
  }

  onMounted(() => {
    void refreshQueueStatus()
    refreshTimer = window.setInterval(() => void refreshQueueStatus(), 2000)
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
    margin: 6px 0 12px;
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
