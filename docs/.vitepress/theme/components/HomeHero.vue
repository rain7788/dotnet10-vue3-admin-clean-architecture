<script setup lang="ts">
import { ref } from 'vue'
import type { HomeLocaleContent } from '../data/homeContent'

const props = defineProps<{
  content: HomeLocaleContent['hero']
}>()

const copied = ref(false)
let timer: ReturnType<typeof setTimeout> | null = null

async function copyClone() {
  try {
    await navigator.clipboard.writeText(props.content.cloneCmd)
    copied.value = true
    if (timer) clearTimeout(timer)
    timer = setTimeout(() => {
      copied.value = false
    }, 2000)
  } catch {
    copied.value = false
  }
}
</script>

<template>
  <section class="art-hero">
    <div class="art-hero-grid" aria-hidden="true" />
    <div class="art-hero-glow" aria-hidden="true" />

    <div class="art-container art-hero-inner">
      <div class="art-hero-copy">
        <a :href="content.badgeLink" class="art-eyebrow-pill">
          <span class="art-pulse-dot" />
          <span>{{ content.badge }}</span>
          <svg class="art-pill-arrow" viewBox="0 0 16 16" fill="none">
            <path d="M6 3.5L10.5 8L6 12.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
          </svg>
        </a>

        <h1 class="art-hero-title">
          <span class="art-title-line">{{ content.titlePrefix }}</span>
          <span class="art-title-highlight">{{ content.titleHighlight }}</span>
        </h1>

        <p class="art-hero-subtitle">
          {{ content.subtitle }}
        </p>

        <div class="art-hero-actions">
          <a :href="content.primaryCta.link" class="art-btn art-btn-primary">
            <span>{{ content.primaryCta.text }}</span>
            <svg class="art-btn-icon" viewBox="0 0 16 16" fill="none">
              <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
          </a>

          <a
            :href="content.secondaryCta.link"
            target="_blank"
            rel="noopener noreferrer"
            class="art-btn art-btn-secondary"
          >
            <span>{{ content.secondaryCta.text }}</span>
            <svg class="art-btn-icon art-btn-icon-sm" viewBox="0 0 16 16" fill="none">
              <path d="M5.5 10.5L11 5M11 5H6.5M11 5V9.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
          </a>

          <a
            :href="content.githubCta.link"
            target="_blank"
            rel="noopener noreferrer"
            class="art-btn art-btn-ghost"
          >
            <svg class="art-gh-icon" viewBox="0 0 24 24" fill="currentColor">
              <path d="M12 2C6.477 2 2 6.484 2 12.017c0 4.425 2.865 8.18 6.839 9.504.5.092.682-.217.682-.483 0-.237-.008-.868-.013-1.703-2.782.605-3.369-1.343-3.369-1.343-.454-1.158-1.11-1.466-1.11-1.466-.908-.62.069-.608.069-.608 1.003.07 1.53 1.032 1.53 1.032.892 1.53 2.341 1.088 2.91.832.092-.647.35-1.088.636-1.338-2.22-.253-4.555-1.113-4.555-4.951 0-1.093.39-1.988 1.029-2.688-.103-.253-.446-1.272.098-2.65 0 0 .84-.27 2.75 1.026A9.564 9.564 0 0112 6.844c.85.004 1.705.115 2.504.337 1.909-1.296 2.747-1.027 2.747-1.027.546 1.379.202 2.398.1 2.651.64.7 1.028 1.595 1.028 2.688 0 3.848-2.339 4.695-4.566 4.943.359.309.678.92.678 1.855 0 1.338-.012 2.419-.012 2.747 0 .268.18.58.688.482A10.019 10.019 0 0022 12.017C22 6.484 17.522 2 12 2z" />
            </svg>
            <span>{{ content.githubCta.text }}</span>
          </a>
        </div>

        <div class="art-clone-bar">
          <span class="art-clone-prompt">$</span>
          <code class="art-clone-code">{{ content.cloneCmd }}</code>
          <button type="button" class="art-clone-btn" @click="copyClone" :aria-label="content.copyText">
            <svg v-if="!copied" viewBox="0 0 16 16" fill="none">
              <rect x="5.5" y="5.5" width="8" height="8" rx="1.5" stroke="currentColor" stroke-width="1.4" />
              <path d="M10.5 5.5V3.5C10.5 2.95 10.05 2.5 9.5 2.5H3.5C2.95 2.5 2.5 2.95 2.5 3.5V9.5C2.5 10.05 2.95 10.5 3.5 10.5H5.5" stroke="currentColor" stroke-width="1.4" />
            </svg>
            <svg v-else viewBox="0 0 16 16" fill="none">
              <path d="M3.5 8.5L6.5 11.5L12.5 4.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
            <span>{{ copied ? content.copiedText : content.copyText }}</span>
          </button>
        </div>
      </div>

      <div class="art-hero-visual">
        <div class="art-visual-frame">
          <img
            src="/images/hero-architecture-dark.webp"
            :alt="content.visualAlt"
            class="art-hero-img art-img-dark"
            width="1600"
            height="1195"
            fetchpriority="high"
          />
          <img
            src="/images/hero-architecture-light.webp"
            :alt="content.visualAlt"
            class="art-hero-img art-img-light"
            width="1600"
            height="1195"
            fetchpriority="high"
          />

          <div class="art-visual-caption">
            <div class="art-layer-dots" aria-hidden="true">
              <span class="dot dot-1" />
              <span class="dot dot-2" />
              <span class="dot dot-3" />
              <span class="dot dot-4" />
            </div>
            <span>{{ content.visualCaption }}</span>
          </div>
        </div>
      </div>
    </div>

    <div class="art-container">
      <div class="art-spec-strip">
        <div v-for="spec in content.specs" :key="spec.label" class="art-spec-item">
          <span class="art-spec-label">{{ spec.label }}</span>
          <span class="art-spec-value">{{ spec.value }}</span>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.art-hero {
  position: relative;
  padding: 52px 0 44px;
  overflow: hidden;
}

