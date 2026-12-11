<!-- 侧栏自适应导航子树（支持任意多级嵌套 + 1px 发丝线缩进引导） -->
<template>
  <template v-for="item in items" :key="getNodeKey(item)">
    <!-- 存在子菜单的嵌套目录 -->
    <div v-if="item.children && item.children.length > 0" class="obs-branch">
      <button
        type="button"
        class="obs-nav-item obs-branch-trigger"
        :class="{
          'is-open': isNodeExpanded(getNodeKey(item)),
          'has-active': hasActiveDescendant(item)
        }"
        @click="toggleNode(getNodeKey(item))"
      >
        <span class="obs-nav-item-left">
          <ArtSvgIcon
            v-if="level === 1 && item.meta.icon"
            :icon="item.meta.icon"
            class="obs-nav-icon"
          />
          <ArtSvgIcon
            v-else-if="level === 1"
            icon="ri:folder-line"
            class="obs-nav-icon"
          />
          <span class="obs-nav-label">{{ formatMenuTitle(item.meta.title) }}</span>
        </span>
        <span class="obs-branch-right">
          <span
            v-if="!isNodeExpanded(getNodeKey(item)) && hasActiveDescendant(item)"
            class="obs-nav-dot"
          />
          <ArtSvgIcon
            icon="ri:arrow-right-s-line"
            class="obs-chevron"
            :class="{ 'is-open': isNodeExpanded(getNodeKey(item)) }"
          />
        </span>
      </button>

      <div v-show="isNodeExpanded(getNodeKey(item))" class="obs-nav-subtree">
        <ObsNavBranch
          :items="item.children"
          :level="level + 1"
          :active-path="activePath"
          :expanded-keys="expandedKeys"
          @toggle="toggleNode"
          @select="emit('select', $event)"
        />
      </div>
    </div>

    <!-- 叶子页面项 -->
    <button
      v-else
      type="button"
      class="obs-nav-item"
      :class="{
        'is-active': isLeafActive(item),
        'is-nested': level > 1
      }"
      @click="emit('select', item)"
    >
      <span class="obs-nav-item-left">
        <ArtSvgIcon
          v-if="level === 1"
          :icon="item.meta.icon || 'ri:file-list-line'"
          class="obs-nav-icon"
        />
        <span class="obs-nav-label">{{ formatMenuTitle(item.meta.title) }}</span>
      </span>
      <span v-if="item.meta.showTextBadge" class="obs-nav-badge art-mono">
        {{ item.meta.showTextBadge }}
      </span>
      <span v-else-if="item.meta.showBadge" class="obs-nav-dot" />
    </button>
  </template>
</template>

<script setup lang="ts">
  import type { AppRouteRecord } from '@/types/router'
  import { formatMenuTitle } from '@/utils/router'

  defineOptions({ name: 'ObsNavBranch' })

  const props = withDefaults(
    defineProps<{
      items: AppRouteRecord[]
      level?: number
      activePath: string
      expandedKeys: Set<string>
    }>(),
    {
      level: 1
    }
  )

  const emit = defineEmits<{
    (e: 'toggle', key: string): void
    (e: 'select', item: AppRouteRecord): void
  }>()

  const getNodeKey = (item: AppRouteRecord): string => {
    return item.path || String(item.name || item.meta?.title || '')
  }

  const isNodeExpanded = (key: string): boolean => {
    return props.expandedKeys.has(key)
  }

  const isLeafActive = (item: AppRouteRecord): boolean => {
    const target = item.path || ''
    return !!target && props.activePath === target
  }

  const hasActiveDescendant = (node: AppRouteRecord): boolean => {
    if (!node.children || node.children.length === 0) return false
    for (const child of node.children) {
      if (isLeafActive(child) || hasActiveDescendant(child)) return true
    }
    return false
  }

  const toggleNode = (key: string) => {
    emit('toggle', key)
  }
</script>
