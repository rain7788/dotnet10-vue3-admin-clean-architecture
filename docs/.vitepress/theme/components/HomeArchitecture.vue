<script setup lang="ts">
import { computed, ref } from 'vue'
import type { HomeLocaleContent } from '../data/homeContent'

const props = defineProps<{
  content: HomeLocaleContent['architecture']
}>()

const activeTabId = ref(props.content.tabs[0]?.id ?? 'router')
const copied = ref(false)
let timer: ReturnType<typeof setTimeout> | null = null

const activeTab = computed(
  () => props.content.tabs.find((t) => t.id === activeTabId.value) ?? props.content.tabs[0]
)

function selectLayer(tabId: string) {
  activeTabId.value = tabId
  copied.value = false
}

async function copyCode() {
  if (!activeTab.value) return
  try {
    await navigator.clipboard.writeText(activeTab.value.code)
    copied.value = true
    if (timer) clearTimeout(timer)
    timer = setTimeout(() => {
      copied.value = false
    }, 2000)
  } catch {
    copied.value = false
  }
}

function escapeHtml(raw: string): string {
  return raw
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
}

function highlightCSharp(source: string): string {
  const tokenRegex =
    /(\/\/[^\n]*|"(?:\\.|[^"\\])*"|\b(?:public|private|protected|abstract|class|void|async|await|var|return|new|if|true|false|long|decimal|string|get|set)\b|\b(?:IAdminRouterBase|RouteGroupBuilder|RoleListRequest|SysRoleService|UpdateRoleRequest|ApiGroups|PermissionCodes|Service|ServiceLifetime|ArtDbContext|RoleListResponse|PredicateBuilder|SysRole|Paging|EntityBase|EntityBaseWithUpdate|ITenantEntity|IdGen|DateTime|Task|ITaskScheduler|TimeSpan|Key)\b)/g

  return source
    .split('\n')
    .map((line) => {
      let out = ''
      let lastIndex = 0
      for (const match of line.matchAll(tokenRegex)) {
        const idx = match.index ?? 0
        out += escapeHtml(line.slice(lastIndex, idx))
        const tok = match[0]
        if (tok.startsWith('//')) {
          out += `<span class="tok-comment">${escapeHtml(tok)}</span>`
        } else if (tok.startsWith('"')) {
          out += `<span class="tok-string">${escapeHtml(tok)}</span>`
        } else if (
          /^(public|private|protected|abstract|class|void|async|await|var|return|new|if|true|false|long|decimal|string|get|set)$/.test(
            tok
          )
        ) {
          out += `<span class="tok-kw">${escapeHtml(tok)}</span>`
        } else {
          out += `<span class="tok-type">${escapeHtml(tok)}</span>`
        }
        lastIndex = idx + tok.length
      }
      out += escapeHtml(line.slice(lastIndex))
      return out || '&nbsp;'
    })
    .join('\n')
}

const highlightedLines = computed(() => {
  if (!activeTab.value) return []
  return highlightCSharp(activeTab.value.code).split('\n')
})
</script>

