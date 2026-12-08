<script setup lang="ts">
import type { HomeLocaleContent } from '../data/homeContent'

defineProps<{
  content: HomeLocaleContent['bento']
}>()
</script>

<template>
  <section class="art-section">
    <div class="art-container">
      <div class="art-section-head">
        <span class="art-section-eyebrow">{{ content.eyebrow }}</span>
        <h2 class="art-section-title">{{ content.title }}</h2>
        <p class="art-section-subtitle">{{ content.subtitle }}</p>
      </div>

      <div class="bento-grid">
        <!-- Row 1 Left: AI-Friendly Architecture (7 cols) -->
        <article class="bento-card bento-span-7 bento-media-card">
          <div class="bento-media-wrap">
            <img
              src="/images/ai-workflow-visual.webp"
              alt="AI-Friendly Architecture"
              class="bento-media-img"
              loading="lazy"
              width="1600"
              height="894"
            />
            <span class="bento-float-tag">{{ content.aiCard.tag }}</span>
          </div>
          <div class="bento-body">
            <h3 class="bento-title">{{ content.aiCard.title }}</h3>
            <p class="bento-desc">{{ content.aiCard.details }}</p>
            <div class="bento-pills">
              <span v-for="pill in content.aiCard.pills" :key="pill" class="bento-pill">
                {{ pill }}
              </span>
            </div>
            <a :href="content.aiCard.link" class="bento-link">
              <span>{{ content.aiCard.linkText }}</span>
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </a>
          </div>
        </article>

        <!-- Row 1 Right: Modern Frontend UI (5 cols) -->
        <article class="bento-card bento-span-5 bento-media-card">
          <div class="bento-media-wrap">
            <img
              src="/images/ui-preview-3d.webp"
              alt="Modern Admin UI"
              class="bento-media-img"
              loading="lazy"
              width="1600"
              height="894"
            />
            <span class="bento-float-tag bento-float-tag-cyan">{{ content.uiCard.tag }}</span>
          </div>
          <div class="bento-body">
            <h3 class="bento-title">{{ content.uiCard.title }}</h3>
            <p class="bento-desc">{{ content.uiCard.details }}</p>
            <div class="bento-demo-box">
              <span class="demo-label">{{ content.uiCard.demoLabel }}</span>
              <code class="demo-cred">{{ content.uiCard.demoAccount }}</code>
            </div>
            <a
              :href="content.uiCard.link"
              target="_blank"
              rel="noopener noreferrer"
              class="bento-link"
            >
              <span>{{ content.uiCard.linkText }}</span>
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M5.5 10.5L11 5M11 5H6.5M11 5V9.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </a>
          </div>
        </article>

        <!-- Row 2 Card 1: .NET 10 Minimal API (4 cols) -->
        <a :href="content.minimalApiCard.link" class="bento-card bento-span-4 bento-compact-card">
          <div class="bento-icon-badge icon-blue">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">
              <path d="M12 3L3 7.5L12 12L21 7.5L12 3Z" />
              <path d="M3 12L12 16.5L21 12" />
              <path d="M3 16.5L12 21L21 16.5" />
            </svg>
          </div>
          <h3 class="bento-title">{{ content.minimalApiCard.title }}</h3>
          <p class="bento-desc">{{ content.minimalApiCard.details }}</p>
          <ul class="bento-check-list">
            <li v-for="item in content.minimalApiCard.highlights" :key="item">
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8.5L6.5 11.5L12.5 4.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
              <span>{{ item }}</span>
            </li>
          </ul>
        </a>

        <!-- Row 2 Card 2: Multi-Client API & RBAC (4 cols) -->
        <a :href="content.authCard.link" class="bento-card bento-span-4 bento-compact-card">
          <div class="bento-icon-badge icon-cyan">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">
              <path d="M12 3L4 6.5V12C4 16.8 7.4 20.4 12 22C16.6 20.4 20 16.8 20 12V6.5L12 3Z" />
              <path d="M9 12.2L11 14.2L15.5 9.7" />
            </svg>
          </div>
          <h3 class="bento-title">{{ content.authCard.title }}</h3>
          <p class="bento-desc">{{ content.authCard.details }}</p>
          <div class="bento-route-list">
            <div v-for="r in content.authCard.routes" :key="r.prefix" class="bento-route-row">
              <code>{{ r.prefix }}</code>
              <span>{{ r.scope }}</span>
            </div>
          </div>
        </a>

        <!-- Row 2 Card 3: Multi-Tenancy (4 cols) -->
        <a :href="content.tenantCard.link" class="bento-card bento-span-4 bento-compact-card">
          <div class="bento-icon-badge icon-emerald">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">
              <rect x="3" y="4" width="7" height="16" rx="1.5" />
              <rect x="14" y="8" width="7" height="12" rx="1.5" />
              <path d="M6.5 8H6.51M6.5 12H6.51M6.5 16H6.51M17.5 12H17.51M17.5 16H17.51" stroke-width="2" />
            </svg>
          </div>
          <h3 class="bento-title">{{ content.tenantCard.title }}</h3>
          <p class="bento-desc">{{ content.tenantCard.details }}</p>
          <div class="bento-code-chip">
            <code>{{ content.tenantCard.codeLine }}</code>
            <span>{{ content.tenantCard.note }}</span>
          </div>
        </a>

        <!-- Row 3 Full-Width: Redis Infrastructure Showcase (12 cols) -->
        <article class="bento-card bento-span-12 bento-infra-card">
          <div class="bento-infra-left">
            <span class="bento-inline-tag">{{ content.infraCard.tag }}</span>
            <h3 class="bento-title bento-title-lg">{{ content.infraCard.title }}</h3>
            <p class="bento-desc">{{ content.infraCard.details }}</p>

            <div class="infra-grid">
              <div v-for="item in content.infraCard.items" :key="item.name" class="infra-item">
                <div class="infra-item-name">{{ item.name }}</div>
                <div class="infra-item-desc">{{ item.desc }}</div>
              </div>
            </div>

            <a :href="content.infraCard.link" class="bento-link">
              <span>{{ content.infraCard.linkText }}</span>
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </a>
          </div>

          <div class="bento-infra-right">
            <img
              src="/images/infra-mesh.webp"
              alt="Redis Distributed Infrastructure Mesh"
              class="infra-img"
              loading="lazy"
              width="1600"
              height="894"
            />
          </div>
        </article>
      </div>
    </div>
  </section>
