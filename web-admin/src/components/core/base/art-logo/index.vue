<!-- 系统logo -->
<template>
  <div class="flex-cc shrink-0">
    <svg
      :style="logoStyle"
      viewBox="0 0 64 64"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      class="art-brand-logo block"
      aria-label="Art Admin Logo"
    >
      <defs>
        <linearGradient
          :id="`${uid}-bg`"
          x1="6"
          y1="4"
          x2="58"
          y2="60"
          gradientUnits="userSpaceOnUse"
        >
          <stop offset="0%" stop-color="#1E3A8A" />
          <stop offset="48%" stop-color="#2563EB" />
          <stop offset="100%" stop-color="#06B6D4" />
        </linearGradient>
        <linearGradient
          :id="`${uid}-left`"
          x1="32"
          y1="12"
          x2="16"
          y2="50"
          gradientUnits="userSpaceOnUse"
        >
          <stop offset="0%" stop-color="#FFFFFF" />
          <stop offset="100%" stop-color="#BAE6FD" />
        </linearGradient>
        <linearGradient
          :id="`${uid}-right`"
          x1="32"
          y1="12"
          x2="48"
          y2="50"
          gradientUnits="userSpaceOnUse"
        >
          <stop offset="0%" stop-color="#E0F2FE" />
          <stop offset="100%" stop-color="#38BDF8" />
        </linearGradient>
        <linearGradient
          :id="`${uid}-bar`"
          x1="21"
          y1="38"
          x2="43"
          y2="38"
          gradientUnits="userSpaceOnUse"
        >
          <stop offset="0%" stop-color="#67E8F9" />
          <stop offset="50%" stop-color="#FFFFFF" />
          <stop offset="100%" stop-color="#67E8F9" />
        </linearGradient>
      </defs>
      <rect x="2" y="2" width="60" height="60" rx="16" :fill="`url(#${uid}-bg)`" />
      <rect
        x="2.75"
        y="2.75"
        width="58.5"
        height="58.5"
        rx="15.25"
        stroke="white"
        stroke-opacity="0.22"
        stroke-width="1.5"
      />
      <path d="M32 13L15.5 49H23.2L32 28.8L35.4 21.2L32 13Z" :fill="`url(#${uid}-left)`" />
      <path d="M32 13L48.5 49H40.8L32 28.8L32 13Z" :fill="`url(#${uid}-right)`" />
      <path d="M24.2 38.5L32 34.8L39.8 38.5L32 42.2L24.2 38.5Z" :fill="`url(#${uid}-bar)`" />
    </svg>
  </div>
</template>

<script setup lang="ts">
  defineOptions({ name: 'ArtLogo' })

  interface Props {
    /** logo 大小 */
    size?: number | string
  }

  const props = withDefaults(defineProps<Props>(), {
    size: 36
  })

  const uid = useId()

  const logoStyle = computed(() => ({
    width: `${props.size}px`,
    height: `${props.size}px`
  }))
</script>
