<!-- 菜单管理页面（Code-First 编排视图：路由与权限编码由代码声明同步，后台仅编排展示与位置） -->
<template>
  <div class="menu-page obs-list-page">
    <header class="obs-list-head">
      <div>
        <h1 class="obs-list-title">菜单管理</h1>
        <p class="obs-list-sub">
          内置路由与按钮权限由后端代码声明并自动同步；此处负责编排名称、图标、分组位置、排序与可见性。
        </p>
      </div>
      <div class="flex-c gap-2">
        <ElButton @click="toggleExpand">
          <ArtSvgIcon
            :icon="isExpanded ? 'ri:collapse-vertical-line' : 'ri:expand-vertical-line'"
            class="mr-1 text-sm"
          />
          {{ isExpanded ? '收起全部' : '展开全部' }}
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
      :default-expand-all="true"
    />

    <!-- 菜单编排居中弹窗 -->
    <MenuDialog
      v-model:visible="dialogVisible"
      :editData="editData"
      :menuTree="tableData"
      @success="handleSaved"
    />
  </div>
</template>

<script setup lang="ts">
  import ArtButtonTable from '@/components/core/forms/art-button-table/index.vue'
  import ArtSvgIcon from '@/components/core/base/art-svg-icon/index.vue'
  import { useTableColumns } from '@/hooks/core/useTableColumns'
  import { useAuth } from '@/hooks/core/useAuth'
  import MenuDialog from './modules/menu-dialog.vue'
  import { fetchGetMenuTree } from '@/api/system-manage'
  import { ElTag } from 'element-plus'

  defineOptions({ name: 'Menus' })

  const { hasAuth } = useAuth()

  const loading = ref(false)
  const isExpanded = ref(true)
  const tableRef = ref()
  const keyword = ref('')

  const dialogVisible = ref(false)
  const editData = ref<Api.SystemManage.MenuTreeItem | null>(null)
  const tableData = ref<Api.SystemManage.MenuTreeItem[]>([])

  onMounted(() => {
    void getMenuList()
  })

  const getMenuList = async (): Promise<void> => {
    loading.value = true
    try {
      tableData.value = await fetchGetMenuTree()
    } catch (error) {
      console.error('获取菜单失败:', error)
    } finally {
      loading.value = false
    }
  }

  const getMenuTypeTag = (row: any): 'primary' | 'success' | 'warning' | 'info' | 'danger' => {
    if (row.isPermission) return 'warning'
    if (row.children?.some((c: any) => !c.isPermission)) return 'info'
    return 'primary'
  }

  const getMenuTypeText = (row: any): string => {
    if (row.isPermission) return '按钮权限'
    if (row.children?.some((c: any) => !c.isPermission)) return '目录'
    return '页面'
  }

  const { columns } = useTableColumns(() => [
    {
      prop: 'name',
      label: '菜单名称',
      minWidth: 200,
      formatter: (row: any) => {
        if (row.isPermission) {
          return h('span', { class: 'text-g-600 text-xs' }, row.name)
        }
        return h('span', { class: 'inline-flex items-center gap-2 font-medium text-g-900' }, [
          row.icon ? h(ArtSvgIcon, { icon: row.icon, class: 'text-sm text-g-500 shrink-0' }) : null,
          h('span', row.name)
        ])
      }
    },
    {
      prop: 'type',
      label: '类型',
      width: 96,
      formatter: (row: any) =>
        h(ElTag, { size: 'small', type: getMenuTypeTag(row) }, () => getMenuTypeText(row))
    },
    {
      prop: 'sort',
      label: '排序',
      width: 72,
      formatter: (row: any) =>
        h('span', { class: 'art-mono text-xs text-g-600' }, row.isPermission ? '-' : String(row.sort ?? 0))
    },
    {
      prop: 'path',
      label: '路由地址',
      minWidth: 180,
      showOverflowTooltip: true,
      formatter: (row: any) => {
        if (row.isPermission) return h('span', { class: 'text-xs text-g-400' }, '-')
        return h('span', { class: 'art-mono text-xs text-g-700' }, row.path || '-')
      }
    },
    {
      prop: 'code',
      label: '权限编码',
      minWidth: 180,
      showOverflowTooltip: true,
      formatter: (row: any) =>
        h(
          'span',
          { class: row.isPermission ? 'art-mono text-xs text-theme' : 'art-mono text-xs text-g-600' },
          row.code || '-'
        )
    },
    {
      prop: 'isVisible',
      label: '侧栏可见',
      width: 92,
      formatter: (row: any) => {
        if (row.isPermission) return h('span', { class: 'text-xs text-g-400' }, '-')
        return h(ElTag, { size: 'small', type: row.isVisible ? 'success' : 'info' }, () =>
          row.isVisible ? '显示' : '隐藏'
        )
      }
    },
    {
      prop: 'operation',
      label: '操作',
      width: 100,
      align: 'right',
      formatter: (row: any) => {
        if (row.isPermission) {
          return h('span', { class: 'text-xs text-g-500' }, '代码托管')
        }
        if (!hasAuth('system:menu:edit')) return null
        return h('div', { class: 'flex justify-end' }, [
          h(ArtButtonTable, {
            type: 'edit',
            title: '编排菜单',
            onClick: () => handleEditMenu(row)
          })
        ])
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
          id: `perm-${perm.id}`,
          name: perm.name,
          code: perm.code,
          sort: perm.sort,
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
      const permMatch = (item.permissions || []).some(
        (p: any) =>
          (p.name || '').toLowerCase().includes(q) || (p.code || '').toLowerCase().includes(q)
      )
      const selfMatch =
        (item.name || '').toLowerCase().includes(q) ||
        (item.path || '').toLowerCase().includes(q) ||
        (item.code || '').toLowerCase().includes(q) ||
        permMatch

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

  const handleEditMenu = (row: Api.SystemManage.MenuTreeItem): void => {
    editData.value = row
    dialogVisible.value = true
  }

  const handleSaved = async (): Promise<void> => {
    await getMenuList()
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
