<!-- 角色管理页面（Obsidian Precision · 全幅无框 + 按需筛选 + 权限右侧抽屉） -->
<template>
  <div class="role-page obs-list-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">角色管理</h1>
        <p class="obs-list-sub">配置角色分组与细粒度菜单/按钮权限（权限配置从右侧抽屉展开）。</p>
      </div>
      <div class="flex-c gap-2">
        <ElButton type="primary" @click="showDialog('add')" v-ripple v-auth="'system:role:add'">
          <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
          新增角色
        </ElButton>
      </div>
    </header>

    <div class="obs-filter-bar">
      <div class="obs-filter-left">
        <ElInput
          v-model.trim="searchForm.name"
          placeholder="按角色名称搜索…"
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
                角色状态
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
                角色编码
              </div>
              <ElInput
                v-model.trim="codeDraft"
                placeholder="如：ADMIN"
                clearable
                @keyup.enter="applyCodeFilter"
                @clear="clearCodeFilter"
              />
            </div>

            <div class="flex justify-end gap-2 pt-1 border-t border-[var(--art-card-border)]">
              <ElButton size="small" @click="resetAllFilters">重置</ElButton>
              <ElButton size="small" type="primary" @click="applyCodeFilter">应用</ElButton>
            </div>
          </div>
        </ElPopover>

        <span v-if="searchForm.status !== undefined" class="obs-filter-chip">
          状态: {{ getEnumLabel(statusOptions, searchForm.status) }}
          <button type="button" class="obs-filter-chip-close" @click="clearStatusFilter">×</button>
        </span>
        <span v-if="searchForm.code" class="obs-filter-chip">
          编码: {{ searchForm.code }}
          <button type="button" class="obs-filter-chip-close" @click="clearCodeFilter">×</button>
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
      :data="data"
      :columns="columns"
      :pagination="pagination"
      @pagination:size-change="handleSizeChange"
      @pagination:current-change="handleCurrentChange"
    />

    <!-- 角色新增/编辑居中弹窗 -->
    <RoleEditDialog
      v-model="dialogVisible"
      :dialog-type="dialogType"
      :role-data="currentRoleData"
      @success="refreshData"
    />

    <!-- 菜单权限右侧全高抽屉 -->
    <RolePermissionDialog
      v-model="permissionDialog"
      :role-data="currentRoleData"
      @success="handlePermissionSuccess"
    />
  </div>
</template>