</template>

<style scoped>
.art-section {
  padding: 64px 0;
}

.art-container {
  max-width: 1220px;
  margin: 0 auto;
  padding: 0 24px;
}

.art-section-head {
  max-width: 680px;
  margin-bottom: 36px;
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
  font-size: clamp(1.75rem, 3vw, 2.4rem);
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

/* Bento Grid */
.bento-grid {
  display: grid;
  grid-template-columns: repeat(12, minmax(0, 1fr));
  gap: 18px;
}

.bento-span-12 { grid-column: span 12; }
.bento-span-7 { grid-column: span 7; }
.bento-span-5 { grid-column: span 5; }
.bento-span-4 { grid-column: span 4; }

.bento-card {
  position: relative;
  display: flex;
  flex-direction: column;
  border-radius: 18px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-solid);
  box-shadow: var(--art-shadow-sm);
  overflow: hidden;
  text-decoration: none;
  color: inherit;
  transition: border-color 0.25s ease, transform 0.25s cubic-bezier(0.22, 1, 0.36, 1), box-shadow 0.25s ease;
}

.bento-card:hover {
  border-color: var(--art-accent-border);
  transform: translateY(-2px);
  box-shadow: var(--art-shadow-md);
}

/* Featured media cards */
.bento-media-wrap {
  position: relative;
  width: 100%;
  aspect-ratio: 16 / 9;
  max-height: 256px;
  overflow: hidden;
  background: #0b0e14;
  border-bottom: 1px solid var(--art-border);
}

.bento-media-img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
  transition: transform 0.55s cubic-bezier(0.22, 1, 0.36, 1);
}

.bento-card:hover .bento-media-img {
  transform: scale(1.03);
}

.bento-float-tag {
  position: absolute;
  top: 14px;
  left: 14px;
  padding: 4px 10px;
  border-radius: 999px;
  background: rgba(11, 14, 22, 0.72);
  border: 1px solid rgba(96, 165, 250, 0.32);
  backdrop-filter: blur(10px);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.06em;
  color: #93c5fd;
  font-family: var(--vp-font-family-mono);
}

.bento-float-tag-cyan {
  border-color: rgba(34, 211, 238, 0.34);
  color: #67e8f9;
}

.bento-body {
  display: flex;
  flex-direction: column;
  flex: 1;
  padding: 22px 24px 24px;
}

.bento-title {
  margin: 0;
  font-size: 19px;
  font-weight: 700;
  letter-spacing: -0.018em;
  line-height: 1.3;
  color: var(--art-text-1);
}

.bento-title-lg {
  font-size: 22px;
}

.bento-desc {
  margin: 10px 0 0;
  font-size: 14.5px;
  line-height: 1.68;
  color: var(--art-text-2);
}

.bento-pills {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 16px;
}

.bento-pill {
  padding: 4px 10px;
  border-radius: 7px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  font-size: 12.5px;
  font-weight: 550;
  color: var(--art-text-1);
}

.bento-demo-box {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  margin-top: 16px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  font-size: 12.5px;
}

.demo-label {
  color: var(--art-text-2);
}

.demo-cred {
  font-family: var(--vp-font-family-mono);
  font-size: 12.5px;
  font-weight: 600;
  color: var(--vp-c-brand-1);
}

.bento-link {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  margin-top: auto;
  padding-top: 18px;
  font-size: 14px;
  font-weight: 600;
  color: var(--vp-c-brand-1);
  text-decoration: none;
}

