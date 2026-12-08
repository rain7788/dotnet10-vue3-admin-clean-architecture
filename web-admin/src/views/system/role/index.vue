<!-- 角色管理页面 -->
<template>
  <div class="art-full-height">
    <RoleSearch
      v-show="showSearchBar"
      v-model="searchForm"
      @search="handleSearch"
      @reset="handleResetSearch"
    />

    <ElCard
      class="art-table-card"
      shadow="never"
      :style="{ 'margin-top': showSearchBar ? '12px' : '0' }"
    >
      <ArtTableHeader
        v-model:columns="columnChecks"
        v-model:showSearchBar="showSearchBar"
        :loading="loading"
        @refresh="refreshData"
      >
        <template #left>
          <ElSpace wrap :size="12">
            <ElButton type="primary" @click="showDialog('add')" v-ripple v-auth="'system:role:add'">
              <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
              新增角色
            </ElButton>
            <ElSegmented
              v-if="segmentedOptions.length > 1"
              v-model="quickStatus"
              :options="segmentedOptions"
              size="default"
              @change="handleQuickStatusChange"
            />
          </ElSpace>
        </template>
      </ArtTableHeader>

      <!-- 表格 -->
      <ArtTable
        :loading="loading"
        :data="data"
        :columns="columns"
        :pagination="pagination"
        @pagination:size-change="handleSizeChange"
        @pagination:current-change="handleCurrentChange"
      />
    </ElCard>

    <!-- 角色编辑弹窗 -->
    <RoleEditDialog
      v-model="dialogVisible"
      :dialog-type="dialogType"
      :role-data="currentRoleData"
      @success="refreshData"
    />

    <!-- 菜单权限弹窗 -->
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
  import RoleSearch from './modules/role-search.vue'
  import RoleEditDialog from './modules/role-edit-dialog.vue'
  import RolePermissionDialog from './modules/role-permission-dialog.vue'
  import { ElTag, ElMessageBox } from 'element-plus'
  import { getEnumLabel, getEnumOptions, type EnumOption } from '@/utils/dict'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'Role' })

  const statusOptions = ref<EnumOption[]>([])
  const quickStatus = ref<string | number>('all')

  const segmentedOptions = computed(() => [
    { label: '全部', value: 'all' },
    ...statusOptions.value.map((opt) => ({ label: opt.label, value: opt.value }))
  ])

  const searchForm = ref<Record<string, any>>({
    name: undefined,
    code: undefined,
    status: undefined
  })

  // 与用户、菜单、日志管理页面保持一致，默认展示搜索栏
  const showSearchBar = ref(true)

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
    columnChecks,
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
          type: 'index',
          label: '序号',
          width: 70
        },
        {
          prop: 'name',
          label: '角色名称',
          minWidth: 130
        },
        {
          prop: 'code',
          label: '角色编码',
          minWidth: 140,
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h('span', { class: 'art-mono text-xs text-g-700' }, row.code)
        },
        {
          prop: 'description',
          label: '角色描述',
          minWidth: 160,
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
            h('span', { class: 'art-mono text-xs text-g-600' }, formatDateTime(row.createdTime))
        },
        {
          prop: 'operation',
          label: '操作',
          width: 80,
          fixed: 'right',
          formatter: (row: Api.SystemManage.RoleListItem) =>
            h('div', [
              h(ArtButtonMore, {
                list: [
                  {
                    key: 'permission',
                    label: '菜单权限',
                    icon: 'ri:user-3-line',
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
                    color: '#f43f5e',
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

  const showDialog = (type: 'add' | 'edit', row?: Api.SystemManage.RoleListItem) => {
    dialogVisible.value = true
    dialogType.value = type
    currentRoleData.value = row
  }

  const handleSearch = (params: Record<string, any>) => {
    quickStatus.value = params.status ?? 'all'
    Object.assign(searchParams, params)
    getData()
  }

  const handleResetSearch = () => {
    quickStatus.value = 'all'
    resetSearchParams()
  }

  const handleQuickStatusChange = (val: string | number) => {
    const nextStatus = val === 'all' ? undefined : Number(val)
    searchForm.value.status = nextStatus
    Object.assign(searchParams, { ...searchForm.value, status: nextStatus })
    getData()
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
