<!-- 顶部栏（Obsidian Precision · 46px 极简发丝线标题栏） -->
<template>
  <div
    class="art-titlebar-shell w-full backdrop-blur-md bg-[var(--art-glass-bg)] border-b border-[var(--art-card-border)]"
    :class="[tabStyle === 'tab-card' || tabStyle === 'tab-google' ? 'mb-1' : '']"
  >
    <div class="relative box-border flex-b h-[46px] leading-[46px] select-none px-8 max-sm:px-4">
      <div class="flex-c flex-1 min-w-0 leading-[46px]" style="display: flex">
        <!-- 系统信息  -->
        <div class="flex-c c-p" @click="toHome" v-if="isTopMenu">
          <ArtLogo class="pl-2" />
          <p v-if="width >= 1400" class="my-0 mx-2 ml-2 text-base font-semibold">
            {{ AppConfig.systemInfo.name }}
          </p>
        </div>

        <ArtLogo class="!hidden pl-3.5 overflow-hidden align-[-0.15em] fill-current" @click="toHome" />

        <!-- 菜单折叠按钮 -->
        <ArtIconButton
          v-if="isLeftMenu && shouldShowMenuButton"
          icon="ri:sidebar-fold-line"
          class="!size-7 !text-[15px] mr-2.5 -ml-1 text-g-500 hover:text-g-900"
          :title="menuOpen ? '收起侧边栏' : '展开侧边栏'"
          @click="visibleMenu"
        />

        <!-- 面包屑 -->
        <ArtBreadcrumb v-if="(shouldShowBreadcrumb && isLeftMenu) || (shouldShowBreadcrumb && isDualMenu)" />

        <!-- 顶部菜单 -->
        <ArtHorizontalMenu v-if="isTopMenu" :list="menuList" />

        <!-- 混合菜单-顶部 -->
        <ArtMixedMenu v-if="isTopLeftMenu" :list="menuList" />
      </div>

      <div class="flex-c gap-1.5">
        <!-- 服务健康脉冲胶囊 -->
        <div
          class="hidden lg:inline-flex items-center gap-1.5 h-6 px-2.5 mr-1 rounded-full text-[11.5px] font-medium"
          :class="
            healthState === 'degraded'
              ? 'bg-danger/12 text-danger'
              : 'bg-success/12 text-success'
          "
          :title="healthTooltip"
        >
          <span
            class="size-1.5 rounded-full"
            :class="healthState === 'degraded' ? 'bg-danger' : 'bg-success'"
          ></span>
          <span>{{ healthLabel }}</span>
        </div>

        <!-- Swagger API 文档快捷入口 -->
        <ArtIconButton
          icon="ri:code-s-slash-line"
          class="!size-7.5 !text-[16px] max-md:!hidden"
          title="Swagger API 文档"
          @click="openSwaggerDocs"
        />

        <!-- 搜索（顶部/折叠菜单时在顶栏保留 ⌘K 入口；左侧展开时已内置在侧栏） -->
        <div
          v-if="shouldShowGlobalSearch && (!isLeftMenu || !menuOpen)"
          class="flex-cb w-40 h-7.5 px-2.5 c-p bg-[var(--art-surface-subtle)] border border-[var(--default-border)] hover:border-theme/45 rounded-lg transition-colors duration-200 max-md:!hidden"
          @click="openSearchDialog"
        >
          <div class="flex-c">
            <ArtSvgIcon icon="ri:search-line" class="text-xs text-g-500" />
            <span class="ml-1.5 text-xs font-normal text-g-500">{{
              $t('topBar.search.title')
            }}</span>
          </div>
          <div
            class="flex-c h-4.5 px-1.5 text-g-500/90 bg-box border border-[var(--default-border)] rounded"
          >
            <ArtSvgIcon v-if="isWindows" icon="ri:keyboard-box-line" class="text-[11px]" />
            <ArtSvgIcon v-else icon="ri:command-fill" class="text-[10px]" />
            <span class="art-mono ml-0.5 text-[10px]">K</span>
          </div>
        </div>

        <!-- 通知按钮 -->
        <ArtIconButton
          v-if="shouldShowNotification"
          icon="ri:notification-2-line"
          class="notice-button relative !size-7 !text-[15px]"
          @click="visibleNotice"
        >
          <div class="absolute top-1.5 right-1.5 size-1.5 !bg-danger rounded-full"></div>
        </ArtIconButton>

        <!-- 聊天按钮 -->
        <ArtIconButton
          v-if="shouldShowChat"
          icon="ri:message-3-line"
          class="chat-button relative !size-7 !text-[15px]"
          @click="openChat"
        >
          <div class="breathing-dot absolute top-1.5 right-1.5 size-1.5 !bg-success rounded-full"></div>
        </ArtIconButton>

        <!-- 主题切换按钮 -->
        <ArtIconButton
          v-if="shouldShowThemeToggle"
          class="!size-7 !text-[15px]"
          :title="isDark ? '切换亮色模式' : '切换暗色模式'"
          @click="themeAnimation"
          :icon="isDark ? 'ri:sun-line' : 'ri:moon-line'"
        />

        <!-- 设置按钮 -->
        <div v-if="shouldShowSettings">
          <ElPopover :visible="showSettingGuide" placement="bottom-start" :width="190" :offset="0">
            <template #reference>
              <div class="flex-cc">
                <ArtIconButton
                  icon="ri:settings-3-line"
                  class="setting-btn !size-7 !text-[15px]"
                  title="界面设置"
                  @click="openSetting"
                />
              </div>
            </template>
            <template #default>
              <p>{{ $t('topBar.guide.title')
              }}<span :style="{ color: systemThemeColor }"> {{ $t('topBar.guide.theme') }} </span>、 <span
                  :style="{ color: systemThemeColor }"> {{ $t('topBar.guide.menu') }} </span>{{
                    $t('topBar.guide.description') }}
              </p>
            </template>
          </ElPopover>
        </div>

        <!-- 用户菜单（仅在侧栏收起、顶部菜单或移动端显示；左侧栏展开时已内置在侧栏底部） -->
        <ArtUserMenu v-if="showTopbarUserMenu" />
      </div>
    </div>

    <!-- 标签页 -->
    <ArtWorkTab />

    <!-- 通知 -->
    <ArtNotification v-model:value="showNotice" ref="notice" />
  </div>
