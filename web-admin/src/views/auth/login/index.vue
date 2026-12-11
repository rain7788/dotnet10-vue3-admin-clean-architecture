<!-- 登录页面（C1 · macOS App 居中欢迎窗） -->
<template>
  <div class="login-app-page relative flex-cc w-full min-h-screen overflow-hidden px-4 py-10">
    <!-- 柔和空气感背景光晕 -->
    <div class="login-ambient-glow" aria-hidden="true"></div>

    <!-- 顶栏工具（主题色 / 语言 / 明暗切换） -->
    <AuthTopBar hide-mobile-logo />

    <!-- 居中 App 欢迎卡片 -->
    <div class="login-app-card relative z-[2] w-full max-w-[420px]">
      <!-- 品牌标识与欢迎标题 -->
      <div class="text-center mb-7">
        <div class="flex-cc mb-4">
          <ArtLogo :size="52" />
        </div>
        <h1 class="text-[22px] font-semibold tracking-tight text-g-900">
          {{ $t('login.title') }}
        </h1>
        <p class="mt-1.5 text-sm text-g-600">
          {{ $t('login.subTitle') }}
        </p>
      </div>

      <!-- 登录表单 -->
      <ElForm
        ref="formRef"
        :model="formData"
        :rules="rules"
        :key="formKey"
        @keyup.enter="handleSubmit"
      >
        <ElFormItem prop="username">
          <ElInput
            class="login-input"
            :placeholder="$t('login.placeholder.username')"
            v-model.trim="formData.username"
          >
            <template #prefix>
              <ArtSvgIcon icon="ri:user-3-line" class="text-g-500 text-base" />
            </template>
          </ElInput>
        </ElFormItem>

        <ElFormItem prop="password">
          <ElInput
            class="login-input"
            :placeholder="$t('login.placeholder.password')"
            v-model.trim="formData.password"
            type="password"
            autocomplete="off"
            show-password
          >
            <template #prefix>
              <ArtSvgIcon icon="ri:lock-2-line" class="text-g-500 text-base" />
            </template>
          </ElInput>
        </ElFormItem>

        <!-- 拖拽人机验证 -->
        <div class="relative pb-5 mt-5">
          <div
            class="login-verify-box relative z-[2] overflow-hidden select-none rounded-[10px] border transition-colors duration-200"
            :class="{ '!border-[#f43f5e]': !isPassing && isClickPass }"
          >
            <ArtDragVerify
              ref="dragVerify"
              v-model:value="isPassing"
              :height="42"
              radius="10px"
              :text="$t('login.sliderText')"
              textColor="var(--art-gray-700)"
              :successText="$t('login.sliderSuccessText')"
              progressBarBg="var(--main-color)"
              :background="isDark ? '#121217' : '#F4F4F5'"
              handlerBg="var(--art-surface-elev)"
            />
          </div>
          <p
            class="absolute top-0 z-[1] px-px mt-2 text-xs text-[#f43f5e] transition-transform duration-300"
            :class="{ 'translate-y-10': !isPassing && isClickPass }"
          >
            {{ $t('login.placeholder.slider') }}
          </p>
        </div>

        <div class="mt-4">
          <ElButton
            class="w-full login-submit-btn"
            type="primary"
            @click="handleSubmit"
            :loading="loading"
            v-ripple
          >
            {{ $t('login.btnText') }}
          </ElButton>
        </div>
      </ElForm>

      <!-- 极简底部注脚 -->
      <div class="mt-7 pt-4 border-t border-[var(--art-card-border)] text-center">
        <span class="art-mono text-xs text-g-500">
          {{ AppConfig.systemInfo.name }} · .NET 10 · Vue 3.5
        </span>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
  import AppConfig from '@/config'
  import { useUserStore } from '@/store/modules/user'
  import { useI18n } from 'vue-i18n'
  import { HttpError } from '@/utils/http/error'
  import { fetchLogin } from '@/api/auth'
  import { getDemoAccount } from '@/utils/appConfig'
  import { ElNotification, type FormInstance, type FormRules } from 'element-plus'
  import { useSettingStore } from '@/store/modules/setting'
  import { RoutesAlias } from '@/router/routesAlias'
  import ArtDragVerify from '@/components/core/forms/art-drag-verify/index.vue'

  defineOptions({ name: 'Login' })

  const settingStore = useSettingStore()
  const { isDark } = storeToRefs(settingStore)
  const { t, locale } = useI18n()
  const formKey = ref(0)

  // 监听语言切换，重置表单校验
  watch(locale, () => {
    formKey.value++
  })

  const dragVerify = ref()
  const userStore = useUserStore()
  const router = useRouter()
  const route = useRoute()
  const isPassing = ref(false)
  const isClickPass = ref(false)
  const formRef = ref<FormInstance>()

  const formData = reactive({
    username: '',
    password: ''
  })

  const rules = computed<FormRules>(() => ({
    username: [{ required: true, message: t('login.placeholder.username'), trigger: 'blur' }],
    password: [{ required: true, message: t('login.placeholder.password'), trigger: 'blur' }]
  }))

  const loading = ref(false)

  onMounted(() => {
    // 本地开发或演示站点配置了演示账号时预填，正式环境保持为空
    const demoAccount = getDemoAccount()
    if (demoAccount) {
      formData.username = demoAccount.username
      formData.password = demoAccount.password
    }
  })

  // 登录提交
  const handleSubmit = async () => {
    if (!formRef.value) return

    try {
      const valid = await formRef.value.validate()
      if (!valid) return

      if (!isPassing.value) {
        isClickPass.value = true
        return
      }

      loading.value = true

      const { username, password } = formData
      const {
        token,
        refreshToken,
        username: respUsername,
        realName
      } = await fetchLogin({
        username,
        password
      })

      if (!token) {
        throw new Error('Login failed - no token received')
      }

      userStore.setToken(token, refreshToken)
      userStore.setLoginStatus(true)

      const displayName = realName || respUsername || username
      showLoginSuccessNotice(displayName)

      const rawRedirect = route.query.redirect as string | undefined
      const redirect =
        rawRedirect && !rawRedirect.startsWith(RoutesAlias.Login) ? rawRedirect : '/'
      router.push(redirect)
    } catch (error) {
      if (!(error instanceof HttpError)) {
        console.error('[Login] Unexpected error:', error)
      }
    } finally {
      loading.value = false
      resetDragVerify()
    }
  }

  const resetDragVerify = () => {
    isClickPass.value = false
    dragVerify.value?.reset()
  }

  const showLoginSuccessNotice = (displayName?: string) => {
    setTimeout(() => {
      ElNotification({
        title: t('login.success.title'),
        type: 'success',
        duration: 2500,
        zIndex: 10000,
        message: displayName
          ? `${t('login.success.message')}, ${displayName}!`
          : `${t('login.success.message')}!`
      })
    }, 600)
  }
