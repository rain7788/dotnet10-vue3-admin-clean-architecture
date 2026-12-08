<script setup lang="ts">
import { ref } from 'vue'
import type { HomeLocaleContent } from '../data/homeContent'

defineProps<{
  techStack: HomeLocaleContent['techStack']
  quickStart: HomeLocaleContent['quickStart']
  copyLabel: string
  copiedLabel: string
}>()

const copiedIndex = ref<number | null>(null)
let timer: ReturnType<typeof setTimeout> | null = null

async function copyCommand(cmd: string, idx: number) {
  try {
    await navigator.clipboard.writeText(cmd)
    copiedIndex.value = idx
    if (timer) clearTimeout(timer)
    timer = setTimeout(() => {
      copiedIndex.value = null
    }, 2000)
  } catch {
    copiedIndex.value = null
  }
}
</script>

<template>
  <!-- Tech Stack Matrix -->
  <section class="art-tech-section">
    <div class="art-container">
      <div class="art-section-head">
        <span class="art-section-eyebrow">{{ techStack.eyebrow }}</span>
        <h2 class="art-section-title">{{ techStack.title }}</h2>
        <p class="art-section-subtitle">{{ techStack.subtitle }}</p>
      </div>

      <div class="tech-columns">
        <!-- Backend column -->
        <div class="tech-panel">
          <div class="tech-panel-head">
            <div class="tech-panel-icon tech-icon-blue">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                <rect x="3" y="4" width="18" height="6" rx="1.5" />
                <rect x="3" y="14" width="18" height="6" rx="1.5" />
                <circle cx="7" cy="7" r="1" fill="currentColor" />
                <circle cx="7" cy="17" r="1" fill="currentColor" />
              </svg>
            </div>
            <div>
              <h3 class="tech-panel-title">{{ techStack.backendTitle }}</h3>
              <p class="tech-panel-sub">{{ techStack.backendSub }}</p>
            </div>
          </div>

          <div class="tech-tile-grid">
            <div v-for="item in techStack.backend" :key="item.name" class="tech-tile">
              <div class="tech-tile-top">
                <span class="tech-name">{{ item.name }}</span>
                <span class="tech-ver">{{ item.version }}</span>
              </div>
              <span class="tech-role">{{ item.role }}</span>
            </div>
          </div>
        </div>

        <!-- Frontend column -->
        <div class="tech-panel">
          <div class="tech-panel-head">
            <div class="tech-panel-icon tech-icon-cyan">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                <rect x="3" y="4" width="18" height="16" rx="2" />
                <path d="M3 9H21" />
                <path d="M9 20V9" />
              </svg>
            </div>
            <div>
              <h3 class="tech-panel-title">{{ techStack.frontendTitle }}</h3>
              <p class="tech-panel-sub">{{ techStack.frontendSub }}</p>
            </div>
          </div>

          <div class="tech-tile-grid">
            <div v-for="item in techStack.frontend" :key="item.name" class="tech-tile">
              <div class="tech-tile-top">
                <span class="tech-name">{{ item.name }}</span>
                <span class="tech-ver tech-ver-cyan">{{ item.version }}</span>
              </div>
              <span class="tech-role">{{ item.role }}</span>
            </div>
          </div>
        </div>
      </div>
    </div>
  </section>

  <!-- Quick Start + Final CTA -->
  <section class="art-start-section">
    <div class="art-container">
      <div class="art-section-head">
        <span class="art-section-eyebrow">{{ quickStart.eyebrow }}</span>
        <h2 class="art-section-title">{{ quickStart.title }}</h2>
        <p class="art-section-subtitle">{{ quickStart.subtitle }}</p>
      </div>

      <div class="steps-grid">
        <div v-for="(step, idx) in quickStart.steps" :key="step.step" class="step-card">
          <div class="step-top">
            <span class="step-num">{{ step.step }}</span>
            <h3 class="step-title">{{ step.title }}</h3>
            <button
              type="button"
              class="step-copy"
              @click="copyCommand(step.command, idx)"
            >
              {{ copiedIndex === idx ? copiedLabel : copyLabel }}
            </button>
          </div>
          <pre class="step-pre"><code>{{ step.command }}</code></pre>
          <p class="step-note">{{ step.note }}</p>
        </div>
      </div>

      <!-- Final Flagship CTA Banner -->
      <div class="cta-banner">
        <div class="cta-glow" aria-hidden="true" />
        <div class="cta-content">
          <h2 class="cta-title">{{ quickStart.ctaTitle }}</h2>
          <p class="cta-subtitle">{{ quickStart.ctaSubtitle }}</p>

          <div class="cta-actions">
            <a :href="quickStart.primaryCta.link" class="cta-btn cta-btn-primary">
              <span>{{ quickStart.primaryCta.text }}</span>
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </a>
            <a
              :href="quickStart.secondaryCta.link"
              target="_blank"
              rel="noopener noreferrer"
              class="cta-btn cta-btn-secondary"
            >
              <span>{{ quickStart.secondaryCta.text }}</span>
            </a>
            <a
              :href="quickStart.swaggerCta.link"
              target="_blank"
              rel="noopener noreferrer"
              class="cta-btn cta-btn-ghost"
            >
              <span>{{ quickStart.swaggerCta.text }}</span>
            </a>
          </div>

          <p class="cta-hint">{{ quickStart.demoHint }}</p>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.art-tech-section {
  padding: 68px 0;
  border-top: 1px solid var(--art-border);
  background: var(--art-bg-subtle);
}

