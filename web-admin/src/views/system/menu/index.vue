<!-- 菜单管理页面 -->
<template>
  <div class="menu-page art-full-height">
    <!-- 搜索栏 -->
    <ArtSearchBar
      v-model="formFilters"
      :items="formItems"
      :showExpand="false"
      @reset="handleReset"
      @search="handleSearch"
    />

    <ElCard class="art-table-card" shadow="never">
      <!-- 表格头部 -->
      <ArtTableHeader
        :showZebra="false"
        :loading="loading"
        v-model:columns="columnChecks"
        @refresh="handleRefresh"
      >
        <template #left>
          <ElSpace wrap>
            <ElButton type="primary" v-auth="'system:menu:add'" @click="handleAddMenu" v-ripple>
              <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
              添加菜单
            </ElButton>
            <ElButton @click="toggleExpand" v-ripple>
              {{ isExpanded ? '收起全部' : '展开全部' }}
            </ElButton>
          </ElSpace>
        </template>
      </ArtTableHeader>

      <ArtTable
        ref="tableRef"
        rowKey="id"
        :loading="loading"
        :columns="columns"
        :data="filteredTableData"
        :stripe="false"
        :tree-props="{ children: 'children', hasChildren: 'hasChildren' }"
        :default-expand-all="false"
      />

      <!-- 菜单弹窗 -->
      <MenuDialog
        v-model:visible="dialogVisible"
        :type="dialogType"
        :editData="editData"
        :parentMenu="currentParentMenu"
        :lockType="lockMenuType"
        @success="getMenuList"
      />
    </ElCard>
  </div>
</template>

