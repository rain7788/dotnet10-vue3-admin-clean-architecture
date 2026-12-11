<!-- Redis 延迟消息队列实验台（Obsidian Precision · 全幅发丝线工作台） -->
<template>
  <div class="obs-lab-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">原子延迟队列</h1>
        <p class="obs-list-sub">
          基于 Redis Sorted Set 与 Lua 原子脚本实现：支持精准定时触发、不覆盖去重与实时队列预览。
        </p>
      </div>
      <div class="flex-c gap-2">
        <ElButton :loading="statusLoading || previewLoading" @click="refreshAll">
          <ArtSvgIcon icon="ri:refresh-line" class="mr-1 text-sm" />
          刷新队列
        </ElButton>
      </div>
    </header>

    <!-- 队列指标通栏带 -->
    <section class="lab-ribbon">
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">总消息数</div>
        <div class="art-mono text-2xl font-semibold text-g-900 mt-1.5">{{ status.totalCount }}</div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">已到期（待消费）</div>
        <div class="art-mono text-2xl font-semibold text-danger mt-1.5">{{ status.readyCount }}</div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">等待到期</div>
        <div class="art-mono text-2xl font-semibold text-warning mt-1.5">
          {{ status.pendingCount }}
        </div>
      </div>
      <div class="lab-ribbon-cell">
        <div class="lab-ribbon-label">下一条到期时间</div>
        <div class="art-mono text-sm font-medium text-g-800 mt-2.5">
          {{ status.nextFireAtUtc ? formatTime(status.nextFireAtUtc) : '暂无待触发任务' }}
        </div>
      </div>
    </section>

    <!-- 双栏工作台 -->
    <section class="lab-split">
      <div class="lab-col lab-col-left">
        <!-- 投递 -->
        <div class="lab-block">
          <div class="lab-block-head">
            <span class="lab-tag art-mono">PUBLISH</span>
            <h3 class="lab-block-title">投递延迟任务</h3>
          </div>
          <div class="flex flex-wrap items-center gap-2.5 mt-3">
            <ElInput
              v-model="messageInput"
              placeholder="消息负载，如：order:timeout:9001"
              style="width: 260px"
              @keyup.enter="handleEnqueue"
            />
            <ElInputNumber
              v-model="delaySeconds"
              :min="1"
              :max="300"
              :step="5"
              controls-position="right"
              style="width: 112px"
            />
            <span class="text-xs text-g-500">秒后到期</span>
            <ElButton type="primary" :loading="sending" @click="handleEnqueue">投递</ElButton>
          </div>
          <div class="flex flex-wrap gap-2 mt-3">
            <ElButton
              size="small"
              :loading="batchSending"
              :disabled="batchSending"
              @click="handleBatchSend(5, 10)"
            >
              5 条 · 10s
            </ElButton>
            <ElButton
              size="small"
              :loading="batchSending"
              :disabled="batchSending"
              @click="handleBatchSend(10, 30)"
            >
              10 条 · 30s
            </ElButton>
            <ElButton
              size="small"
              :loading="batchSending"
              :disabled="batchSending"
              @click="handleGradient"
            >
              梯度 5/15/30/60s
            </ElButton>
          </div>
        </div>

        <!-- 队列预览 -->
        <div class="lab-block lab-block-last">
          <div class="flex-cb mb-3">
            <div>
              <h3 class="lab-block-title">队列消息预览（只读不消费）</h3>
              <p class="text-xs text-g-500 mt-0.5">
                后台 Worker 每秒自动原子拉取到期消息，可在系统日志检索 [DemoDelayQueue]
              </p>
            </div>
          </div>

          <ElTable
            v-if="previewList.length"
            :data="previewList"
            size="small"
            max-height="320"
            class="lab-preview-table"
          >
            <ElTableColumn label="消息内容" prop="message" min-width="190" show-overflow-tooltip />
            <ElTableColumn label="状态" width="84">
              <template #default="{ row }">
                <ElTag :type="row.isReady ? 'success' : 'warning'" size="small">
                  {{ row.isReady ? '已到期' : '等待中' }}
                </ElTag>
              </template>
            </ElTableColumn>
            <ElTableColumn label="到期时间" width="110">
              <template #default="{ row }">
                <span class="art-mono text-xs text-g-600">{{ formatTime(row.fireAtUtc) }}</span>
              </template>
            </ElTableColumn>
            <ElTableColumn label="剩余" width="76" align="right">
              <template #default="{ row }">
                <span v-if="row.isReady" class="art-mono text-xs text-success">可消费</span>
                <span v-else class="art-mono text-xs text-warning">
                  {{ row.remainingSeconds.toFixed(0) }}s
                </span>
              </template>
            </ElTableColumn>
          </ElTable>
          <div v-else class="lab-empty">当前延迟队列为空，投递任务后将实时呈现在此。</div>
        </div>
      </div>

      <!-- 右侧后端调用参考 -->
      <div class="lab-col">
        <div class="mb-4">
          <h3 class="text-sm font-semibold text-g-900">后端 C# 调用参考</h3>
          <p class="text-xs text-g-500 mt-1">ZRANGEBYSCORE + ZREM 封装在单次 Lua 脚本中，多节点并发安全</p>
        </div>

        <div class="mb-5">
          <div class="text-xs font-medium text-g-700 mb-2">投递延迟消息</div>
          <pre class="lab-code art-mono"><code>_cache.DelayQueuePublish("order:timeout", orderId, TimeSpan.FromSeconds(10));