.bento-link svg {
  width: 15px;
  height: 15px;
  transition: transform 0.2s ease;
}

.bento-link:hover svg {
  transform: translateX(3px);
}

/* Compact 4-col cards */
.bento-compact-card {
  padding: 24px;
}

.bento-icon-badge {
  width: 42px;
  height: 42px;
  border-radius: 11px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  margin-bottom: 16px;
}

.bento-icon-badge svg {
  width: 21px;
  height: 21px;
}

.icon-blue {
  background: rgba(37, 99, 235, 0.1);
  color: #2563eb;
  border: 1px solid rgba(37, 99, 235, 0.2);
}

.dark .icon-blue {
  background: rgba(59, 130, 246, 0.14);
  color: #60a5fa;
  border-color: rgba(59, 130, 246, 0.26);
}

.icon-cyan {
  background: rgba(6, 182, 212, 0.1);
  color: #0891b2;
  border: 1px solid rgba(6, 182, 212, 0.2);
}

.dark .icon-cyan {
  background: rgba(34, 211, 238, 0.14);
  color: #22d3ee;
  border-color: rgba(34, 211, 238, 0.26);
}

.icon-emerald {
  background: rgba(16, 185, 129, 0.1);
  color: #059669;
  border: 1px solid rgba(16, 185, 129, 0.2);
}

.dark .icon-emerald {
  background: rgba(16, 185, 129, 0.14);
  color: #34d399;
  border-color: rgba(16, 185, 129, 0.26);
}

.bento-check-list {
  list-style: none;
  margin: auto 0 0;
  padding: 18px 0 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.bento-check-list li {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13.5px;
  font-weight: 550;
  color: var(--art-text-1);
}

.bento-check-list svg {
  width: 15px;
  height: 15px;
  color: var(--vp-c-brand-1);
  flex-shrink: 0;
}

.bento-route-list {
  margin-top: auto;
  padding-top: 18px;
  display: flex;
  flex-direction: column;
  gap: 7px;
}

.bento-route-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 7px 11px;
  border-radius: 8px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  font-size: 12.5px;
}

.bento-route-row code {
  font-family: var(--vp-font-family-mono);
  font-weight: 600;
  color: var(--vp-c-brand-1);
}

.bento-route-row span {
  color: var(--art-text-2);
}

.bento-code-chip {
  margin-top: auto;
  padding: 12px 14px;
  margin-top: 18px;
  border-radius: 10px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.bento-code-chip code {
  font-family: var(--vp-font-family-mono);
  font-size: 12.5px;
  font-weight: 600;
  color: var(--art-text-1);
}

.bento-code-chip span {
  font-size: 12px;
  color: var(--art-text-3);
}

/* Full-width Infra Card */
.bento-infra-card {
  display: grid;
  grid-template-columns: minmax(0, 1.15fr) minmax(0, 0.85fr);
  align-items: stretch;
}

.bento-infra-left {
  padding: 28px 30px;
  display: flex;
  flex-direction: column;
}

.bento-inline-tag {
  display: inline-block;
  align-self: flex-start;
  padding: 4px 10px;
  border-radius: 999px;
  background: var(--art-accent-soft);
  border: 1px solid var(--art-accent-border);
  font-family: var(--vp-font-family-mono);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.06em;
  color: var(--vp-c-brand-1);
  margin-bottom: 14px;
}

.infra-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 10px;
  margin-top: 20px;
}

.infra-item {
  padding: 11px 12px;
  border-radius: 10px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-muted);
}

.infra-item-name {
  font-size: 13.5px;
  font-weight: 650;
  color: var(--art-text-1);
}

.infra-item-desc {
  margin-top: 3px;
  font-size: 12px;
  line-height: 1.45;
  color: var(--art-text-2);
}

.bento-infra-right {
  position: relative;
  min-height: 280px;
  background: #0b0e14;
  border-left: 1px solid var(--art-border);
  overflow: hidden;
}

.infra-img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
  transition: transform 0.55s cubic-bezier(0.22, 1, 0.36, 1);
}

.bento-infra-card:hover .infra-img {
  transform: scale(1.03);
}

@media (max-width: 1024px) {
  .bento-span-7,
  .bento-span-5,
  .bento-span-4 {
    grid-column: span 6;
  }

  .bento-span-4:last-of-type {
    grid-column: span 12;
  }

  .bento-infra-card {
    grid-template-columns: 1fr;
  }

  .bento-infra-right {
    border-left: none;
    border-top: 1px solid var(--art-border);
    aspect-ratio: 16 / 9;
    min-height: 220px;
  }
}

@media (max-width: 680px) {
  .art-section {
    padding: 48px 0;
  }

  .bento-span-7,
  .bento-span-5,
  .bento-span-4 {
    grid-column: span 12;
  }

  .infra-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .bento-infra-left {
    padding: 22px;
  }
}
</style>
