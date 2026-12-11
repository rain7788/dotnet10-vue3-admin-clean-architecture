<!-- 用户管理页面（Obsidian Precision · 全幅无框 + 按需筛选） -->
<template>
  <div class="user-page obs-list-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">用户管理</h1>
        <p class="obs-list-sub">管理系统成员账号、角色授权与启用状态。</p>
      </div>
      <div class="flex-c gap-2">
        <ElButton type="primary" @click="showDialog('add')" v-ripple v-auth="'system:user:add'">
          <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
          新增用户
        </ElButton>
      </div>
    </header>

    <div class="obs-filter-bar">
      <div class="obs-filter-left">
        <ElInput
          v-model.trim="searchForm.username"
          placeholder="按用户名搜索…"
          clearable
          style="width: 220px"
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
          :width="260"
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
                账号状态
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="opt in statusOptions"
                  :key="opt.value"
                  type="button"
                  class="px-2.5 py-1 text-xs rounded-md border transition-colors cursor-pointer"
                  :class="
                    searchForm.status === opt.value
                      ? 'border-theme bg-el-active-color text-theme font-medium'
                      : 'border-[var(--art-card-border)] text-g-700 hover:bg-hover-color'
                  "
                  @click="pickStatus(opt.value)"
                >
                  {{ opt.label }}
                </button>
              </div>
            </div>

            <div>
              <div class="mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-g-500">
                真实姓名
              </div>
              <ElInput
                v-model.trim="realNameDraft"
                placeholder="输入姓名后回车"
                clearable
                @keyup.enter="applyRealNameFilter"
                @clear="clearRealNameFilter"
              />
            </div>

            <div class="flex justify-end gap-2 pt-1 border-t border-[var(--art-card-border)]">
              <ElButton size="small" @click="resetAllFilters">重置</ElButton>
              <ElButton size="small" type="primary" @click="applyRealNameFilter">应用</ElButton>
            </div>
          </div>
        </ElPopover>

        <!-- 按需呈现的已选筛选芯片 -->
        <span v-if="searchForm.status !== undefined" class="obs-filter-chip">
          状态: {{ getEnumLabel(statusOptions, searchForm.status) }}
          <button type="button" class="obs-filter-chip-close" @click="clearStatusFilter">×</button>
        </span>
        <span v-if="searchForm.realName" class="obs-filter-chip">
          姓名: {{ searchForm.realName }}
          <button type="button" class="obs-filter-chip-close" @click="clearRealNameFilter"
            >×</button
          >
        </span>
      </div>

      <div class="obs-filter-right">
        <span class="art-mono text-xs text-g-500">共 {{ pagination.total || 0 }} 条</span>
        <button type="button" class="obs-icon-refresh" title="刷新列表" @click="refreshData">
          <ArtSvgIcon icon="ri:refresh-line" :class="loading ? 'animate-spin' : ''" />
        </button>
      </div>
    </div>

    <!-- 全幅无框表格 -->
    <ArtTable
      :loading="loading"
      :data="data as Record<string, any>[]"
      :columns="columns"
      :pagination="pagination"
      @pagination:size-change="handleSizeChange"
      @pagination:current-change="handleCurrentChange"
    />

    <!-- 新增/编辑居中弹窗 -->
    <UserDialog
      v-model:visible="dialogVisible"
      :type="dialogType"
      :user-data="currentUserData"
      @success="refreshData"
    />
  </div>
</template>