.art-start-section {
  padding: 68px 0 84px;
  border-top: 1px solid var(--art-border);
}

.art-container {
  max-width: 1220px;
  margin: 0 auto;
  padding: 0 24px;
}

.art-section-head {
  max-width: 680px;
  margin-bottom: 34px;
}

.art-section-eyebrow {
  display: inline-block;
  font-size: 12.5px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--vp-c-brand-1);
  margin-bottom: 10px;
}

.art-section-title {
  margin: 0;
  font-size: clamp(1.7rem, 3vw, 2.35rem);
  font-weight: 740;
  line-height: 1.2;
  letter-spacing: -0.025em;
  color: var(--art-text-1);
}

.art-section-subtitle {
  margin: 12px 0 0;
  font-size: 15.5px;
  line-height: 1.7;
  color: var(--art-text-2);
}

/* Tech Stack Matrix */
.tech-columns {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 20px;
}

.tech-panel {
  padding: 24px;
  border-radius: 18px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-solid);
  box-shadow: var(--art-shadow-sm);
}

.tech-panel-head {
  display: flex;
  align-items: center;
  gap: 14px;
  margin-bottom: 20px;
}

.tech-panel-icon {
  width: 42px;
  height: 42px;
  border-radius: 11px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.tech-panel-icon svg {
  width: 20px;
  height: 20px;
}

.tech-icon-blue {
  background: rgba(37, 99, 235, 0.1);
  color: #2563eb;
  border: 1px solid rgba(37, 99, 235, 0.2);
}

.dark .tech-icon-blue {
  background: rgba(59, 130, 246, 0.14);
  color: #60a5fa;
  border-color: rgba(59, 130, 246, 0.26);
}

.tech-icon-cyan {
  background: rgba(6, 182, 212, 0.1);
  color: #0891b2;
  border: 1px solid rgba(6, 182, 212, 0.2);
}

.dark .tech-icon-cyan {
  background: rgba(34, 211, 238, 0.14);
  color: #22d3ee;
  border-color: rgba(34, 211, 238, 0.26);
}

.tech-panel-title {
  margin: 0;
  font-size: 18px;
  font-weight: 700;
  color: var(--art-text-1);
}

.tech-panel-sub {
  margin: 2px 0 0;
  font-family: var(--vp-font-family-mono);
  font-size: 12.5px;
  color: var(--art-text-3);
}

.tech-tile-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px;
}

.tech-tile {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 13px 14px;
  border-radius: 11px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  transition: border-color 0.2s ease, transform 0.2s ease;
}

.tech-tile:hover {
  border-color: var(--art-accent-border);
  transform: translateY(-1px);
}

.tech-tile-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.tech-name {
  font-size: 14px;
  font-weight: 680;
  color: var(--art-text-1);
}

.tech-ver {
  font-family: var(--vp-font-family-mono);
  font-size: 11px;
  font-weight: 600;
  padding: 2px 7px;
  border-radius: 999px;
  background: rgba(37, 99, 235, 0.1);
  color: var(--vp-c-brand-1);
}

.tech-ver-cyan {
  background: rgba(6, 182, 212, 0.12);
  color: #0891b2;
}

.dark .tech-ver-cyan {
  background: rgba(34, 211, 238, 0.14);
  color: #67e8f9;
}

.tech-role {
  font-size: 12.5px;
  line-height: 1.45;
  color: var(--art-text-2);
}

/* Quick Start Steps */
.steps-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
}

.step-card {
  display: flex;
  flex-direction: column;
  padding: 20px;
  border-radius: 16px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-solid);
  box-shadow: var(--art-shadow-sm);
}

.step-top {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 14px;
}

