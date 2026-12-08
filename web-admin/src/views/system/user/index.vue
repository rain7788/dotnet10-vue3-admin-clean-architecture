<!-- 用户管理页面 -->
<template>
  <div class="user-page art-full-height">
    <!-- 搜索栏 -->
    <UserSearch v-model="searchForm" @search="handleSearch" @reset="handleResetSearch"></UserSearch>

    <ElCard class="art-table-card" shadow="never">
      <!-- 表格头部 -->
      <ArtTableHeader v-model:columns="columnChecks" :loading="loading" @refresh="refreshData">
        <template #left>
          <ElSpace wrap :size="12">
            <ElButton type="primary" @click="showDialog('add')" v-ripple v-auth="'system:user:add'">
              <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
              新增用户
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
        :data="data as Record<string, any>[]"
        :columns="columns"
        :pagination="pagination"
        @pagination:size-change="handleSizeChange"
        @pagination:current-change="handleCurrentChange"
      />

      <!-- 用户弹窗 -->
      <UserDialog
        v-model:visible="dialogVisible"
        :type="dialogType"
        :user-data="currentUserData"
        @success="refreshData"
      />
    </ElCard>
  </div>
</template>

<script setup lang="ts">
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import { useTable } from '@/hooks/core/useTable'
  import { fetchGetUserList, fetchDeleteUser } from '@/api/system-manage'
  import UserSearch from './modules/user-search.vue'
  import UserDialog from './modules/user-dialog.vue'
  import { ElTag, ElMessageBox } from 'element-plus'
  import { DialogType } from '@/types'
  import { getEnumOptions, getEnumLabel, type EnumOption } from '@/utils/dict'
  import { useAuth } from '@/hooks/core/useAuth'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'User' })

  const { hasAuth } = useAuth()

  // 弹窗相关
  const dialogType = ref<DialogType>('add')
  const dialogVisible = ref(false)
  const currentUserData = ref<Api.SystemManage.UserListItem | undefined>(undefined)

  // 搜索表单
  const searchForm = ref<Record<string, any>>({
    username: undefined,
    realName: undefined,
    status: undefined
  })

  // 状态枚举选项（从字典加载）
  const statusOptions = ref<EnumOption[]>([])
  const quickStatus = ref<string | number>('all')

  const segmentedOptions = computed(() => [
    { label: '全部', value: 'all' },
    ...statusOptions.value.map((opt) => ({ label: opt.label, value: opt.value }))
  ])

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
    columnChecks,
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
        { type: 'index', width: 60, label: '序号' },
        {
          prop: 'username',
          label: '用户名',
          minWidth: 130,
          formatter: (row: Api.SystemManage.UserListItem) =>
            h('span', { class: 'art-mono font-medium text-g-900' }, row.username)
        },
        {
          prop: 'realName',
          label: '姓名',
          minWidth: 120
        },
        {
          prop: 'roles',
          label: '角色',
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
            h('span', { class: 'art-mono text-xs text-g-600' }, formatDateTime(row.lastLoginTime))
        },
        {
          prop: 'createdTime',
          label: '创建日期',
          minWidth: 155,
          sortable: true,
          formatter: (row: Api.SystemManage.UserListItem) =>
            h('span', { class: 'art-mono text-xs text-g-600' }, formatDateTime(row.createdTime))
        },
        {
          prop: 'operation',
          label: '操作',
          width: 116,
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
            return h('div', buttons)
          }
        }
      ]
    }
  })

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
