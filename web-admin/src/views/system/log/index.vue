<!-- 系统日志管理页面（Obsidian Precision · 全幅无框 + 按需筛选 + 右侧详情抽屉） -->
<template>
  <div class="log-page obs-list-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">系统日志</h1>
        <p class="obs-list-sub"
          >基于 Serilog 按日分表存储的结构化请求与异常审计记录，点击任意行查看详情。</p
        >
      </div>
    </header>

    <div class="obs-filter-bar">
      <div class="obs-filter-left">
        <ElDatePicker
          v-model="queryDate"
          type="date"
          value-format="YYYY-MM-DD"
          :clearable="false"
          style="width: 146px"
          @change="applySearch"
        />

        <ElInput
          v-model.trim="searchForm.keyword"
          placeholder="搜索消息关键字或路径…"
          clearable
          style="width: 230px"
          @keyup.enter="applySearch"
          @clear="applySearch"
        >
          <template #prefix>
            <ArtSvgIcon icon="ri:search-line" class="text-sm text-g-500" />
          </template>
        </ElInput>

        <ElPopover
          v-model:visible="filterPopoverVisible"
          placement="bottom-start"
          :width="300"
          trigger="click"
        >
          <template #reference>
            <button type="button" class="obs-filter-trigger">
              <ArtSvgIcon icon="ri:add-line" class="text-sm" />
              <span>筛选</span>
            </button>
          </template>

          <div class="flex flex-col gap-3">
            <div>
              <div class="mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-g-500">
                日志级别
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="lv in levelOptions"
                  :key="lv.value"
                  type="button"
                  class="px-2.5 py-1 text-xs rounded-md border transition-colors cursor-pointer"
                  :class="
                    searchForm.level === lv.value
                      ? 'border-theme bg-el-active-color text-theme font-medium'
                      : 'border-[var(--art-card-border)] text-g-700 hover:bg-hover-color'
                  "
                  @click="pickLevel(lv.value)"
                >
                  {{ lv.label }}
                </button>
              </div>
            </div>

            <div>
              <div class="mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-g-500">
                HTTP 状态码
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="code in statusCodePresets"
                  :key="code"
                  type="button"
                  class="art-mono px-2.5 py-1 text-xs rounded-md border transition-colors cursor-pointer"
                  :class="
                    searchForm.statusCode === code
                      ? 'border-theme bg-el-active-color text-theme font-medium'
                      : 'border-[var(--art-card-border)] text-g-700 hover:bg-hover-color'
                  "
                  @click="pickStatusCode(code)"
                >
                  {{ code }}
                </button>
              </div>
            </div>

            <div>
              <div class="mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-g-500">
                请求路径
              </div>
              <ElInput
                v-model.trim="pathDraft"
                placeholder="如：/admin/system/user"
                clearable
                @keyup.enter="applyPopoverFilters"
              />
            </div>

            <div>
              <div class="mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-g-500">
                IP 地址
              </div>
              <ElInput
                v-model.trim="ipDraft"
                placeholder="如：127.0.0.1"
                clearable
                @keyup.enter="applyPopoverFilters"
              />
            </div>

            <div class="flex justify-end gap-2 pt-1 border-t border-[var(--art-card-border)]">
              <ElButton size="small" @click="resetAllFilters">重置</ElButton>
              <ElButton size="small" type="primary" @click="applyPopoverFilters">应用</ElButton>
            </div>
          </div>
        </ElPopover>

        <!-- 按需激活的筛选芯片 -->
        <span v-if="searchForm.level" class="obs-filter-chip">
          级别: {{ LogLevelDisplayMap[searchForm.level] || searchForm.level }}
          <button type="button" class="obs-filter-chip-close" @click="clearField('level')"
            >×</button
          >
        </span>
        <span v-if="searchForm.statusCode !== undefined" class="obs-filter-chip art-mono">
          HTTP {{ searchForm.statusCode }}
          <button type="button" class="obs-filter-chip-close" @click="clearField('statusCode')">
            ×
          </button>
        </span>
        <span v-if="searchForm.requestPath" class="obs-filter-chip art-mono">
          路径: {{ searchForm.requestPath }}
          <button type="button" class="obs-filter-chip-close" @click="clearField('requestPath')">
            ×
          </button>
        </span>
        <span v-if="searchForm.ipAddress" class="obs-filter-chip art-mono">
          IP: {{ searchForm.ipAddress }}
          <button type="button" class="obs-filter-chip-close" @click="clearField('ipAddress')">
            ×
          </button>
        </span>
      </div>

      <div class="obs-filter-right">
        <span class="art-mono text-xs text-g-500">共 {{ pagination.total || 0 }} 条</span>
        <button type="button" class="obs-icon-refresh" title="刷新日志" @click="refreshData">
          <ArtSvgIcon icon="ri:refresh-line" :class="loading ? 'animate-spin' : ''" />
        </button>
      </div>
    </div>

    <!-- 全幅无框日志表（支持点击整行展开右侧详情抽屉） -->
    <ArtTable
      :loading="loading"
      :data="data as Record<string, any>[]"
      :columns="columns"
      :pagination="pagination"
      :table-config="{ rowKey: 'id' }"
      @row-click="showLogDetail"
      @pagination:size-change="handleSizeChange"
      @pagination:current-change="handleCurrentChange"
    />

    <!-- 日志详情右侧贴边抽屉 -->
    <LogDetailDrawer v-model:visible="detailVisible" :log-data="currentLogData" />
  </div>