</template>

<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { useWindowSize } from '@vueuse/core'
import { MenuTypeEnum } from '@/enums/appEnum'
import { useSettingStore } from '@/store/modules/setting'
import { useUserStore } from '@/store/modules/user'
import { useMenuStore } from '@/store/modules/menu'
import AppConfig from '@/config'
import { mittBus } from '@/utils/sys'
import { themeAnimation } from '@/utils/ui/animation'
import { useCommon } from '@/hooks/core/useCommon'
import { useHeaderBar } from '@/hooks/core/useHeaderBar'
import { WEB_LINKS } from '@/utils/constants'
import request from '@/utils/http'
import ArtUserMenu from './widget/ArtUserMenu.vue'

defineOptions({ name: 'ArtHeaderBar' })

// 检测操作系统类型
const isWindows = navigator.userAgent.includes('Windows')

const router = useRouter()
const { locale } = useI18n()
const { width } = useWindowSize()

const settingStore = useSettingStore()
const userStore = useUserStore()
const menuStore = useMenuStore()

// 顶部栏功能配置
const {
  shouldShowMenuButton,
  shouldShowBreadcrumb,
  shouldShowGlobalSearch,
  shouldShowNotification,
  shouldShowChat,
  shouldShowSettings,
  shouldShowThemeToggle
} = useHeaderBar()

const { menuOpen, systemThemeColor, showSettingGuide, menuType, isDark, tabStyle } =
  storeToRefs(settingStore)

const { language } = storeToRefs(userStore)
const { menuList } = storeToRefs(menuStore)

const showNotice = ref(false)
const notice = ref(null)
const healthState = ref<'healthy' | 'degraded'>('healthy')
const healthLabel = ref('API · Redis · MySQL 正常')
const healthTooltip = ref('后端健康状态检测中')

const checkBackendHealth = async () => {
  try {
    const res = await request.get<{ status?: string; checks?: Record<string, { status: string }> }>({
      url: '/common/health/ready',
      showErrorMessage: false
    })
    const isHealthy = String(res?.status || '').toLowerCase() === 'healthy'
    healthState.value = isHealthy ? 'healthy' : 'degraded'
    healthLabel.value = isHealthy ? 'API · Redis · MySQL 正常' : '部分依赖异常'
    healthTooltip.value = isHealthy ? '所有基础设施节点就绪' : '请检查 MySQL / Redis 连接状态'
  } catch {
    healthState.value = 'degraded'
    healthLabel.value = '服务探测异常'
    healthTooltip.value = '无法连接 /common/health/ready'
  }
}

const openSwaggerDocs = () => {
  window.open(WEB_LINKS.SWAGGER, '_blank', 'noopener,noreferrer')
}