<template>
  <section class="art-arch-section">
    <div class="art-container">
      <div class="art-section-head">
        <span class="art-section-eyebrow">{{ content.eyebrow }}</span>
        <h2 class="art-section-title">{{ content.title }}</h2>
        <p class="art-section-subtitle">{{ content.subtitle }}</p>
      </div>

      <div class="arch-layout">
        <!-- Left: Interactive 4-Layer Architecture Stack -->
        <div class="arch-layers" role="tablist" aria-label="Architecture layers">
          <button
            v-for="(layer, idx) in content.layers"
            :key="layer.id"
            type="button"
            role="tab"
            :aria-selected="activeTabId === layer.tabId"
            class="arch-layer-card"
            :class="{ active: activeTabId === layer.tabId }"
            :style="{ '--layer-accent': layer.accent }"
            @click="selectLayer(layer.tabId)"
          >
            <div class="layer-top">
              <span class="layer-index">0{{ idx + 1 }}</span>
              <span class="layer-name">{{ layer.name }}</span>
              <span class="layer-role">{{ layer.role }}</span>
            </div>
            <p class="layer-detail">{{ layer.detail }}</p>
          </button>
        </div>

        <!-- Right: IDE Code Explorer -->
        <div class="arch-ide" v-if="activeTab">
          <div class="ide-header">
            <div class="ide-dots" aria-hidden="true">
              <span />
              <span />
              <span />
            </div>

            <div class="ide-tabs">
              <button
                v-for="tab in content.tabs"
                :key="tab.id"
                type="button"
                class="ide-tab"
                :class="{ active: activeTabId === tab.id }"
                @click="selectLayer(tab.id)"
              >
                {{ tab.filename }}
              </button>
            </div>

            <button type="button" class="ide-copy-btn" @click="copyCode">
              <svg v-if="!copied" viewBox="0 0 16 16" fill="none">
                <rect x="5.5" y="5.5" width="8" height="8" rx="1.5" stroke="currentColor" stroke-width="1.4" />
                <path d="M10.5 5.5V3.5C10.5 2.95 10.05 2.5 9.5 2.5H3.5C2.95 2.5 2.5 2.95 2.5 3.5V9.5C2.5 10.05 2.95 10.5 3.5 10.5H5.5" stroke="currentColor" stroke-width="1.4" />
              </svg>
              <svg v-else viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8.5L6.5 11.5L12.5 4.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
              <span>{{ copied ? content.copiedLabel : content.copyLabel }}</span>
            </button>
          </div>

          <div class="ide-code-wrap">
            <pre class="ide-pre"><code><span
              v-for="(line, i) in highlightedLines"
              :key="i"
              class="code-line"
            ><span class="line-no">{{ i + 1 }}</span><span class="line-content" v-html="line" /></span></code></pre>
          </div>

          <div class="ide-footer">
            <div class="ide-footer-info">
              <span class="ide-badge">{{ activeTab.badge }}</span>
              <span class="ide-summary">{{ activeTab.summary }}</span>
            </div>
            <a :href="activeTab.docLink" class="ide-doc-link">
              <span>{{ activeTab.docLabel }}</span>
              <svg viewBox="0 0 16 16" fill="none">
                <path d="M3.5 8H12.5M12.5 8L8.5 4M12.5 8L8.5 12" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </a>
          </div>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.art-arch-section {
  padding: 68px 0;
  border-top: 1px solid var(--art-border);
  border-bottom: 1px solid var(--art-border);
  background: var(--art-bg-subtle);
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

.arch-layout {
  display: grid;
  grid-template-columns: minmax(0, 0.85fr) minmax(0, 1.35fr);
  gap: 22px;
  align-items: stretch;
}

/* Layer selector */
.arch-layers {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.arch-layer-card {
  text-align: left;
  width: 100%;
  padding: 16px 18px;
  border-radius: 14px;
  border: 1px solid var(--art-border);
  background: var(--art-surface-solid);
  cursor: pointer;
  transition: all 0.22s ease;
  position: relative;
}

.arch-layer-card::before {
  content: '';
  position: absolute;
  left: 0;
  top: 14px;
  bottom: 14px;
  width: 3px;
  border-radius: 0 3px 3px 0;
  background: var(--layer-accent);
  opacity: 0.25;
  transition: opacity 0.22s ease;
}

.arch-layer-card:hover {
  border-color: var(--art-border-strong);
}

.arch-layer-card.active {
  border-color: var(--layer-accent);
  box-shadow: 0 0 0 1px color-mix(in srgb, var(--layer-accent) 26%, transparent), var(--art-shadow-sm);
}

.arch-layer-card.active::before {
  opacity: 1;
}

.layer-top {
  display: flex;
  align-items: center;
  gap: 10px;
}

.layer-index {
  font-family: var(--vp-font-family-mono);
  font-size: 11.5px;
  font-weight: 700;
  color: var(--layer-accent);
  background: color-mix(in srgb, var(--layer-accent) 13%, transparent);
  padding: 2px 7px;
  border-radius: 6px;
}

.layer-name {
  font-family: var(--vp-font-family-mono);
  font-size: 15px;
  font-weight: 700;
  color: var(--art-text-1);
}

.layer-role {
  margin-left: auto;
  font-size: 12px;
  font-weight: 550;
  color: var(--art-text-3);
}

.layer-detail {
  margin: 8px 0 0;
  font-size: 13.5px;
  line-height: 1.6;
  color: var(--art-text-2);
}

/* IDE Window (Always sleek dark obsidian terminal styling for high code readability) */
.arch-ide {
  display: flex;
  flex-direction: column;
  border-radius: 16px;
  overflow: hidden;
  border: 1px solid rgba(255, 255, 255, 0.1);
  background: #0b0e15;
  box-shadow: 0 20px 50px rgba(0, 0, 0, 0.28);
  color: #e2e8f0;
}

.ide-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 12px;
  background: #10141f;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.ide-dots {
  display: flex;
  gap: 5px;
  flex-shrink: 0;
  margin-right: 2px;
}

.ide-dots span {
  width: 9px;
  height: 9px;
  border-radius: 50%;
}

.ide-dots span:nth-child(1) { background: #ef4444; opacity: 0.78; }
.ide-dots span:nth-child(2) { background: #f59e0b; opacity: 0.78; }
.ide-dots span:nth-child(3) { background: #10b981; opacity: 0.78; }

.ide-tabs {
  display: flex;
  gap: 3px;
  overflow-x: auto;
  flex: 1;
  min-width: 0;
  scrollbar-width: none;
}

.ide-tabs::-webkit-scrollbar {
  display: none;
}

.ide-tab {
  padding: 4px 8px;
  border-radius: 6px;
  border: 1px solid transparent;
  background: transparent;
  color: #94a3b8;
  font-family: var(--vp-font-family-mono);
  font-size: 11.5px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: all 0.18s ease;
}

.ide-tab:hover {
  color: #e2e8f0;
  background: rgba(255, 255, 255, 0.05);
}

.ide-tab.active {
  color: #f8fafc;
  background: rgba(59, 130, 246, 0.16);
  border-color: rgba(96, 165, 250, 0.3);
}

.ide-copy-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  flex-shrink: 0;
  padding: 5px 10px;
  border-radius: 7px;
  border: 1px solid rgba(255, 255, 255, 0.1);
  background: rgba(255, 255, 255, 0.04);
  color: #cbd5e1;
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.18s ease;
}

.ide-copy-btn:hover {
  background: rgba(255, 255, 255, 0.09);
  color: #ffffff;
}

.ide-copy-btn svg {
  width: 13px;
  height: 13px;
}

.ide-code-wrap {
  flex: 1;
  overflow-x: auto;
  padding: 18px 0;
}

.ide-pre {
  margin: 0;
  padding: 0;
  font-family: var(--vp-font-family-mono);
  font-size: 13px;
  line-height: 1.72;
  background: transparent !important;
}

.ide-pre code {
  display: block;
  background: transparent !important;
  padding: 0 !important;
  color: #cbd5e1;
}

.code-line {
  display: flex;
  padding: 0 20px 0 0;
}

.code-line:hover {
  background: rgba(255, 255, 255, 0.025);
}

.line-no {
  width: 44px;
  flex-shrink: 0;
  text-align: right;
  padding-right: 16px;
  color: #475569;
  user-select: none;
  font-size: 12px;
}

.line-content {
  white-space: pre;
}

:deep(.tok-comment) { color: #64748b; font-style: italic; }
:deep(.tok-string) { color: #34d399; }
:deep(.tok-kw) { color: #60a5fa; font-weight: 500; }
:deep(.tok-type) { color: #67e8f9; }

.ide-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  padding: 13px 18px;
  background: #10141f;
  border-top: 1px solid rgba(255, 255, 255, 0.08);
}

.ide-footer-info {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.ide-badge {
  flex-shrink: 0;
  padding: 3px 8px;
  border-radius: 6px;
  background: rgba(56, 189, 248, 0.14);
  border: 1px solid rgba(56, 189, 248, 0.25);
  color: #7dd3fc;
  font-size: 11.5px;
  font-weight: 600;
}

.ide-summary {
  font-size: 12.5px;
  color: #94a3b8;
  line-height: 1.45;
}

.ide-doc-link {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  flex-shrink: 0;
  font-size: 12.5px;
  font-weight: 600;
  color: #60a5fa;
  text-decoration: none;
  white-space: nowrap;
}

.ide-doc-link:hover {
  color: #93c5fd;
}

.ide-doc-link svg {
  width: 14px;
  height: 14px;
}

@media (max-width: 980px) {
  .arch-layout {
    grid-template-columns: 1fr;
  }

  .ide-footer {
    flex-direction: column;
    align-items: flex-start;
  }
}

@media (max-width: 640px) {
  .art-arch-section {
    padding: 48px 0;
  }

  .ide-footer-info {
    flex-direction: column;
    align-items: flex-start;
  }
}
</style>
