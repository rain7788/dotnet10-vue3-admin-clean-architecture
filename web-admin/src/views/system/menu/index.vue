<!-- 菜单管理页面（Obsidian Precision · 全幅无框树形路由表） -->
<template>
  <div class="menu-page obs-list-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">菜单管理</h1>
        <p class="obs-list-sub">后端驱动的动态菜单树与按钮权限标识管理（sys_menu / sys_permission）。</p>
      </div>
      <div class="flex-c gap-2">
        <ElButton @click="toggleExpand">
          <ArtSvgIcon
            :icon="isExpanded ? 'ri:collapse-vertical-line' : 'ri:expand-vertical-line'"
            class="mr-1 text-sm"
          />
          {{ isExpanded ? '收起全部' : '展开全部' }}
        </ElButton>
        <ElButton type="primary" v-auth="'system:menu:add'" @click="handleAddMenu" v-ripple>
          <ArtSvgIcon icon="ri:add-line" class="mr-1 text-base" />
          添加菜单
        </ElButton>
      </div>
    </header>

    <div class="obs-filter-bar">
      <div class="obs-filter-left">
        <ElInput
          v-model.trim="keyword"
          placeholder="按菜单名称、路由或权限标识筛选…"
          clearable
          style="width: 260px"
        >
          <template #prefix>
            <ArtSvgIcon icon="ri:search-line" class="text-sm text-g-500" />
          </template>
        </ElInput>
      </div>

      <div class="obs-filter-right">
        <span class="art-mono text-xs text-g-500">
          {{ filteredTableData.length }} 个顶级分组
        </span>
        <button type="button" class="obs-icon-refresh" title="刷新菜单树" @click="getMenuList">
          <ArtSvgIcon icon="ri:refresh-line" :class="loading ? 'animate-spin' : ''" />
        </button>
      </div>
    </div>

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

    <!-- 新增/编辑居中弹窗 -->
    <MenuDialog
      v-model:visible="dialogVisible"
      :type="dialogType"
      :editData="editData"
      :parentMenu="currentParentMenu"
      :lockType="lockMenuType"
      @success="getMenuList"
    />
  </div>
</template>

<script setup lang="ts">
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import { useTableColumns } from '@/hooks/core/useTableColumns'
  import { useAuth } from '@/hooks/core/useAuth'
  import MenuDialog from './modules/menu-dialog.vue'
  import { fetchGetMenuTree, fetchDeleteMenu, fetchDeletePermission } from '@/api/system-manage'
  import { ElMessage, ElTag, ElMessageBox } from 'element-plus'
  import { formatDateTime } from '@/utils/format'

  defineOptions({ name: 'Menus' })

  const { hasAuth } = useAuth()

  const loading = ref(false)
  const isExpanded = ref(false)
  const tableRef = ref()
  const keyword = ref('')

  const dialogVisible = ref(false)
  const dialogType = ref<'menu' | 'button'>('menu')
  const editData = ref<any>(null)
  const currentParentMenu = ref<any>(null)
  const lockMenuType = ref(false)

  const tableData = ref<any[]>([])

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

  const { columns } = useTableColumns(() => [
    {
      prop: 'name',
      label: '菜单名称',
      minWidth: 180,
      formatter: (row: any) =>
        h('span', { class: row.isPermission ? 'text-g-700' : 'font-medium text-g-900' }, row.name)
    },
    {
      prop: 'type',
      label: '类型',
      width: 90,
      formatter: (row: any) => {
        return h(ElTag, { size: 'small', type: getMenuTypeTag(row) }, () => getMenuTypeText(row))
      }
    },
    {
      prop: 'path',
      label: '路由地址',
      minWidth: 180,
      formatter: (row: any) => {
        if (row.isPermission) return ''
        const routeText = row.link || row.path || ''
        return routeText ? h('span', { class: 'art-mono text-xs text-g-700' }, routeText) : ''
      }
    },
    {
      prop: 'permissions',
      label: '权限标识',
      minWidth: 180,
      formatter: (row: any) => {
        if (row.isPermission) {
          return h('span', { class: 'art-mono text-xs text-g-700' }, row.code || '')
        }
        if (!row.permissions?.length) return ''
        return h('span', { class: 'art-mono text-xs text-g-500' }, `${row.permissions.length} 项权限`)
      }
    },
    {
      prop: 'updatedTime',
      label: '更新时间',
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
      label: '可见性',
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
      width: 140,
      align: 'right',
      formatter: (row: any) => {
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
          return h('div', { class: 'flex justify-end' }, buttons)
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
        return h('div', { class: 'flex justify-end' }, buttons)
      }
    }
  ])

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
    const q = keyword.value.toLowerCase().trim()
    if (!q) return deepClone(items)

    const results: any[] = []
    for (const item of items) {
      const selfMatch =
        (item.name || '').toLowerCase().includes(q) ||
        (item.path || '').toLowerCase().includes(q) ||
        (item.code || '').toLowerCase().includes(q)

      if (item.children?.length) {
        const matchedChildren = searchMenu(item.children)
        if (matchedChildren.length > 0) {
          const clonedItem = deepClone(item)
          clonedItem.children = matchedChildren
          results.push(clonedItem)
          continue
        }
      }

      if (selfMatch) {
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