.step-num {
  font-family: var(--vp-font-family-mono);
  font-size: 12px;
  font-weight: 700;
  padding: 3px 8px;
  border-radius: 7px;
  background: var(--art-accent-soft);
  color: var(--vp-c-brand-1);
  flex-shrink: 0;
}

.step-title {
  margin: 0;
  font-size: 15px;
  font-weight: 680;
  color: var(--art-text-1);
  flex: 1;
}

.step-copy {
  padding: 4px 9px;
  border-radius: 6px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  color: var(--art-text-2);
  font-size: 11.5px;
  font-weight: 550;
  cursor: pointer;
  flex-shrink: 0;
  transition: all 0.18s ease;
}

.step-copy:hover {
  color: var(--art-text-1);
  border-color: var(--art-border-strong);
}

.step-pre {
  margin: 0;
  padding: 13px 14px;
  border-radius: 10px;
  background: #0b0e15;
  border: 1px solid rgba(255, 255, 255, 0.08);
  overflow-x: auto;
  flex: 1;
}

.step-pre code {
  font-family: var(--vp-font-family-mono);
  font-size: 12px;
  line-height: 1.65;
  color: #cbd5e1;
  background: transparent;
  padding: 0;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.step-note {
  margin: 12px 0 0;
  font-size: 12.5px;
  color: var(--art-text-3);
}

/* Final CTA Banner */
.cta-banner {
  position: relative;
  margin-top: 52px;
  padding: 52px 32px;
  border-radius: 24px;
  overflow: hidden;
  border: 1px solid rgba(96, 165, 250, 0.24);
  background: linear-gradient(135deg, #0b1120 0%, #0f172a 55%, #0c1b2e 100%);
  text-align: center;
  box-shadow: 0 24px 60px rgba(15, 23, 42, 0.25);
}

.cta-glow {
  position: absolute;
  top: -120px;
  left: 50%;
  transform: translateX(-50%);
  width: 620px;
  height: 300px;
  background: radial-gradient(circle, rgba(59, 130, 246, 0.34) 0%, rgba(34, 211, 238, 0.14) 48%, transparent 72%);
  filter: blur(40px);
  pointer-events: none;
}

.cta-content {
  position: relative;
  z-index: 1;
  max-width: 680px;
  margin: 0 auto;
}

.cta-title {
  margin: 0;
  font-size: clamp(1.65rem, 3vw, 2.3rem);
  font-weight: 760;
  line-height: 1.22;
  letter-spacing: -0.025em;
  color: #f8fafc;
}

.cta-subtitle {
  margin: 14px 0 0;
  font-size: 15.5px;
  line-height: 1.68;
  color: #94a3b8;
}

.cta-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 12px;
  margin-top: 28px;
}

.cta-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
  height: 44px;
  padding: 0 22px;
  border-radius: 10px;
  font-size: 14.5px;
  font-weight: 600;
  text-decoration: none;
  transition: all 0.2s ease;
}

.cta-btn svg {
  width: 16px;
  height: 16px;
}

.cta-btn-primary {
  background: linear-gradient(180deg, #3b82f6 0%, #2563eb 100%);
  color: #ffffff;
  border: 1px solid rgba(255, 255, 255, 0.16);
  box-shadow: 0 8px 24px rgba(37, 99, 235, 0.45);
}

.cta-btn-primary:hover {
  transform: translateY(-1px);
  background: linear-gradient(180deg, #60a5fa 0%, #2563eb 100%);
}

.cta-btn-secondary {
  background: rgba(255, 255, 255, 0.1);
  color: #f8fafc;
  border: 1px solid rgba(255, 255, 255, 0.18);
}

.cta-btn-secondary:hover {
  background: rgba(255, 255, 255, 0.16);
  transform: translateY(-1px);
}

.cta-btn-ghost {
  background: transparent;
  color: #cbd5e1;
  border: 1px solid rgba(255, 255, 255, 0.12);
}

.cta-btn-ghost:hover {
  color: #ffffff;
  border-color: rgba(255, 255, 255, 0.28);
}

.cta-hint {
  margin: 20px 0 0;
  font-family: var(--vp-font-family-mono);
  font-size: 12.5px;
  color: #64748b;
}

@media (max-width: 980px) {
  .tech-columns,
  .steps-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .art-tech-section,
  .art-start-section {
    padding: 48px 0;
  }

  .tech-tile-grid {
    grid-template-columns: 1fr;
  }

  .cta-banner {
    padding: 36px 20px;
  }

  .cta-actions {
    flex-direction: column;
  }
}
</style>
