<script setup lang="ts">
import { computed } from 'vue'
import { useData } from 'vitepress'
import { homeContent, type LocaleKey } from '../data/homeContent'
import HomeHero from './HomeHero.vue'
import HomeBento from './HomeBento.vue'
import HomeArchitecture from './HomeArchitecture.vue'
import HomeEngineering from './HomeEngineering.vue'
import HomeTechAndStart from './HomeTechAndStart.vue'

const props = defineProps<{
  locale?: LocaleKey
}>()

const { lang } = useData()

const currentLocale = computed<LocaleKey>(() => {
  if (props.locale) return props.locale
  return lang.value?.toLowerCase().startsWith('zh') ? 'zh' : 'en'
})

const content = computed(() => homeContent[currentLocale.value])
</script>

<template>
  <div class="art-landing-page">
    <HomeHero :content="content.hero" />
    <HomeBento :content="content.bento" />
    <HomeArchitecture :content="content.architecture" />
    <HomeEngineering :content="content.engineering" />
    <HomeTechAndStart
      :tech-stack="content.techStack"
      :quick-start="content.quickStart"
      :copy-label="content.architecture.copyLabel"
      :copied-label="content.architecture.copiedLabel"
    />
  </div>
</template>