<script setup lang="ts">
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import { useTableColumns } from '@/hooks/core/useTableColumns'
  import { useAuth } from '@/hooks/core/useAuth'
  import MenuDialog from './modules/menu-dialog.vue'
  import { fetchGetMenuTree, fetchDeleteMenu, fetchDeletePermission } from '@/api/system-manage'
  import { ElTag, ElMessageBox } from 'element-plus'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'Menus' })

  const { hasAuth } = useAuth()

  // 状态管理
  const loading = ref(false)
  const isExpanded = ref(false)
  const tableRef = ref()

  // 弹窗相关
  const dialogVisible = ref(false)
  const dialogType = ref<'menu' | 'button'>('menu')
  const editData = ref<any>(null)
  const currentParentMenu = ref<any>(null)
  const lockMenuType = ref(false)

  // 搜索相关
  const initialSearchState = {
    name: '',
    route: ''
  }

  const formFilters = reactive({ ...initialSearchState })
  const appliedFilters = reactive({ ...initialSearchState })

  const formItems = computed(() => [
    {
      label: '菜单名称',
      key: 'name',
      type: 'input',
      props: { clearable: true, placeholder: '请输入菜单名称' }
    },
    {
      label: '路由地址',
      key: 'route',
      type: 'input',
      props: { clearable: true, placeholder: '请输入路由地址' }
    }
  ])

  onMounted(() => {
    getMenuList()
  })

  const getMenuList = async (): Promise<void> => {
    loading.value = true

    try {
      const list = await fetchGetMenuTree()
      tableData.value = list
    } catch (error) {
      console.error('获取菜单失败:', error)
    } finally {
      loading.value = false
    }
  }

  const getMenuTypeTag = (row: any): 'primary' | 'success' | 'warning' | 'info' | 'danger' => {
    if (row.isPermission) return 'danger'
    if (row.children?.length) return 'info'
    if (row.type === '内嵌') return 'success'
    if (row.type === '外链') return 'warning'
    return 'primary'
  }

  const getMenuTypeText = (row: any): string => {
    if (row.isPermission) return '按钮'
    if (row.children?.length) return '目录'
    return row.type || '菜单'
  }

  // 表格列配置
  const { columnChecks, columns } = useTableColumns(() => [
    {
      prop: 'name',
      label: '菜单名称',
      minWidth: 150
    },
    {
      prop: 'type',
      label: '菜单类型',
      width: 96,
      formatter: (row: any) => {
        return h(ElTag, { size: 'small', type: getMenuTypeTag(row) }, () => getMenuTypeText(row))
      }
    },
    {
      prop: 'path',
      label: '路由',
      minWidth: 160,
      formatter: (row: any) => {
        if (row.isPermission) return ''
        const routeText = row.link || row.path || ''
        return routeText ? h('span', { class: 'art-mono text-xs text-g-700' }, routeText) : ''
      }
    },
    {
      prop: 'permissions',
      label: '权限标识',
      minWidth: 160,
      formatter: (row: any) => {
        if (row.isPermission) {
          return h('span', { class: 'art-mono text-xs text-g-700' }, row.code || '')
        }
        if (!row.permissions?.length) return ''
        return h('span', { class: 'text-xs text-g-500' }, `${row.permissions.length} 个权限标识`)
      }
    },
    {
      prop: 'updatedTime',
      label: '编辑时间',
      width: 165,
      formatter: (row: any) =>
        h(
          'span',
          { class: 'art-mono text-xs text-g-600' },
          formatDateTime(row.updatedTime || row.createdTime)
        )
    },
    {
      prop: 'isVisible',
      label: '状态',
      width: 88,
      formatter: (row: any) => {
        if (row.isPermission) return ''
        return h(ElTag, { size: 'small', type: row.isVisible ? 'success' : 'info' }, () =>
          row.isVisible ? '显示' : '隐藏'
        )
      }
    },
    {
      prop: 'operation',
      label: '操作',
      width: 160,
      align: 'right',
      formatter: (row: any) => {
        const buttonStyle = { style: 'text-align: right' }
        const buttons = []

        if (row.isPermission) {
          if (hasAuth('system:menu:edit')) {
            buttons.push(
              h(ArtButtonTable, {
                type: 'edit',
                onClick: () => handleEditAuth(row)
              })
            )
          }
          if (hasAuth('system:menu:delete')) {
            buttons.push(
              h(ArtButtonTable, {
                type: 'delete',
                onClick: () => handleDeleteAuth(row)
              })
            )
          }
          return h('div', buttonStyle, buttons)
        }

        if (hasAuth('system:menu:add')) {
          buttons.push(
            h(ArtButtonTable, {
              type: 'add',
              onClick: () => handleAddAuth(row),
              title: '新增子项或权限'
            })
          )
        }
        if (hasAuth('system:menu:edit')) {
          buttons.push(
            h(ArtButtonTable, {
              type: 'edit',
              onClick: () => handleEditMenu(row)
            })
          )
        }
        if (hasAuth('system:menu:delete')) {
          buttons.push(
            h(ArtButtonTable, {
              type: 'delete',
              onClick: () => handleDeleteMenu(row)
            })
          )
        }
        return h('div', buttonStyle, buttons)
      }
    }
  ])

  const tableData = ref<any[]>([])

  const handleReset = (): void => {
    Object.assign(formFilters, { ...initialSearchState })
    Object.assign(appliedFilters, { ...initialSearchState })
    getMenuList()
  }

  const handleSearch = (): void => {
    Object.assign(appliedFilters, { ...formFilters })
    getMenuList()
  }

  const handleRefresh = (): void => {
    getMenuList()
  }

  const deepClone = <T,>(obj: T): T => {
    if (obj === null || typeof obj !== 'object') return obj
    if (obj instanceof Date) return new Date(obj) as T
    if (Array.isArray(obj)) return obj.map((item) => deepClone(item)) as T

    const cloned = {} as T
    for (const key in obj) {
      if (Object.prototype.hasOwnProperty.call(obj, key)) {
        cloned[key] = deepClone(obj[key])
      }
    }
    return cloned
  }

  const convertPermissionsToChildren = (items: any[]): any[] => {
    return items.map((item) => {
      const clonedItem = deepClone(item)

      if (clonedItem.children?.length) {
        clonedItem.children = convertPermissionsToChildren(clonedItem.children)
      }

      if (item.permissions?.length) {
        const permChildren = item.permissions.map((perm: any) => ({
          id: perm.id,
          name: perm.name,
          code: perm.code,
          isPermission: true,
          menuId: item.id
        }))

        clonedItem.children = clonedItem.children?.length
          ? [...clonedItem.children, ...permChildren]
          : permChildren
      }

      return clonedItem
    })
  }

  const searchMenu = (items: any[]): any[] => {
    const results: any[] = []

    for (const item of items) {
      const searchName = appliedFilters.name?.toLowerCase().trim() || ''
      const searchRoute = appliedFilters.route?.toLowerCase().trim() || ''
      const menuTitle = (item.name || '').toLowerCase()
      const menuPath = (item.path || '').toLowerCase()
      const nameMatch = !searchName || menuTitle.includes(searchName)
      const routeMatch = !searchRoute || menuPath.includes(searchRoute)

      if (item.children?.length) {
        const matchedChildren = searchMenu(item.children)
        if (matchedChildren.length > 0) {
          const clonedItem = deepClone(item)
          clonedItem.children = matchedChildren
          results.push(clonedItem)
          continue
        }
      }

      if (nameMatch && routeMatch) {
        results.push(deepClone(item))
      }
    }

    return results
  }

  const filteredTableData = computed(() => {
    const searchedData = searchMenu(tableData.value)
    return convertPermissionsToChildren(searchedData)
  })

  const handleAddMenu = (): void => {
    dialogType.value = 'menu'
    editData.value = null
    currentParentMenu.value = null
    lockMenuType.value = true
    dialogVisible.value = true
  }

  const handleAddAuth = (row: any): void => {
    const isTopLevelMenu = !row.parentId
    dialogType.value = isTopLevelMenu ? 'menu' : 'button'
    editData.value = null
    currentParentMenu.value = row
    lockMenuType.value = false
    dialogVisible.value = true
  }

  const handleEditMenu = (row: any): void => {
    dialogType.value = 'menu'
    editData.value = row
    currentParentMenu.value = null
    lockMenuType.value = true
    dialogVisible.value = true
  }

  const handleEditAuth = (row: any): void => {
    dialogType.value = 'button'
    editData.value = row
    currentParentMenu.value = null
    lockMenuType.value = false
    dialogVisible.value = true
  }

  const handleDeleteMenu = async (row: any): Promise<void> => {
    try {
      await ElMessageBox.confirm('确定要删除该菜单吗？删除后无法恢复', '提示', {
        confirmButtonText: '确定',
        cancelButtonText: '取消',
        type: 'warning'
      })
      await fetchDeleteMenu(row.id)
      ElMessage.success('删除成功')
      getMenuList()
    } catch (error) {
      if (error !== 'cancel') {
        console.error('删除失败:', error)
      }
    }
  }

  const handleDeleteAuth = async (row: any): Promise<void> => {
    try {
      await ElMessageBox.confirm('确定要删除该权限吗？删除后无法恢复', '提示', {
        confirmButtonText: '确定',
        cancelButtonText: '取消',
        type: 'warning'
      })
      await fetchDeletePermission(row.id)
      ElMessage.success('删除成功')
      getMenuList()
    } catch (error) {
      if (error !== 'cancel') {
        console.error('删除失败:', error)
      }
    }
  }

  const toggleExpand = (): void => {
    isExpanded.value = !isExpanded.value
    nextTick(() => {
      if (tableRef.value?.elTableRef && filteredTableData.value) {
        const processRows = (rows: any[]) => {
          rows.forEach((row) => {
            if (row.children?.length) {
              tableRef.value.elTableRef.toggleRowExpansion(row, isExpanded.value)
              processRows(row.children)
            }
          })
        }
        processRows(filteredTableData.value)
      }
    })
  }
</script>