// 菜单类型判断
const isLeftMenu = computed(() => menuType.value === MenuTypeEnum.LEFT)
const isDualMenu = computed(() => menuType.value === MenuTypeEnum.DUAL_MENU)
const isTopMenu = computed(() => menuType.value === MenuTypeEnum.TOP)
const isTopLeftMenu = computed(() => menuType.value === MenuTypeEnum.TOP_LEFT)
const showTopbarUserMenu = computed(
  () => !isLeftMenu.value || !menuOpen.value || width.value < 800
)

onMounted(() => {
  initLanguage()
  // Demo 站点默认不展示“设置引导”提示
  settingStore.hideSettingGuide()
  document.addEventListener('click', bodyCloseNotice)
  void checkBackendHealth()
})

onUnmounted(() => {
  document.removeEventListener('click', bodyCloseNotice)
})

/**
 * 切换菜单显示/隐藏状态
 */
const visibleMenu = (): void => {
  settingStore.setMenuOpen(!menuOpen.value)
}

const { homePath } = useCommon()

/**
 * 跳转到首页
 */
const toHome = (): void => {
  router.push(homePath.value)
}

/**
 * 初始化语言设置
 */
const initLanguage = (): void => {
  locale.value = language.value
}

/**
 * 打开设置面板
 */
const openSetting = (): void => {
  mittBus.emit('openSetting')

  // 隐藏设置引导提示
  if (showSettingGuide.value) {
    settingStore.hideSettingGuide()
  }
}

/**
 * 打开全局搜索对话框
 */
const openSearchDialog = (): void => {
  mittBus.emit('openSearchDialog')
}

/**
 * 点击页面其他区域关闭通知面板
 * @param {Event} e - 点击事件对象
 */
const bodyCloseNotice = (e: any): void => {
  if (!showNotice.value) return

  const target = e.target as HTMLElement

  // 检查是否点击了通知按钮或通知面板内部
  const isNoticeButton = target.closest('.notice-button')
  const isNoticePanel = target.closest('.art-notification-panel')

  if (!isNoticeButton && !isNoticePanel) {
    showNotice.value = false
  }
}

/**
 * 切换通知面板显示状态
 */
const visibleNotice = (): void => {
  showNotice.value = !showNotice.value
}

/**
 * 打开聊天窗口
 */
const openChat = (): void => {
  mittBus.emit('openChat')
}
</script>

<style lang="scss" scoped>
/* Custom animations */
@keyframes rotate180 {
  0% {
    transform: rotate(0);
  }

  100% {
    transform: rotate(180deg);
  }
}

@keyframes shake {
  0% {
    transform: rotate(0);
  }

  25% {
    transform: rotate(-5deg);
  }

  50% {
    transform: rotate(5deg);
  }

  75% {
    transform: rotate(-5deg);
  }

  100% {
    transform: rotate(0);
  }
}

@keyframes expand {
  0% {
    transform: scale(1);
  }

  50% {
    transform: scale(1.1);
  }

  100% {
    transform: scale(1);
  }
}

@keyframes shrink {
  0% {
    transform: scale(1);
  }

  50% {
    transform: scale(0.9);
  }

  100% {
    transform: scale(1);
  }
}

@keyframes moveUp {
  0% {
    transform: translateY(0);
  }

  50% {
    transform: translateY(-3px);
  }

  100% {
    transform: translateY(0);
  }
}

@keyframes breathing {
  0% {
    opacity: 0.4;
    transform: scale(0.9);
  }

  50% {
    opacity: 1;
    transform: scale(1.1);
  }

  100% {
    opacity: 0.4;
    transform: scale(0.9);
  }
}

/* Hover animation classes */
.refresh-btn:hover :deep(.art-svg-icon) {
  animation: rotate180 0.5s;
}

.language-btn:hover :deep(.art-svg-icon) {
  animation: moveUp 0.4s;
}

.setting-btn:hover :deep(.art-svg-icon) {
  animation: rotate180 0.5s;
}

.full-screen-btn:hover :deep(.art-svg-icon) {
  animation: expand 0.6s forwards;
}

.exit-full-screen-btn:hover :deep(.art-svg-icon) {
  animation: shrink 0.6s forwards;
}

.notice-button:hover :deep(.art-svg-icon) {
  animation: shake 0.5s ease-in-out;
}

.chat-button:hover :deep(.art-svg-icon) {
  animation: shake 0.5s ease-in-out;
}

/* Breathing animation for chat dot */
.breathing-dot {
  animation: breathing 1.5s ease-in-out infinite;
}

/* iPad breakpoint adjustments */
@media screen and (width <=768px) {
  .logo2 {
    display: block !important;
  }
}

@media screen and (width <=640px) {
  .btn-box {
    width: 40px;
  }
}
</style>