<script setup lang="ts">
  import { ButtonMoreItem } from '@/components/core/forms/art-button-more/index.vue'
  import { useTable } from '@/hooks/core/useTable'
  import { fetchGetRoleList, fetchDeleteRole } from '@/api/system-manage'
  import ArtButtonMore from '@/components/core/forms/art-button-more/index.vue'
  import RoleEditDialog from './modules/role-edit-dialog.vue'
  import RolePermissionDialog from './modules/role-permission-dialog.vue'
  import { ElMessage, ElTag, ElMessageBox } from 'element-plus'
  import { getEnumLabel, getEnumOptions, type EnumOption } from '@/utils/dict'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'Role' })

  const statusOptions = ref<EnumOption[]>([])
  const filterPopoverVisible = ref(false)
  const codeDraft = ref('')

  const searchForm = ref<Record<string, any>>({
    name: undefined,
    code: undefined,
    status: undefined
  })

  const dialogVisible = ref(false)
  const permissionDialog = ref(false)
  const currentRoleData = ref<Api.SystemManage.RoleListItem | undefined>(undefined)

  const getStatusConfig = (status: number) => {
    const label = getEnumLabel(statusOptions.value, status)
    const typeMap: Record<number, 'success' | 'danger' | 'info'> = {
      1: 'success',
      0: 'danger'
    }
    return { type: typeMap[status] || 'info', text: label }
  }

  const {
    columns,
    data: tableData,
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
      apiFn: fetchGetRoleList,
      apiParams: {
        ...searchForm.value
      },
      columnsFactory: () => [
        {
          prop: 'name',
          label: '角色名称',
          minWidth: 150,
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h('span', { class: 'font-medium text-g-900' }, row.name)
        },
        {
          prop: 'code',
          label: '角色编码',
          minWidth: 150,
          showOverflowTooltip: true,
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h('span', { class: 'art-mono text-xs text-g-700 whitespace-nowrap' }, row.code)
        },
        {
          prop: 'description',
          label: '角色描述',
          minWidth: 200,
          showOverflowTooltip: true
        },
        {
          prop: 'status',
          label: '角色状态',
          width: 100,
          formatter: (row: Api.SystemManage.RoleListItem) => {
            const statusConfig = getStatusConfig(row.status)
            return h(ElTag, { size: 'small', type: statusConfig.type }, () => statusConfig.text)
          }
        },
        {
          prop: 'createdTime',
          label: '创建日期',
          width: 170,
          sortable: true,
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h(
              'span',
              { class: 'art-mono text-xs text-g-600 whitespace-nowrap' },
              formatDateTime(row.createdTime)
            )
        },
        {
          prop: 'operation',
          label: '操作',
          width: 84,
          align: 'right',
          fixed: 'right',
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h('div', { class: 'flex justify-end' }, [
              h(ArtButtonMore, {
                list: [
                  {
                    key: 'permission',
                    label: '菜单权限',
                    icon: 'ri:shield-keyhole-line',
                    auth: 'system:role:edit'
                  },
                  {
                    key: 'edit',
                    label: '编辑角色',
                    icon: 'ri:edit-2-line',
                    auth: 'system:role:edit'
                  },
                  {
                    key: 'delete',
                    label: '删除角色',
                    icon: 'ri:delete-bin-4-line',
                    color: '#ef4444',
                    auth: 'system:role:delete'
                  }
                ],
                onClick: (item: ButtonMoreItem) => buttonMoreClick(item, row)
              })
            ])
        }
      ]
    }
  })

  const data = computed(() => tableData.value as Record<string, any>[])
  const dialogType = ref<'add' | 'edit'>('add')

  const applySearch = () => {
    Object.assign(searchParams, {
      name: searchForm.value.name || undefined,
      code: searchForm.value.code || undefined,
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

  const applyCodeFilter = () => {
    searchForm.value.code = codeDraft.value || undefined
    filterPopoverVisible.value = false
    applySearch()
  }

  const clearCodeFilter = () => {
    codeDraft.value = ''
    searchForm.value.code = undefined
    applySearch()
  }

  const resetAllFilters = () => {
    codeDraft.value = ''
    searchForm.value.name = undefined
    searchForm.value.code = undefined
    searchForm.value.status = undefined
    filterPopoverVisible.value = false
    resetSearchParams()
  }

  const showDialog = (type: 'add' | 'edit', row?: Api.SystemManage.RoleListItem) => {
    dialogVisible.value = true
    dialogType.value = type
    currentRoleData.value = row
  }

  const buttonMoreClick = (item: ButtonMoreItem, row: Api.SystemManage.RoleListItem) => {
    switch (item.key) {
      case 'permission':
        showPermissionDialog(row)
        break
      case 'edit':
        showDialog('edit', row)
        break
      case 'delete':
        deleteRole(row)
        break
    }
  }

  const showPermissionDialog = (row?: Api.SystemManage.RoleListItem) => {
    permissionDialog.value = true
    currentRoleData.value = row
  }

  const handlePermissionSuccess = async () => {
    await refreshData()
    currentRoleData.value = undefined
  }

  const deleteRole = (row: Api.SystemManage.RoleListItem) => {
    ElMessageBox.confirm(`确定删除角色"${row.name}"吗？此操作不可恢复！`, '删除确认', {
      confirmButtonText: '确定',
      cancelButtonText: '取消',
      type: 'warning'
    })
      .then(async () => {
        try {
          await fetchDeleteRole(row.id)
          ElMessage.success('删除成功')
          refreshData()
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