</template>

<script setup lang="ts">
  import { ElTag } from 'element-plus'
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import { useTable } from '@/hooks/core/useTable'
  import { fetchLogList, type SysLogItem, type SysLogListRequest } from '@/api/system-log'
  import LogDetailDrawer from './modules/log-detail-drawer.vue'
  import {
    LogLevelDisplayMap,
    LogLevelTypeMap,
    getStatusCodeType,
    getMethodType
  } from '@/enums/systemEnum'

  defineOptions({ name: 'SystemLog' })

  const getLocalToday = (): string => {
    const now = new Date()
    const y = now.getFullYear()
    const m = String(now.getMonth() + 1).padStart(2, '0')
    const d = String(now.getDate()).padStart(2, '0')
    return `${y}-${m}-${d}`
  }

  const detailVisible = ref(false)
  const currentLogData = ref<SysLogItem | null>(null)
  const filterPopoverVisible = ref(false)
  const queryDate = ref(getLocalToday())
  const pathDraft = ref('')
  const ipDraft = ref('')

  const levelOptions = [
    { label: 'Info', value: 'Information' },
    { label: 'Warning', value: 'Warning' },
    { label: 'Error', value: 'Error' },
    { label: 'Fatal', value: 'Fatal' }
  ]
  const statusCodePresets = [200, 400, 401, 403, 500]

  const searchForm = ref<Record<string, any>>({
    level: undefined,
    keyword: undefined,
    requestPath: undefined,
    ipAddress: undefined,
    statusCode: undefined
  })

  const {
    columns,
    data,
    loading,
    pagination,
    getData,
    searchParams,
    resetSearchParams,
    handleSizeChange,
    handleCurrentChange,
    refreshData
  } = useTable({
    core: {
      apiFn: (params: any) => {
        const { pageIndex, pageSize, statusCode, ...rest } = params
        const transformedParams: SysLogListRequest = {
          ...rest,
          queryDate: queryDate.value || getLocalToday(),
          pageSize,
          pageIndex
        }
        if (statusCode !== undefined && statusCode !== '') {
          transformedParams.statusCode = Number(statusCode)
        }
        return fetchLogList(transformedParams)
      },
      apiParams: {
        ...searchForm.value
      },
      columnsFactory: () => [
        {
          prop: 'timestamp',
          label: '时间',
          width: 152,
          formatter: (row: any) =>
            h(
              'span',
              { class: 'art-mono text-xs text-g-600 whitespace-nowrap' },
              formatTimestamp(row.timestamp)
            )
        },
        {
          prop: 'level',
          label: '级别',
          width: 70,
          formatter: (row: any) => {
            const level = row.level || 'Information'
            const displayLevel = LogLevelDisplayMap[level] || level
            const levelType = LogLevelTypeMap[level] || 'info'
            return h(
              ElTag,
              {
                type: levelType as 'primary' | 'success' | 'warning' | 'info' | 'danger',
                size: 'small'
              },
              () => displayLevel
            )
          }
        },
        {
          prop: 'statusCode',
          label: '状态码',
          width: 70,
          formatter: (row: any) => {
            const statusCode = row.statusCode
            return h(
              ElTag,
              {
                type: getStatusCodeType(statusCode),
                size: 'small'
              },
              () => statusCode?.toString() || '-'
            )
          }
        },
        {
          prop: 'requestMethod',
          label: '方法',
          width: 82,
          formatter: (row: any) => {
            const method = row.requestMethod || '-'
            return h(
              ElTag,
              {
                type: getMethodType(method),
                size: 'small'
              },
              () => method
            )
          }
        },
        {
          prop: 'requestPath',
          label: '请求路径',
          minWidth: 160,
          showOverflowTooltip: true,
          formatter: (row: any) =>
            h('span', { class: 'art-mono text-xs text-g-900' }, row.requestPath || '-')
        },
        {
          prop: 'userName',
          label: '用户',
          width: 112,
          showOverflowTooltip: true,
          formatter: (row: any) => row.userName || '-'
        },
        {
          prop: 'ipAddress',
          label: 'IP 地址',
          width: 148,
          showOverflowTooltip: true,
          formatter: (row: any) =>
            h(
              'span',
              { class: 'art-mono text-xs text-g-600 whitespace-nowrap' },
              row.ipAddress || '-'
            )
        },
        {
          prop: 'elapsed',
          label: '耗时',
          width: 82,
          align: 'right',
          formatter: (row: any) => {
            const elapsed = Math.round(row.elapsed || 0)
            const color =
              elapsed > 1000
                ? 'var(--el-color-danger)'
                : elapsed > 500
                  ? 'var(--el-color-warning)'
                  : 'var(--el-color-success)'
            return h(
              'span',
              { class: 'art-mono text-xs font-medium whitespace-nowrap', style: { color } },
              `${elapsed}ms`
            )
          }
        },
        {
          prop: 'message',
          label: '消息',
          minWidth: 260,
          showOverflowTooltip: true,
          formatter: (row: any) => row.message || '-'
        },
        {
          prop: 'operation',
          label: '详情',
          width: 72,
          align: 'right',
          fixed: 'right',
          formatter: (row: any) =>
            h('div', { class: 'flex justify-end', onClick: (e: Event) => e.stopPropagation() }, [
              h(ArtButtonTable, {
                type: 'view',
                onClick: () => showLogDetail(row)
              })
            ])
        }
      ]
    },
    transform: {
      responseAdapter: (response: any) => {
        return {
          records: Array.isArray(response?.data) ? response.data : [],
          total: response?.total || 0
        }
      }
    },
    hooks: {
      onError: (error) => {
        console.error('获取日志失败:', error)
      }
    }
  })

  const formatTimestamp = (timestamp: string | Date | undefined): string => {
    if (!timestamp) return '-'
    const date = new Date(timestamp)
    const mm = String(date.getMonth() + 1).padStart(2, '0')
    const dd = String(date.getDate()).padStart(2, '0')
    const hh = String(date.getHours()).padStart(2, '0')
    const mi = String(date.getMinutes()).padStart(2, '0')
    const ss = String(date.getSeconds()).padStart(2, '0')
    return `${mm}-${dd} ${hh}:${mi}:${ss}`
  }

  const applySearch = () => {
    Object.assign(searchParams, {
      level: searchForm.value.level || undefined,
      keyword: searchForm.value.keyword || undefined,
      requestPath: searchForm.value.requestPath || undefined,
      ipAddress: searchForm.value.ipAddress || undefined,
      statusCode: searchForm.value.statusCode
    })
    getData()
  }

  const pickLevel = (val: string) => {
    searchForm.value.level = searchForm.value.level === val ? undefined : val
    filterPopoverVisible.value = false
    applySearch()
  }

  const pickStatusCode = (code: number) => {
    searchForm.value.statusCode = searchForm.value.statusCode === code ? undefined : code
    filterPopoverVisible.value = false
    applySearch()
  }

  const applyPopoverFilters = () => {
    searchForm.value.requestPath = pathDraft.value || undefined
    searchForm.value.ipAddress = ipDraft.value || undefined
    filterPopoverVisible.value = false
    applySearch()
  }

  const clearField = (field: string) => {
    searchForm.value[field] = undefined
    if (field === 'requestPath') pathDraft.value = ''
    if (field === 'ipAddress') ipDraft.value = ''
    applySearch()
  }

  const resetAllFilters = () => {
    queryDate.value = getLocalToday()
    pathDraft.value = ''
    ipDraft.value = ''
    searchForm.value.level = undefined
    searchForm.value.keyword = undefined
    searchForm.value.requestPath = undefined
    searchForm.value.ipAddress = undefined
    searchForm.value.statusCode = undefined
    filterPopoverVisible.value = false
    resetSearchParams()
  }

  const showLogDetail = (row: SysLogItem) => {
    currentLogData.value = row
    detailVisible.value = true
  }
</script>

<style lang="scss" scoped>
  .log-page {
    :deep(.el-tag) {
      border-radius: 5px !important;
    }

    :deep(.el-table__row) {
      cursor: pointer;
    }
  }
</style>