</script>

<style scoped>
  @import './style.css';
</style>

<style lang="scss" scoped>
  .login-app-page {
    background-color: var(--art-shell-bg);
  }

  .login-ambient-glow {
    position: absolute;
    top: -150px;
    left: 50%;
    width: 680px;
    height: 320px;
    pointer-events: none;
    background: radial-gradient(
      circle,
      rgba(99, 102, 241, 0.16) 0%,
      rgba(79, 70, 229, 0.06) 52%,
      transparent 75%
    );
    filter: blur(48px);
    transform: translateX(-50%);
  }

  .login-app-card {
    padding: 36px 34px 28px;
    background-color: var(--art-surface-elev);
    border: 1px solid var(--default-border-dashed);
    border-radius: 14px;
    box-shadow: var(--art-popover-shadow);
    animation: loginCardIn 0.24s cubic-bezier(0.22, 1, 0.36, 1) forwards;

    @media (width <= 480px) {
      padding: 28px 22px 24px;
    }
  }

  .login-verify-box {
    border-color: var(--default-border);

    :deep(.drag_verify) {
      border: none !important;
      border-radius: 9px !important;
    }

    :deep(.dv_handler) {
      border-right: 1px solid var(--art-card-border);
    }
  }

  .login-input {
    :deep(.el-input__wrapper) {
      height: 42px;
      padding: 0 14px;
      background-color: var(--art-surface-subtle);
      border-radius: 10px;
      box-shadow: 0 0 0 1px var(--default-border) inset;
      transition:
        box-shadow 0.18s ease,
        background-color 0.18s ease;

      &.is-focus {
        background-color: var(--default-box-color);
        box-shadow:
          0 0 0 1.5px var(--el-color-primary) inset,
          0 0 0 4px color-mix(in srgb, var(--el-color-primary) 12%, transparent);
      }
    }
  }

  .login-submit-btn {
    height: 42px !important;
    font-weight: 500;
    border-radius: 10px !important;
  }

  @keyframes loginCardIn {
    from {
      opacity: 0;
      transform: translateY(8px) scale(0.985);
    }

    to {
      opacity: 1;
      transform: translateY(0) scale(1);
    }
  }
</style>
