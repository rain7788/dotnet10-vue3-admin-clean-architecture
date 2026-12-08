<!-- 布局容器（C1 · macOS 浮岛视窗外壳） -->
<template>
  <div class="app-layout" :class="{ 'is-macos-shell': isMacosShell }">
    <aside id="app-sidebar">
      <ArtSidebarMenu />
    </aside>

    <main id="app-main">
      <div id="app-header">
        <ArtHeaderBar />
      </div>
      <div id="app-content">
        <ArtPageContent />
      </div>
    </main>

    <div id="app-global">
      <ArtGlobalComponent />
    </div>
  </div>
</template>

<script setup lang="ts">
  import { MenuTypeEnum } from '@/enums/appEnum'
  import { useSettingStore } from '@/store/modules/setting'

  defineOptions({ name: 'AppLayout' })

  const settingStore = useSettingStore()
  const { menuType } = storeToRefs(settingStore)

  // 左侧菜单与双栏菜单启用 macOS 独立浮岛画布视窗；顶部/混合菜单保留全宽导航结构
  const isMacosShell = computed(
    () => menuType.value === MenuTypeEnum.LEFT || menuType.value === MenuTypeEnum.DUAL_MENU
  )
</script>

<style lang="scss" scoped>
  @use './style';
</style>
