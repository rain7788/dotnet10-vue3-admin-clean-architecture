<!-- 左侧菜单 或 双列菜单 -->
<template>
  <div
    class="layout-sidebar"
    v-if="showLeftMenu || isDualMenu"
    :class="{ 'no-border': menuList.length === 0 }"
  >
    <!-- 双列菜单（左侧） -->
    <div
      v-if="isDualMenu"
      class="dual-menu-left"
      :style="{ width: dualMenuShowText ? '80px' : '64px', background: getMenuTheme.background }"
    >
      <ArtLogo class="logo" @click="navigateToHome" />

      <ElScrollbar style="height: calc(100% - 135px)">
        <ul>
          <li v-for="menu in firstLevelMenus" :key="menu.path" @click="handleMenuJump(menu, true)">
            <ElTooltip
              class="box-item"
              effect="dark"
              :content="$t(menu.meta.title)"
              placement="right"
              :offset="15"
              :hide-after="0"
              :disabled="dualMenuShowText"
            >
              <div
                :class="{
                  'is-active': menu.meta.isFirstLevel
                    ? menu.path === route.path
                    : menu.path === firstLevelMenuPath
                }"
                :style="{
                  height: dualMenuShowText ? '60px' : '46px'
                }"
              >
                <ArtSvgIcon
                  class="menu-icon text-g-700 dark:text-g-800"
                  :icon="menu.meta.icon"
                  :style="{
                    marginBottom: dualMenuShowText ? '5px' : '0'
                  }"
                />
                <span v-if="dualMenuShowText" class="text-md text-g-700">
                  {{ $t(menu.meta.title) }}
                </span>
                <div v-if="menu.meta.showBadge" class="art-badge art-badge-dual" />
              </div>
            </ElTooltip>
          </li>
        </ul>
      </ElScrollbar>

      <ArtIconButton
        class="switch-btn size-10"
        icon="ri:arrow-left-right-fill"
        @click="toggleDualMenuMode"
      />
    </div>

    <!-- 左侧菜单 || 双列菜单（右侧） -->
    <div
      v-show="menuList.length > 0"
      class="menu-left"
      :class="`menu-left-${getMenuTheme.theme} menu-left-${!menuOpen ? 'close' : 'open'}`"
      :style="{ background: getMenuTheme.background }"
    >
      <!-- Logo、系统名称 -->
      <div
        class="header"
        @click="navigateToHome"
        :style="{
          background: getMenuTheme.background
        }"
      >
        <div v-if="!isDualMenu" class="brand-mark art-mono">A</div>

        <div
          v-if="menuOpen"
          class="brand-meta"
          :class="{ 'is-dual-menu-name': isDualMenu }"
        >
          <p class="brand-title" :style="{ color: getMenuTheme.systemNameColor }">
            {{ AppConfig.systemInfo.name }}
          </p>
          <span class="brand-ver art-mono">.NET 10 · v{{ appVersion }}</span>
        </div>
      </div>

      <!-- 侧栏内置 ⌘K 命令面板入口 -->
      <div v-if="useFlatGroupedNav" class="sidebar-cmd-wrap">
        <button type="button" class="sidebar-cmd-btn" @click="openCommandPalette">
          <span class="flex-c gap-2">
            <ArtSvgIcon icon="ri:search-line" class="text-[13px]" />
            <span>搜索或跳转…</span>
          </span>
          <span class="sidebar-cmd-kbd art-mono">{{ isWindows ? 'Ctrl K' : '⌘K' }}</span>
        </button>
      </div>

      <!-- 展开态：静态不可折叠分组小标题 + 可折叠多级子树（1px 竖向引导线） -->
      <ElScrollbar v-if="useFlatGroupedNav" class="obs-nav-scroll">
        <nav class="obs-nav-groups" aria-label="主导航">
          <div v-for="group in flatNavGroups" :key="group.key" class="obs-nav-group">
            <div v-if="group.label" class="obs-nav-group-label">{{ group.label }}</div>

            <div class="obs-nav-list">
              <ObsNavBranch
                :items="group.items"
                :level="1"
                :active-path="routerPath"
                :expanded-keys="expandedBranchKeys"
                @toggle="toggleBranch"
                @select="handleFlatNavClick"
              />
            </div>
          </div>
        </nav>
      </ElScrollbar>

      <!-- 折叠态或双列菜单：保留 ElMenu 悬浮图标栏 -->
      <ElScrollbar v-else :style="scrollbarStyle">
        <ElMenu
          :class="'el-menu-' + getMenuTheme.theme"
          :collapse="!menuOpen"
          :default-active="routerPath"
          :text-color="getMenuTheme.textColor"
          :unique-opened="uniqueOpened"
          :background-color="getMenuTheme.background"
          :default-openeds="defaultOpenedMenus"
          :popper-class="`menu-left-popper menu-left-${getMenuTheme.theme}-popper`"
          :show-timeout="50"
          :hide-timeout="50"
        >
          <SidebarSubmenu
            :list="menuList"
            :isMobile="isMobileMode"
            :theme="getMenuTheme"
            @close="handleMenuClose"
          />
        </ElMenu>
      </ElScrollbar>

      <!-- 侧栏底部用户信息卡 -->
      <div v-if="useFlatGroupedNav" class="obs-sidebar-footer">
        <ArtUserMenu variant="sidebar" />
      </div>

      <!-- 双列菜单右侧折叠按钮 -->
      <div class="dual-menu-collapse-btn" v-if="isDualMenu" @click="toggleMenuVisibility">
        <ArtSvgIcon
          class="text-g-500/70"
          :icon="menuOpen ? 'ri:arrow-left-wide-fill' : 'ri:arrow-right-wide-fill'"
        />
      </div>

      <div
        class="menu-model"
        @click="toggleMenuVisibility"
        :style="{
          opacity: !menuOpen ? 0 : 1,
          transform: showMobileModal ? 'scale(1)' : 'scale(0)'
        }"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
  import AppConfig from '@/config'
  import type { AppRouteRecord } from '@/types/router'
  import { useSettingStore } from '@/store/modules/setting'
  import { MenuTypeEnum, MenuWidth } from '@/enums/appEnum'
  import { useMenuStore } from '@/store/modules/menu'
  import { isIframe, handleMenuJump } from '@/utils/navigation'
  import { formatMenuTitle } from '@/utils/router'
  import SidebarSubmenu from './widget/SidebarSubmenu.vue'
  import ObsNavBranch from './widget/ObsNavBranch.vue'
  import ArtUserMenu from '@/components/core/layouts/art-header-bar/widget/ArtUserMenu.vue'
  import { useCommon } from '@/hooks/core/useCommon'
  import { mittBus } from '@/utils/sys'
  import { useWindowSize, useTimeoutFn } from '@vueuse/core'

  defineOptions({ name: 'ArtSidebarMenu' })

  const isWindows = navigator.userAgent.includes('Windows')
  const appVersion = import.meta.env.VITE_VERSION || '3.0.2'
  const openCommandPalette = (event: MouseEvent) => {
    ;(event.currentTarget as HTMLElement | null)?.blur()
    mittBus.emit('openSearchDialog')
  }

  const MOBILE_BREAKPOINT = 800
  const ANIMATION_DELAY = 350
  const MENU_CLOSE_WIDTH = MenuWidth.CLOSE

  const route = useRoute()
  const router = useRouter()
  const settingStore = useSettingStore()

  const { getMenuOpenWidth, menuType, uniqueOpened, dualMenuShowText, menuOpen, getMenuTheme } =
    storeToRefs(settingStore)

  // 组件内部状态
  const defaultOpenedMenus = ref<string[]>([])
  const isMobileMode = ref(false)
  const showMobileModal = ref(false)

  // 使用 VueUse 的窗口尺寸监听
  const { width } = useWindowSize()

  // 菜单宽度相关
  const menuopenwidth = computed(() => getMenuOpenWidth.value)
  const menuclosewidth = computed(() => MENU_CLOSE_WIDTH)

  // 菜单类型判断
  const isTopLeftMenu = computed(() => menuType.value === MenuTypeEnum.TOP_LEFT)
  const showLeftMenu = computed(
    () => menuType.value === MenuTypeEnum.LEFT || menuType.value === MenuTypeEnum.TOP_LEFT
  )
  const isDualMenu = computed(() => menuType.value === MenuTypeEnum.DUAL_MENU)
  const useFlatGroupedNav = computed(() => menuOpen.value && !isDualMenu.value)

  interface FlatNavGroup {
    key: string
    label: string
    items: AppRouteRecord[]
  }

  const isNavigableLeaf = (item: AppRouteRecord): boolean => {
    return !!(
      !item.meta?.isHide &&
      ((item.path && item.path.trim()) || item.meta?.link || item.meta?.isIframe === true) &&
      (item.component || item.meta?.link || item.meta?.isIframe === true)
    )
  }

  // 递归清洗可见菜单树，完整保留 2 级 / 3 级 / 4 级嵌套目录结构
  const buildVisibleTree = (items: AppRouteRecord[]): AppRouteRecord[] => {
    const result: AppRouteRecord[] = []
    for (const item of items) {
      if (item.meta?.isHide) continue
      if (item.children && item.children.length > 0) {
        const visibleChildren = buildVisibleTree(item.children)
        if (visibleChildren.length > 0) {
          result.push({ ...item, children: visibleChildren })
          continue
        }
      }
      if (isNavigableLeaf(item)) {
        result.push({ ...item, children: undefined })
      }
    }
    return result
  }

  const flatNavGroups = computed<FlatNavGroup[]>(() => {
    const groups: FlatNavGroup[] = []
    for (const top of menuList.value) {
      if (top.meta?.isHide) continue
      const key = top.path || String(top.name || top.meta.title)
      if (top.children && top.children.length > 0) {
        const items = buildVisibleTree(top.children)
        if (items.length > 0) {
          groups.push({
            key,
            label: formatMenuTitle(top.meta.title),
            items
          })
          continue
        }
      }
      if (isNavigableLeaf(top)) {
        groups.push({
          key,
          label: '',
          items: [{ ...top, children: undefined }]
        })
      }
    }
    return groups
  })

  const expandedBranchKeys = ref<Set<string>>(new Set())

  const findBranchAncestors = (items: AppRouteRecord[], targetPath: string): string[] | null => {
    for (const item of items) {
      const nodeKey = item.path || String(item.name || item.meta?.title || '')
      if (item.children && item.children.length > 0) {
        const found = findBranchAncestors(item.children, targetPath)
        if (found) {
          return [nodeKey, ...found]
        }
      } else if (item.path === targetPath) {
        return []
      }
    }
    return null
  }

  const syncExpandedBranches = () => {
    const nextBranches = new Set(expandedBranchKeys.value)
    for (const g of flatNavGroups.value) {
      const ancestors = findBranchAncestors(g.items, routerPath.value)
      if (ancestors) {
        for (const key of ancestors) nextBranches.add(key)
      }
    }
    expandedBranchKeys.value = nextBranches
  }

  const toggleBranch = (key: string) => {
    const next = new Set(expandedBranchKeys.value)
    if (next.has(key)) {
      next.delete(key)
    } else {
      next.add(key)
    }
    expandedBranchKeys.value = next
  }

  const handleFlatNavClick = (item: AppRouteRecord): void => {
    handleMenuClose()
    handleMenuJump(item)
  }

  // 移动端屏幕判断（使用 computed 避免重复计算）
  const isMobileScreen = computed(() => width.value < MOBILE_BREAKPOINT)

  // 路由相关
  const firstLevelMenuPath = computed(() => route.matched[0]?.path)
  const routerPath = computed(() => String(route.meta.activePath || route.path))

  // 菜单数据
  const firstLevelMenus = computed(() => {
    return useMenuStore().menuList.filter((menu) => !menu.meta.isHide)
  })

  const menuList = computed(() => {
    const menuStore = useMenuStore()
    const allMenus = menuStore.menuList

    // 如果不是顶部左侧菜单或双列菜单，直接返回完整菜单列表
    if (!isTopLeftMenu.value && !isDualMenu.value) {
      return allMenus
    }

    // 处理 iframe 路径
    if (isIframe(route.path)) {
      return findIframeMenuList(route.path, allMenus)
    }

    // 处理一级菜单
    if (route.meta.isFirstLevel) {
      return []
    }

    // 返回当前顶级路径对应的子菜单
    const currentTopPath = `/${route.path.split('/')[1]}`
    const currentMenu = allMenus.find((menu) => menu.path === currentTopPath)
    return currentMenu?.children ?? []
  })

  watch(
    [() => flatNavGroups.value.map((g) => g.key).join('|'), routerPath],
    () => {
      syncExpandedBranches()
    },
    { immediate: true }
  )

  // 双列菜单收起时的滚动条样式（留出顶部品牌区与 ⌘K 按钮空间）
  const scrollbarStyle = computed(() => {
    const isCollapsed = isDualMenu.value && !menuOpen.value
    const hasCmdBar = menuOpen.value && !isDualMenu.value
    return {
      transform: isCollapsed ? 'translateY(-50px)' : 'translateY(0)',
      height: isCollapsed
        ? 'calc(100% + 50px)'
        : hasCmdBar
          ? 'calc(100% - 102px)'
          : 'calc(100% - 56px)',
      transition: 'transform 0.3s ease'
    }
  })

  /**
   * 延迟隐藏移动端模态框（使用 VueUse 的 useTimeoutFn）
   */
  const { start: delayHideMobileModal } = useTimeoutFn(
    () => {
      showMobileModal.value = false
    },
    ANIMATION_DELAY,
    { immediate: false }
  )

  /**
   * 查找 iframe 对应的二级菜单列表
   */
  const findIframeMenuList = (currentPath: string, menuList: any[]) => {
    // 递归查找包含当前路径的菜单项
    const hasPath = (items: any[]): boolean => {
      for (const item of items) {
        if (item.path === currentPath) {
          return true
        }
        if (item.children && hasPath(item.children)) {
          return true
        }
      }
      return false
    }

    // 遍历一级菜单查找匹配的子菜单
    for (const menu of menuList) {
      if (menu.children && hasPath(menu.children)) {
        return menu.children
      }
    }
    return []
  }

  const { homePath } = useCommon()

  /**
   * 导航到首页
   */
  const navigateToHome = (): void => {
    router.push(homePath.value)
  }

  /**
   * 切换菜单显示/隐藏
   */
  const toggleMenuVisibility = (): void => {
    settingStore.setMenuOpen(!menuOpen.value)

    // 移动端模态框控制逻辑
    if (isMobileScreen.value) {
      if (!menuOpen.value) {
        // 菜单即将打开，立即显示模态框
        showMobileModal.value = true
      } else {
        // 菜单即将关闭，延迟隐藏模态框确保动画完成
        delayHideMobileModal()
      }
    }
  }

  /**
   * 处理菜单关闭（来自子组件）
   */
  const handleMenuClose = (): void => {
    if (isMobileScreen.value) {
      settingStore.setMenuOpen(false)
      delayHideMobileModal()
    }
  }

  /**
   * 切换双列菜单模式
   */
  const toggleDualMenuMode = (): void => {
    settingStore.setDualMenuShowText(!dualMenuShowText.value)
  }

  /**
   * 监听窗口尺寸变化，自动处理移动端菜单
   */
  watch(width, (newWidth) => {
    if (newWidth < MOBILE_BREAKPOINT) {
      settingStore.setMenuOpen(false)
      if (!menuOpen.value) {
        showMobileModal.value = false
      }
    } else {
      showMobileModal.value = false
    }
  })

  /**
   * 监听菜单开关状态变化
   */
  watch(menuOpen, (isMenuOpen: boolean) => {
    if (!isMobileScreen.value) {
      // 大屏幕设备上，模态框始终隐藏
      showMobileModal.value = false
    } else {
      // 小屏幕设备上，根据菜单状态控制模态框
      if (isMenuOpen) {
        // 菜单打开时立即显示模态框
        showMobileModal.value = true
      } else {
        // 菜单关闭时延迟隐藏模态框，确保动画完成
        delayHideMobileModal()
      }
    }
  })
</script>

<style lang="scss" scoped>
  @use './style';
</style>

<style lang="scss">
  @use './theme';

  .layout-sidebar {
    // 扁平分组态保持与配置一致的侧栏宽度
    .menu-left-open {
      width: v-bind(menuopenwidth);
    }

    // 展开的宽度
    .el-menu:not(.el-menu--collapse) {
      width: v-bind(menuopenwidth);
    }

    // 折叠后宽度
    .el-menu--collapse {
      width: v-bind(menuclosewidth);
    }
  }
</style>