_cache.DelayQueuePublishBatch(
    "notify:batch", messages, TimeSpan.FromMinutes(5), overwrite: false);</code></pre>
        </div>

        <div class="mb-5">
          <div class="text-xs font-medium text-g-700 mb-2">原子消费到期消息</div>
          <pre class="lab-code art-mono"><code>var messages = _cache.DelayQueueConsume("order:timeout", maxCount: 20);
foreach (var msg in messages)
{
    await CloseTimeoutOrder(msg);
}</code></pre>
        </div>

        <div class="lab-spec-list">
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">ZADD</span>
            <span>score 存 Unix 毫秒时间戳，member 存任务负载</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">Lua Atomic</span>
            <span>单脚本取出并移除到期项，避免多 Pod 重复消费</span>
          </div>
          <div class="lab-spec-item">
            <span class="art-mono text-xs text-theme">适用场景</span>
            <span>订单超时关单、异步退避重试、定时提醒推送</span>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
  import { ref, onMounted, onUnmounted } from 'vue'
  import { ElMessage } from 'element-plus'
  import {
    fetchDelayEnqueue,
    fetchDelayBatchEnqueue,
    fetchDelayQueueStatus,
    fetchDelayQueuePreview
  } from '@/api/demo'

  defineOptions({ name: 'DelayQueue' })

  const messageInput = ref('')
  const delaySeconds = ref(10)
  const sending = ref(false)
  const batchSending = ref(false)
  const statusLoading = ref(false)
  const previewLoading = ref(false)

  const status = ref({
    totalCount: 0,
    readyCount: 0,
    pendingCount: 0,
    nextFireAtUtc: null as string | null
  })
  const previewList = ref<any[]>([])

  let refreshTimer: number | null = null

  const formatTime = (utcStr: string) => {
    if (!utcStr) return '-'
    const d = new Date(utcStr.endsWith('Z') ? utcStr : utcStr + 'Z')
    return d.toLocaleTimeString('zh-CN', { hour12: false })
  }

  const refreshStatus = async () => {
    statusLoading.value = true
    try {
      status.value = await fetchDelayQueueStatus()
    } catch {
      // 全局拦截器已处理
    } finally {
      statusLoading.value = false
    }
  }

  const refreshPreview = async () => {
    previewLoading.value = true
    try {
      previewList.value = await fetchDelayQueuePreview(30)
    } catch {
      // 全局拦截器已处理
    } finally {
      previewLoading.value = false
    }
  }

  const refreshAll = async () => {
    await Promise.all([refreshStatus(), refreshPreview()])
  }

  const handleEnqueue = async () => {
    if (!messageInput.value.trim()) {
      ElMessage.warning('请输入消息内容')
      return
    }
    sending.value = true
    try {
      await fetchDelayEnqueue({
        message: messageInput.value,
        delaySeconds: delaySeconds.value
      })
      ElMessage.success(`已投递，${delaySeconds.value}s 后到期`)
      messageInput.value = ''
      await refreshAll()
    } catch {
      // 全局拦截器已处理
    } finally {
      sending.value = false
    }
  }

  const handleBatchSend = async (count: number, delay: number) => {
    batchSending.value = true
    try {
      const messages = Array.from(
        { length: count },
        (_, i) => `延迟测试 ${i + 1}/${count} - ${new Date().toLocaleTimeString()}`
      )
      await fetchDelayBatchEnqueue({ messages, delaySeconds: delay })
      ElMessage.success(`已批量投递 ${count} 条，${delay}s 后到期`)
      await refreshAll()
    } catch {
      // 全局拦截器已处理
    } finally {
      batchSending.value = false
    }
  }

  const handleGradient = async () => {
    batchSending.value = true
    try {
      const delays = [5, 15, 30, 60]
      for (const d of delays) {
        await fetchDelayEnqueue({
          message: `梯度消息 · ${d}s 后到期 - ${new Date().toLocaleTimeString()}`,
          delaySeconds: d
        })
      }
      ElMessage.success('已投递 4 条梯度延迟消息')
      await refreshAll()
    } catch {
      // 全局拦截器已处理
    } finally {
      batchSending.value = false
    }
  }

  onMounted(() => {
    void refreshAll()
    refreshTimer = window.setInterval(() => void refreshAll(), 2000)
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
    grid-template-columns: repeat(4, minmax(0, 1fr));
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
    grid-template-columns: 1.35fr 1fr;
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

  .lab-empty {
    padding: 28px 16px;
    font-size: 12.5px;
    color: var(--art-gray-500);
    text-align: center;
    background: var(--art-surface-subtle);
    border: 1px dashed var(--default-border-dashed);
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

  @media (width <= 1040px) {
    .lab-ribbon {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }

    .lab-split {
      grid-template-columns: 1fr;
    }

    .lab-col-left {
      border-right: none;
      border-bottom: 1px solid var(--art-card-border);
    }
  }

  @media (width <= 640px) {
    .lab-ribbon {
      grid-template-columns: 1fr;
    }

    .lab-ribbon-cell,
    .lab-col {
      padding-right: 16px;
      padding-left: 16px;
    }
  }
</style>
