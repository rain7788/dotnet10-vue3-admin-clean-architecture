<template>
  <div class="art-card p-6 mb-5 max-sm:mb-4">
    <div class="flex flex-wrap items-start justify-between gap-6">
      <div class="max-w-xl">
        <div class="flex-c flex-wrap gap-2.5">
          <ArtLogo :size="30" />
          <h2 class="text-lg font-semibold tracking-tight text-g-900 whitespace-nowrap">
            关于 {{ systemName }}
          </h2>
          <span
            class="art-mono text-xs px-2.5 py-0.5 rounded-full bg-theme/10 text-theme font-medium whitespace-nowrap"
          >
            .NET 10 + Vue 3.5
          </span>
        </div>
        <p class="text-g-600 text-sm mt-2.5 leading-relaxed">
          {{ systemName }} 是一款基于清洁架构与现代设计美学的全栈后台框架，内置多端 RBAC
          鉴权、动态菜单权限、分布式基础设施与审计日志体系。
        </p>
      </div>

      <div class="grid grid-cols-2 sm:grid-cols-4 gap-3 w-full lg:w-auto lg:min-w-[520px]">
        <button
          v-for="link in linkList"
          :key="link.label"
          type="button"
          class="flex flex-col justify-between p-3.5 text-left border border-[var(--default-border)] c-p rounded-xl bg-[var(--art-surface-subtle)] hover:border-theme/45 hover:-translate-y-0.5 transition-all duration-200"
          @click="goPage(link.url)"
        >
          <div class="flex-cb w-full">
            <ArtSvgIcon :icon="link.icon" class="text-lg text-theme" />
            <ArtSvgIcon icon="ri:arrow-right-up-line" class="text-sm text-g-500" />
          </div>
          <div class="mt-3">
            <div class="text-sm font-medium text-g-900">{{ link.label }}</div>
            <div class="text-xs text-g-500 mt-0.5">{{ link.desc }}</div>
          </div>
        </button>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
  import AppConfig from '@/config'
  import { WEB_LINKS } from '@/utils/constants'

  const systemName = AppConfig.systemInfo.name

  const linkList = [
    { label: '项目官网', desc: '特性与架构总览', icon: 'ri:compass-3-line', url: WEB_LINKS.DOCS },
    {
      label: '开发文档',
      desc: '前后端指南',
      icon: 'ri:book-open-line',
      url: WEB_LINKS.INTRODUCE
    },
    {
      label: 'Swagger API',
      desc: '在线接口调试',
      icon: 'ri:terminal-box-line',
      url: WEB_LINKS.SWAGGER
    },
    { label: 'GitHub', desc: '开源代码仓库', icon: 'ri:github-line', url: WEB_LINKS.GITHUB_HOME }
  ]

  /**
   * 在新标签页中打开指定 URL
   * @param url 要打开的网页地址
   */
  const goPage = (url: string): void => {
    window.open(url, '_blank', 'noopener,noreferrer')
  }
</script>
