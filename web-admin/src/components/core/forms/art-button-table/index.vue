<!-- 表格行内操作图标按钮（macOS 幽灵轻图标风格：常态干净无色块，hover 显语义色） -->
<template>
  <button
    type="button"
    :class="[
      'inline-flex items-center justify-center size-7 mr-1 last:mr-0 text-[15px] c-p rounded-lg align-middle bg-transparent border-0 outline-none focus:outline-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-theme/30 transition-all duration-150 active:scale-95',
      buttonClass
    ]"
    :style="{ backgroundColor: buttonBgColor, color: iconColor }"
    @click="handleClick"
  >
    <ArtSvgIcon :icon="iconContent" />
  </button>
</template>

<script setup lang="ts">
  defineOptions({ name: 'ArtButtonTable' })

  interface Props {
    /** 按钮类型 */
    type?: 'add' | 'edit' | 'delete' | 'more' | 'view'
    /** 按钮图标 */
    icon?: string
    /** 按钮样式类 */
    iconClass?: string
    /** icon 颜色 */
    iconColor?: string
    /** 按钮背景色 */
    buttonBgColor?: string
  }

  const props = withDefaults(defineProps<Props>(), {})

  const emit = defineEmits<{
    (e: 'click'): void
  }>()

  // 常态克制中性灰，hover 时平滑呈现柔和语义底色与文字色
  const defaultButtons = {
    add: {
      icon: 'ri:add-line',
      class: 'text-g-600 hover:text-theme hover:bg-theme/10'
    },
    edit: {
      icon: 'ri:edit-line',
      class: 'text-g-600 hover:text-theme hover:bg-theme/10'
    },
    delete: {
      icon: 'ri:delete-bin-line',
      class: 'text-g-600 hover:text-danger hover:bg-danger/10'
    },
    view: {
      icon: 'ri:eye-line',
      class: 'text-g-600 hover:text-theme hover:bg-theme/10'
    },
    more: {
      icon: 'ri:more-2-fill',
      class: 'text-g-600 hover:text-g-900 hover:bg-hover-color'
    }
  } as const

  const iconContent = computed(() => {
    return props.icon || (props.type ? defaultButtons[props.type]?.icon : '') || ''
  })

  const buttonClass = computed(() => {
    return props.iconClass || (props.type ? defaultButtons[props.type]?.class : '') || ''
  })

  const handleClick = (event: MouseEvent) => {
    // 鼠标点击触发弹窗后主动失焦，避免弹窗关闭归还焦点时残留聚焦高亮框
    if (event.detail > 0) {
      ;(event.currentTarget as HTMLButtonElement | null)?.blur()
    }
    emit('click')
  }
</script>