.art-hero-grid {
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(to right, var(--art-grid-line) 1px, transparent 1px),
    linear-gradient(to bottom, var(--art-grid-line) 1px, transparent 1px);
  background-size: 48px 48px;
  mask-image: radial-gradient(ellipse 80% 70% at 50% 25%, #000 35%, transparent 100%);
  -webkit-mask-image: radial-gradient(ellipse 80% 70% at 50% 25%, #000 35%, transparent 100%);
  pointer-events: none;
}

.art-hero-glow {
  position: absolute;
  top: -180px;
  right: 8%;
  width: 680px;
  height: 540px;
  background: radial-gradient(circle, rgba(37, 99, 235, 0.16) 0%, rgba(6, 182, 212, 0.08) 45%, transparent 72%);
  filter: blur(48px);
  pointer-events: none;
}

.dark .art-hero-glow {
  background: radial-gradient(circle, rgba(59, 130, 246, 0.22) 0%, rgba(34, 211, 238, 0.11) 45%, transparent 72%);
}

.art-container {
  position: relative;
  z-index: 1;
  max-width: 1220px;
  margin: 0 auto;
  padding: 0 24px;
}

.art-hero-inner {
  display: grid;
  grid-template-columns: minmax(0, 1.08fr) minmax(0, 0.92fr);
  gap: 48px;
  align-items: center;
}

.art-eyebrow-pill {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 6px 14px 6px 11px;
  border-radius: 999px;
  border: 1px solid var(--art-accent-border);
  background: var(--art-accent-soft);
  color: var(--vp-c-brand-1);
  font-size: 13px;
  font-weight: 550;
  letter-spacing: -0.005em;
  text-decoration: none;
  transition: border-color 0.2s ease, transform 0.2s ease, background 0.2s ease;
}

.art-eyebrow-pill:hover {
  transform: translateY(-1px);
  border-color: var(--vp-c-brand-1);
}

.art-pulse-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #10b981;
  box-shadow: 0 0 0 3px rgba(16, 185, 129, 0.22);
}

.art-pill-arrow {
  width: 14px;
  height: 14px;
  opacity: 0.75;
}

.art-hero-title {
  margin: 22px 0 0;
  font-size: clamp(2.25rem, 4.1vw, 3.5rem);
  font-weight: 760;
  line-height: 1.13;
  letter-spacing: -0.032em;
  color: var(--art-text-1);
}

.art-title-line {
  display: block;
}

.art-title-highlight {
  display: block;
  margin-top: 4px;
  background: linear-gradient(115deg, #2563eb 0%, #0284c7 52%, #06b6d4 100%);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.dark .art-title-highlight {
  background: linear-gradient(115deg, #60a5fa 0%, #38bdf8 50%, #67e8f9 100%);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.art-hero-subtitle {
  margin: 20px 0 0;
  max-width: 560px;
  font-size: 16.5px;
  line-height: 1.72;
  color: var(--art-text-2);
}

.art-hero-actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 12px;
  margin-top: 28px;
}

.art-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 44px;
  padding: 0 20px;
  border-radius: 10px;
  font-size: 14.5px;
  font-weight: 600;
  text-decoration: none;
  transition: all 0.2s cubic-bezier(0.22, 1, 0.36, 1);
  cursor: pointer;
}

.art-btn-primary {
  background: linear-gradient(180deg, #3b82f6 0%, #2563eb 100%);
  color: #ffffff;
  border: 1px solid rgba(255, 255, 255, 0.16);
  box-shadow: 0 1px 2px rgba(37, 99, 235, 0.3), 0 8px 20px -4px rgba(37, 99, 235, 0.45);
}

.art-btn-primary:hover {
  transform: translateY(-1px);
  background: linear-gradient(180deg, #60a5fa 0%, #2563eb 100%);
  box-shadow: 0 2px 4px rgba(37, 99, 235, 0.35), 0 12px 26px -4px rgba(37, 99, 235, 0.52);
}

.art-btn-primary .art-btn-icon {
  transition: transform 0.2s ease;
}

.art-btn-primary:hover .art-btn-icon {
  transform: translateX(3px);
}

.art-btn-secondary {
  background: var(--art-surface-solid);
  color: var(--art-text-1);
  border: 1px solid var(--art-border-strong);
  box-shadow: var(--art-shadow-sm);
}

.art-btn-secondary:hover {
  transform: translateY(-1px);
  border-color: var(--vp-c-brand-1);
  color: var(--vp-c-brand-1);
}

.art-btn-ghost {
  background: transparent;
  color: var(--art-text-2);
  border: 1px solid var(--art-border);
}

.art-btn-ghost:hover {
  color: var(--art-text-1);
  background: var(--art-surface-muted);
  border-color: var(--art-border-strong);
}

.art-btn-icon {
  width: 16px;
  height: 16px;
}

.art-btn-icon-sm {
  width: 15px;
  height: 15px;
  opacity: 0.75;
}

.art-gh-icon {
  width: 17px;
  height: 17px;
}

.art-clone-bar {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-top: 22px;
  max-width: 560px;
  padding: 8px 8px 8px 14px;
  border-radius: 10px;
  border: 1px solid var(--art-border);
  background: var(--art-surface);
  backdrop-filter: blur(12px);
}

.art-clone-prompt {
  color: var(--vp-c-brand-1);
  font-family: var(--vp-font-family-mono);
  font-size: 13px;
  font-weight: 700;
  user-select: none;
}

.art-clone-code {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-family: var(--vp-font-family-mono);
  font-size: 12.5px;
  color: var(--art-text-2);
  background: transparent;
  padding: 0;
}

.art-clone-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  flex-shrink: 0;
  height: 30px;
  padding: 0 10px;
  border-radius: 7px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  color: var(--art-text-2);
  font-size: 12px;
  font-weight: 550;
  cursor: pointer;
  transition: all 0.2s ease;
}

.art-clone-btn:hover {
  color: var(--art-text-1);
  border-color: var(--art-border-strong);
}

.art-clone-btn svg {
  width: 13px;
  height: 13px;
}

/* Visual showcase frame */
.art-hero-visual {
  position: relative;
}

.art-visual-frame {
  position: relative;
  border-radius: 20px;
  overflow: hidden;
  border: 1px solid var(--art-border-strong);
  background: #f8fafc;
  box-shadow: var(--art-shadow-lg);
}

.dark .art-visual-frame {
  background: #090b10;
  border-color: rgba(255, 255, 255, 0.11);
}

.art-hero-img {
  display: block;
  width: 100%;
  height: auto;
  aspect-ratio: 4 / 3;
  object-fit: cover;
}

.art-img-dark {
  display: none;
}

.art-img-light {
  display: block;
}

.dark .art-img-dark {
  display: block;
}

.dark .art-img-light {
  display: none;
}

.art-visual-caption {
  position: absolute;
  left: 16px;
  right: 16px;
  bottom: 14px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 10px 14px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.82);
  border: 1px solid rgba(15, 23, 42, 0.08);
  backdrop-filter: blur(14px);
  -webkit-backdrop-filter: blur(14px);
  font-size: 12.5px;
  font-weight: 600;
  color: #0f172a;
}

.dark .art-visual-caption {
  background: rgba(11, 14, 22, 0.78);
  border: 1px solid rgba(255, 255, 255, 0.1);
  color: #e2e8f0;
}

.art-layer-dots {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}

.art-layer-dots .dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
}