<script setup lang="ts">
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import { useTable } from '@/hooks/core/useTable'
  import { fetchGetUserList, fetchDeleteUser } from '@/api/system-manage'
  import UserDialog from './modules/user-dialog.vue'
  import { ElMessage, ElTag, ElMessageBox } from 'element-plus'
  import { DialogType } from '@/types'
  import { getEnumOptions, getEnumLabel, type EnumOption } from '@/utils/dict'
  import { useAuth } from '@/hooks/core/useAuth'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'User' })

  const { hasAuth } = useAuth()

  const dialogType = ref<DialogType>('add')
  const dialogVisible = ref(false)
  const currentUserData = ref<Api.SystemManage.UserListItem | undefined>(undefined)

  const filterPopoverVisible = ref(false)
  const realNameDraft = ref('')

  const searchForm = ref<Record<string, any>>({
    username: undefined,
    realName: undefined,
    status: undefined
  })

  const statusOptions = ref<EnumOption[]>([])

  const getUserStatusConfig = (status: number) => {
    const label = getEnumLabel(statusOptions.value, status)
    const typeMap: Record<number, 'success' | 'danger' | 'info'> = {
      1: 'success',
      0: 'danger'
    }
    return { type: typeMap[status] || 'info', text: label }
  }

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
      apiFn: fetchGetUserList,
      apiParams: {
        ...searchForm.value
      },
      columnsFactory: () => [
        {
          prop: 'username',
          label: '成员',
          minWidth: 190,
          formatter: (row: Api.SystemManage.UserListItem) => {
            const initial = (row.realName || row.username || 'U').slice(0, 1).toUpperCase()
            return h('div', { class: 'flex items-center gap-2.5' }, [
              h(
                'div',
                {
                  class:
                    'size-7.5 rounded-full border border-[var(--art-card-border)] bg-[var(--art-surface-subtle)] flex items-center justify-center text-xs font-semibold text-g-700 shrink-0'
                },
                initial
              ),
              h('div', { class: 'min-w-0' }, [
                h(
                  'div',
                  { class: 'font-medium text-g-900 leading-tight truncate' },
                  row.realName || row.username
                ),
                h(
                  'div',
                  { class: 'art-mono text-[11.5px] text-g-500 leading-tight mt-0.5' },
                  `@${row.username}`
                )
              ])
            ])
          }
        },
        {
          prop: 'roles',
          label: '角色权限',
          minWidth: 160,
          formatter: (row: Api.SystemManage.UserListItem) => {
            if (!row.roleNames || row.roleNames.length === 0) {
              return h('span', { class: 'text-g-500 text-xs' }, '未分配')
            }
            return h(
              'div',
              { class: 'flex flex-wrap gap-1' },
              row.roleNames.map((name: string) =>
                h(ElTag, { size: 'small', type: 'info', effect: 'plain' }, () => name)
              )
            )
          }
        },
        {
          prop: 'isSuper',
          label: '超管',
          width: 82,
          formatter: (row: Api.SystemManage.UserListItem) => {
            return h(ElTag, { size: 'small', type: row.isSuper ? 'primary' : 'info' }, () =>
              row.isSuper ? '是' : '否'
            )
          }
        },
        {
          prop: 'status',
          label: '状态',
          width: 96,
          formatter: (row: Api.SystemManage.UserListItem) => {
            const statusConfig = getUserStatusConfig(row.status)
            return h(ElTag, { size: 'small', type: statusConfig.type }, () => statusConfig.text)
          }
        },
        {
          prop: 'lastLoginTime',
          label: '最后登录',
          minWidth: 155,
          formatter: (row: Api.SystemManage.UserListItem) =>
            h(
              'span',
              { class: 'art-mono text-xs text-g-600 whitespace-nowrap' },
              formatDateTime(row.lastLoginTime)
            )
        },
        {
          prop: 'createdTime',
          label: '创建日期',
          minWidth: 155,
          sortable: true,
          formatter: (row: Api.SystemManage.UserListItem) =>
            h(
              'span',
              { class: 'art-mono text-xs text-g-600 whitespace-nowrap' },
              formatDateTime(row.createdTime)
            )
        },
        {
          prop: 'operation',
          label: '操作',
          width: 112,
          align: 'right',
          fixed: 'right',
          formatter: (row: Api.SystemManage.UserListItem) => {
            const buttons = []
            if (hasAuth('system:user:edit')) {
              buttons.push(
                h(ArtButtonTable, {
                  type: 'edit',
                  onClick: () => showDialog('edit', row)
                })
              )
            }
            if (hasAuth('system:user:delete')) {
              buttons.push(
                h(ArtButtonTable, {
                  type: 'delete',
                  onClick: () => deleteUser(row)
                })
              )
            }
            return h('div', { class: 'flex justify-end' }, buttons)
          }
        }
      ]
    }
  })

  const applySearch = () => {
    Object.assign(searchParams, {
      username: searchForm.value.username || undefined,
      realName: searchForm.value.realName || undefined,
      status: searchForm.value.status
    })
    getData()
  }

  const pickStatus = (val: string | number) => {
    searchForm.value.status = searchForm.value.status === val ? undefined : Number(val)
    filterPopoverVisible.value = false
    applySearch()
  }

  const clearStatusFilter = () => {
    searchForm.value.status = undefined
    applySearch()
  }

  const applyRealNameFilter = () => {
    searchForm.value.realName = realNameDraft.value || undefined
    filterPopoverVisible.value = false
    applySearch()
  }

  const clearRealNameFilter = () => {
    realNameDraft.value = ''
    searchForm.value.realName = undefined
    applySearch()
  }

  const resetAllFilters = () => {
    realNameDraft.value = ''
    searchForm.value.username = undefined
    searchForm.value.realName = undefined
    searchForm.value.status = undefined
    filterPopoverVisible.value = false
    resetSearchParams()
  }

  const showDialog = (type: DialogType, row?: Api.SystemManage.UserListItem): void => {
    dialogType.value = type
    currentUserData.value = row
    nextTick(() => {
      dialogVisible.value = true
    })
  }

  const deleteUser = (row: Api.SystemManage.UserListItem): void => {
    ElMessageBox.confirm(`确定要删除用户"${row.username}"吗？`, '删除用户', {
      confirmButtonText: '确定',
      cancelButtonText: '取消',
      type: 'error'
    })
      .then(async () => {
        try {
          await fetchDeleteUser(row.userId)
          ElMessage.success('删除成功')
          getData()
        } catch (error) {
          console.error('删除失败:', error)
        }
      })
      .catch(() => {})
  }

  onMounted(async () => {
    statusOptions.value = await getEnumOptions('ActiveStatus')
  })
</script>
