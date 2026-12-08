<script setup lang="ts">
import type { HomeLocaleContent } from '../data/homeContent'

defineProps<{
  content: HomeLocaleContent['engineering']
}>()
</script>

<template>
  <section class="art-eng-section">
    <div class="art-container">
      <div class="eng-grid">
        <!-- Left: Pragmatic Philosophy -->
        <div class="eng-left">
          <span class="art-section-eyebrow">{{ content.eyebrow }}</span>
          <h2 class="art-section-title">{{ content.title }}</h2>
          <p class="art-section-subtitle">{{ content.subtitle }}</p>

          <div class="eng-list">
            <div v-for="item in content.items" :key="item.versus" class="eng-card">
              <div class="eng-versus">{{ item.versus }}</div>
              <h3 class="eng-item-title">{{ item.title }}</h3>
              <p class="eng-item-desc">{{ item.detail }}</p>
            </div>
          </div>

          <a :href="content.docLink" class="eng-doc-link">
            <span>{{ content.docLinkText }}</span>
            <svg viewBox="0 0 16 16" fill="none">
              <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
          </a>
        </div>

        <!-- Right: Live SwaggerSloop API Docs Showcase -->
        <div class="swagger-showcase">
          <div class="swagger-copy">
            <span class="swagger-badge">{{ content.swaggerCard.badge }}</span>
            <h3 class="swagger-title">{{ content.swaggerCard.title }}</h3>
            <p class="swagger-desc">{{ content.swaggerCard.details }}</p>

            <div class="swagger-actions">
              <a
                :href="content.swaggerCard.primaryLink"
                target="_blank"
                rel="noopener noreferrer"
                class="swagger-btn swagger-btn-primary"
              >
                <span>{{ content.swaggerCard.primaryText }}</span>
                <svg viewBox="0 0 16 16" fill="none">
                  <path d="M5.5 10.5L11 5M11 5H6.5M11 5V9.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
                </svg>
              </a>
              <a
                :href="content.swaggerCard.secondaryLink"
                target="_blank"
                rel="noopener noreferrer"
                class="swagger-btn swagger-btn-ghost"
              >
                <span>{{ content.swaggerCard.secondaryText }}</span>
              </a>
            </div>
          </div>

          <div class="browser-frame">
            <div class="browser-bar">
              <div class="browser-dots" aria-hidden="true">
                <span />
                <span />
                <span />
              </div>
              <div class="browser-url">api.aftbay.com/swagger</div>
            </div>
            <img
              src="/images/swagger-sloop-preview.webp"
              :alt="content.swaggerCard.alt"
              class="swagger-img"
              loading="lazy"
              width="1024"
              height="640"
            />
          </div>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.art-eng-section {
  padding: 68px 0;
}

.art-container {
  max-width: 1220px;
  margin: 0 auto;
  padding: 0 24px;
}

.eng-grid {
  display: grid;
  grid-template-columns: minmax(0, 0.95fr) minmax(0, 1.05fr);
  gap: 36px;
  align-items: center;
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
  font-size: clamp(1.7rem, 2.8vw, 2.25rem);
  font-weight: 740;
  line-height: 1.22;
  letter-spacing: -0.025em;
  color: var(--art-text-1);
}

.art-section-subtitle {
  margin: 12px 0 0;
  font-size: 15px;
  line-height: 1.7;
  color: var(--art-text-2);
}

.eng-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-top: 26px;
}

.eng-card {
  padding: 16px 18px;
  border-radius: 14px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-solid);
  transition: border-color 0.2s ease, transform 0.2s ease;
}

.eng-card:hover {
  border-color: var(--art-accent-border);
  transform: translateX(2px);
}

.eng-versus {
  display: inline-block;
  font-family: var(--vp-font-family-mono);
  font-size: 12px;
  font-weight: 650;
  color: var(--vp-c-brand-1);
  background: var(--art-accent-soft);
  padding: 3px 9px;
  border-radius: 6px;
  margin-bottom: 8px;
}

.eng-item-title {
  margin: 0;
  font-size: 16px;
  font-weight: 680;
  color: var(--art-text-1);
}

.eng-item-desc {
  margin: 6px 0 0;
  font-size: 13.8px;
  line-height: 1.62;
  color: var(--art-text-2);
}

.eng-doc-link {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  margin-top: 20px;
  font-size: 14px;
  font-weight: 600;
  color: var(--vp-c-brand-1);
  text-decoration: none;
}

.eng-doc-link svg {
  width: 15px;
  height: 15px;
  transition: transform 0.2s ease;
}

.eng-doc-link:hover svg {
  transform: translateX(3px);
}

/* SwaggerSloop Showcase Card */
.swagger-showcase {
  display: flex;
  flex-direction: column;
  gap: 20px;
  padding: 26px;
  border-radius: 20px;
  border: 1px solid var(--art-border);
  background: linear-gradient(180deg, var(--art-surface-solid) 0%, var(--art-bg-subtle) 100%);
  box-shadow: var(--art-shadow-md);
}

.swagger-badge {
  display: inline-block;
  padding: 4px 10px;
  border-radius: 999px;
  background: var(--art-accent-soft);
  border: 1px solid var(--art-accent-border);
  color: var(--vp-c-brand-1);
  font-size: 12px;
  font-weight: 650;
}

.swagger-title {
  margin: 12px 0 0;
  font-size: 21px;
  font-weight: 720;
  letter-spacing: -0.02em;
  color: var(--art-text-1);
}

.swagger-desc {
  margin: 8px 0 0;
  font-size: 14.2px;
  line-height: 1.66;
  color: var(--art-text-2);
}

.swagger-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  margin-top: 16px;
}

.swagger-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  height: 36px;
  padding: 0 14px;
  border-radius: 9px;
  font-size: 13.5px;
  font-weight: 600;
  text-decoration: none;
  transition: all 0.2s ease;
}

.swagger-btn svg {
  width: 14px;
  height: 14px;
}

.swagger-btn-primary {
  background: var(--art-accent);
  color: #ffffff;
}

.swagger-btn-primary:hover {
  background: #1d4ed8;
}

.swagger-btn-ghost {
  border: 1px solid var(--art-border-strong);
  color: var(--art-text-1);
  background: var(--art-surface-solid);
}

.swagger-btn-ghost:hover {
  border-color: var(--vp-c-brand-1);
  color: var(--vp-c-brand-1);
}

.browser-frame {
  border-radius: 13px;
  overflow: hidden;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: #0d1117;
  box-shadow: 0 16px 36px rgba(0, 0, 0, 0.28);
}

.browser-bar {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 8px 12px;
  background: #151924;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.browser-dots {
  display: flex;
  gap: 5px;
}

.browser-dots span {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: rgba(255, 255, 255, 0.22);
}

.browser-url {
  flex: 1;
  text-align: center;
  font-family: var(--vp-font-family-mono);
  font-size: 11.5px;
  color: #94a3b8;
  padding-right: 34px;
}

.swagger-img {
  display: block;
  width: 100%;
  height: auto;
}

@media (max-width: 980px) {
  .eng-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .art-eng-section {
    padding: 48px 0;
  }

  .swagger-showcase {
    padding: 20px;
  }
}
</style>
