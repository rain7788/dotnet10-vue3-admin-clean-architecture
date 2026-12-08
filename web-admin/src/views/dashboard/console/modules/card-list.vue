<template>
  <ElRow :gutter="16" class="flex">
    <ElCol v-for="(item, index) in dataList" :key="index" :sm="12" :md="6" :lg="6">
      <div
        class="art-card relative flex flex-col justify-between min-h-33 p-5 mb-4 hover:border-theme/30 transition-colors"
      >
        <div class="flex-cb">
          <span class="text-g-600 text-xs font-medium">{{ item.des }}</span>
          <div class="size-9 rounded-xl flex-cc bg-theme/10 shrink-0">
            <ArtSvgIcon :icon="item.icon" class="text-lg text-theme" />
          </div>
        </div>

        <ArtCountTo
          class="art-mono text-[26px] font-semibold tracking-tight text-g-900 mt-2.5"
          :target="item.num"
          :duration="1100"
        />

        <div class="flex-c mt-2 gap-1.5">
          <span
            class="art-mono inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium"
            :class="[
              item.change.startsWith('+')
                ? 'bg-success/12 text-success'
                : 'bg-danger/12 text-danger'
            ]"
          >
            {{ item.change }}
          </span>
          <span class="text-xs text-g-500">较上周</span>
        </div>
      </div>
    </ElCol>
  </ElRow>
</template>

<script setup lang="ts">
  interface CardDataItem {
    des: string
    icon: string
    startVal: number
    duration: number
    num: number
    change: string
  }

  /**
   * 卡片统计数据列表
   * 展示总访问次数、在线访客数、点击量和新用户等核心数据指标
   */
  const dataList = reactive<CardDataItem[]>([
    {
      des: '总访问次数',
      icon: 'ri:pie-chart-line',
      startVal: 0,
      duration: 1000,
      num: 9120,
      change: '+20%'
    },
    {
      des: '在线访客数',
      icon: 'ri:group-line',
      startVal: 0,
      duration: 1000,
      num: 182,
      change: '+10%'
    },
    {
      des: '点击量',
      icon: 'ri:fire-line',
      startVal: 0,
      duration: 1000,
      num: 9520,
      change: '-12%'
    },
    {
      des: '新用户',
      icon: 'ri:progress-2-line',
      startVal: 0,
      duration: 1000,
      num: 156,
      change: '+30%'
    }
  ])
</script>