.dot-1 { background: #3b82f6; }
.dot-2 { background: #06b6d4; }
.dot-3 { background: #6366f1; }
.dot-4 { background: #10b981; }

/* Spec strip */
.art-spec-strip {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 1px;
  margin-top: 44px;
  border-radius: 14px;
  overflow: hidden;
  border: 1px solid var(--art-border);
  background: var(--art-border);
}

.art-spec-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 16px 20px;
  background: var(--art-surface-solid);
}

.art-spec-label {
  font-size: 12px;
  color: var(--art-text-3);
  font-weight: 500;
}

.art-spec-value {
  font-size: 14px;
  font-weight: 650;
  color: var(--art-text-1);
  font-family: var(--vp-font-family-mono);
}

@media (max-width: 960px) {
  .art-hero {
    padding: 36px 0 32px;
  }

  .art-hero-inner {
    grid-template-columns: 1fr;
    gap: 32px;
  }

  .art-hero-subtitle,
  .art-clone-bar {
    max-width: 100%;
  }

  .art-spec-strip {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    margin-top: 32px;
  }
}

@media (max-width: 560px) {
  .art-hero-actions {
    flex-direction: column;
    align-items: stretch;
  }

  .art-visual-caption {
    font-size: 11.5px;
  }
}
</style>
