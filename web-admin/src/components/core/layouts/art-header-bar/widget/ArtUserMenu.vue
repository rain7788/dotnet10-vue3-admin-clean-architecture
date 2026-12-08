<!-- 用户菜单 -->
<template>
  <ElPopover
    ref="userMenuPopover"
    placement="bottom-end"
    :width="236"
    :hide-after="0"
    :offset="10"
    trigger="hover"
    :show-arrow="false"
    popper-class="user-menu-popover"
    popper-style="padding: 6px 14px;"
  >
    <template #reference>
      <div
        class="flex-c gap-2 pl-1 pr-2.5 py-1 mr-4 c-p rounded-full border border-[var(--default-border)] bg-[var(--art-surface-subtle)] hover:border-theme/40 transition-colors max-sm:mr-3 max-sm:pr-1"
      >
        <img
          class="size-7 rounded-full object-cover shrink-0"
          src="@imgs/user/avatar.webp"
          alt="avatar"
        />
        <span class="text-xs font-medium text-g-800 max-w-24 truncate max-sm:hidden">
          {{ userInfo.realName || userInfo.username }}
        </span>
      </div>
    </template>
    <template #default>
      <div class="pt-2.5 pb-1">
        <div class="flex-c pb-2.5 px-0.5">
          <img
            class="w-9 h-9 mr-3 overflow-hidden rounded-full object-cover shrink-0"
            src="@imgs/user/avatar.webp"
            alt="avatar"
          />
          <div class="min-w-0 flex-1">
            <span class="block text-sm font-semibold text-g-900 truncate">
              {{ userInfo.realName || userInfo.username }}
            </span>
            <span class="art-mono block text-xs text-g-500 truncate mt-0.5">
              @{{ userInfo.username }}
            </span>
          </div>
        </div>
        <ul class="pt-3 mt-1 border-t border-[var(--art-card-border)]">
          <li class="btn-item" @click="openChangePassword()">
            <ArtSvgIcon icon="ri:lock-password-line" />
            <span>修改密码</span>
          </li>
          <div class="w-full h-px my-2 bg-[var(--art-card-border)]"></div>
          <div class="log-out c-p" @click="loginOut">
            {{ $t('topBar.user.logout') }}
          </div>
        </ul>
      </div>
    </template>
  </ElPopover>
  <ChangePasswordDialog v-model:visible="showChangePasswordDialog" />
</template>

<script setup lang="ts">
  import { useI18n } from 'vue-i18n'
  import { ElMessageBox } from 'element-plus'
  import { useUserStore } from '@/store/modules/user'
  import ChangePasswordDialog from './ChangePasswordDialog.vue'

  defineOptions({ name: 'ArtUserMenu' })

  const { t } = useI18n()
  const userStore = useUserStore()

  const { getUserInfo: userInfo } = storeToRefs(userStore)
  const userMenuPopover = ref()
  const showChangePasswordDialog = ref(false)

  /**
   * 打开修改密码弹窗
   */
  const openChangePassword = (): void => {
    closeUserMenu()
    setTimeout(() => {
      showChangePasswordDialog.value = true
    }, 180)
  }

  /**
   * 用户登出确认
   */
  const loginOut = (): void => {
    closeUserMenu()
    setTimeout(() => {
      ElMessageBox.confirm(t('common.logOutTips'), t('common.tips'), {
        confirmButtonText: t('common.confirm'),
        cancelButtonText: t('common.cancel'),
        customClass: 'login-out-dialog'
      })
        .then(() => {
          userStore.logOutAndRevoke()
        })
        .catch(() => {})
    }, 180)
  }

  /**
   * 关闭用户菜单弹出层
   */
  const closeUserMenu = (): void => {
    setTimeout(() => {
      userMenuPopover.value?.hide()
    }, 80)
  }
</script>

<style scoped>
  @reference '@styles/core/tailwind.css';

  @layer components {
    .btn-item {
      @apply flex items-center px-2.5 py-2 mb-1 select-none rounded-lg cursor-pointer text-g-700 transition-colors last:mb-0;

      span {
        @apply text-sm;
      }

      .art-svg-icon {
        @apply mr-2 text-base text-g-600;
      }

      &:hover {
        @apply text-g-900;

        background-color: var(--art-hover-color);
      }
    }
  }

  .log-out {
    @apply py-1.5 mt-2.5 text-xs font-medium text-center text-g-700 border border-[var(--default-border)] rounded-lg transition-all duration-200 hover:border-danger/40 hover:text-danger hover:bg-danger/5;
  }
</style>
