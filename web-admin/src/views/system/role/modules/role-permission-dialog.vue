<!-- 角色菜单权限抽屉（右侧贴边全高 Inspector 抽屉） -->
<template>
  <ElDrawer
    v-model="visible"
    direction="rtl"
    size="460px"
    :close-on-click-modal="true"
    :close-on-press-escape="true"
    @closed="handleClosed"
  >
    <template #header>
      <div class="flex flex-col gap-1">
        <div class="flex-c gap-2">
          <span class="text-[15px] font-semibold text-g-900">菜单与按钮权限</span>
          <ElTag v-if="roleData?.name" size="small" type="info" effect="plain">
            {{ roleData.name }}
          </ElTag>
        </div>
        <span v-if="roleData?.code" class="art-mono text-xs text-g-500">
          ROLE · {{ roleData.code }}
        </span>
      </div>
    </template>

    <div class="perm-drawer-body">
      <div class="perm-toolbar">
        <span class="text-xs text-g-500">勾选页面与操作按钮权限，保存后立即对角色生效</span>
        <div class="flex-c gap-2">
          <button type="button" class="perm-mini-btn" @click="toggleExpandAll">
            {{ isExpandAll ? '全部收起' : '全部展开' }}
          </button>
          <button type="button" class="perm-mini-btn" @click="toggleSelectAll">
            {{ isSelectAll ? '取消全选' : '全部选择' }}
          </button>
        </div>
      </div>

      <ElScrollbar class="perm-tree-scroll">
        <ElTree
          ref="treeRef"
          :data="processedMenuList"
          show-checkbox
          node-key="id"
          :default-expand-all="isExpandAll"
          :default-checked-keys="checkedKeys"
          :props="defaultProps"
          @check="handleTreeCheck"
        >
          <template #default="{ data }">
            <div class="flex-c gap-2 text-[13px]">
              <span v-if="data.isAuth" class="perm-node-badge">按钮</span>
              <span :class="data.isAuth ? 'text-g-700' : 'text-g-900 font-medium'">
                {{ data.isAuth ? data.label : data.name || data.label }}
              </span>
              <span v-if="data.isAuth && data.code" class="art-mono text-[11px] text-g-500">
                {{ data.code }}
              </span>
            </div>
          </template>
        </ElTree>
      </ElScrollbar>
    </div>

    <template #footer>
      <div class="flex justify-end gap-2">
        <ElButton @click="handleClose">取消</ElButton>
        <ElButton type="primary" :loading="submitLoading" @click="savePermission">
          保存权限
        </ElButton>
      </div>
    </template>
  </ElDrawer>
</template>

<script setup lang="ts">
  import { fetchGetMenuTree, fetchUpdateRole } from '@/api/system-manage'

  interface Props {
    modelValue: boolean
    roleData?: any
  }

  interface Emits {
    (e: 'update:modelValue', value: boolean): void
    (e: 'success'): void
  }

  const props = withDefaults(defineProps<Props>(), {
    modelValue: false,
    roleData: undefined
  })

  const emit = defineEmits<Emits>()

  const treeRef = ref()
  const isExpandAll = ref(true)
  const isSelectAll = ref(false)
  const submitLoading = ref(false)
  const menuList = ref<any[]>([])
  const checkedKeys = ref<string[]>([])

  const visible = computed({
    get: () => props.modelValue,
    set: (value) => emit('update:modelValue', value)
  })

  interface MenuNode {
    id?: string
    name?: string
    label?: string
    permissions?: any[]
    children?: MenuNode[]
    [key: string]: any
  }

  const processedMenuList = computed(() => {
    const processNode = (node: MenuNode): MenuNode => {
      const processed = { ...node }

      if (node.permissions?.length) {
        const authNodes = node.permissions.map((perm: any) => ({
          id: perm.id,
          label: perm.name,
          code: perm.code,
          isAuth: true
        }))

        processed.children = processed.children ? [...processed.children, ...authNodes] : authNodes
      }

      if (processed.children) {
        processed.children = processed.children.map(processNode)
      }

      return processed
    }

    return menuList.value.map(processNode)
  })

  const defaultProps = {
    children: 'children',
    label: (data: any) => data.name || data.label || ''
  }

  const loadMenuTree = async () => {
    try {
      menuList.value = await fetchGetMenuTree()
    } catch (error) {
      console.error('获取菜单树失败:', error)
    }
  }

  const syncRoleCheckedKeys = () => {
    if (!props.roleData) return
    const menuIds = props.roleData.menuIds || []
    const permissionIds = props.roleData.permissionIds || []

    nextTick(() => {
      const tree = treeRef.value
      if (!tree) return

      const allKeys = [...menuIds, ...permissionIds]
      const leafKeys = allKeys.filter((key) => {
        const node = tree.getNode(key)
        return node && (!node.childNodes || node.childNodes.length === 0)
      })

      tree.setCheckedKeys(leafKeys)
      handleTreeCheck()
    })
  }

  watch(
    () => props.modelValue,
    async (newVal) => {
      if (newVal) {
        if (menuList.value.length > 0) {
          syncRoleCheckedKeys()
        }
        await loadMenuTree()
        if (visible.value) {
          syncRoleCheckedKeys()
        }
      }
    }
  )

  const handleClose = () => {
    visible.value = false
  }

  const handleClosed = () => {
    checkedKeys.value = []
    treeRef.value?.setCheckedKeys([])
  }

  const savePermission = async () => {
    if (!props.roleData) return

    submitLoading.value = true
    try {
      const tree = treeRef.value
      if (!tree) return

      const checkedNodes = tree.getCheckedNodes()
      const halfCheckedNodes = tree.getHalfCheckedNodes()
      const allNodes = [...checkedNodes, ...halfCheckedNodes]

      const menuIds: string[] = []
      const permissionIds: string[] = []

      allNodes.forEach((node: any) => {
        if (node.isAuth) {
          permissionIds.push(node.id)
        } else {
          menuIds.push(node.id)
        }
      })

      await fetchUpdateRole({
        id: props.roleData.id,
        menuIds,
        permissionIds
      })

      ElMessage.success('权限保存成功')
      emit('success')
      handleClose()
    } catch (error) {
      console.error('保存权限失败:', error)
    } finally {
      submitLoading.value = false
    }
  }

  const toggleExpandAll = () => {
    const tree = treeRef.value
    if (!tree) return

    const nodes = tree.store.nodesMap
    Object.values(nodes).forEach((node: any) => {
      node.expanded = !isExpandAll.value
    })

    isExpandAll.value = !isExpandAll.value
  }

  const toggleSelectAll = () => {
    const tree = treeRef.value
    if (!tree) return

    if (!isSelectAll.value) {
      const allKeys = getAllNodeKeys(processedMenuList.value)
      tree.setCheckedKeys(allKeys)
    } else {
      tree.setCheckedKeys([])
    }

    isSelectAll.value = !isSelectAll.value
  }

  const getAllNodeKeys = (nodes: MenuNode[]): string[] => {
    const keys: string[] = []
    const traverse = (nodeList: MenuNode[]): void => {
      nodeList.forEach((node) => {
        if (node.id) keys.push(node.id)
        if (node.children?.length) traverse(node.children)
      })
    }
    traverse(nodes)
    return keys
  }

  const handleTreeCheck = () => {
    const tree = treeRef.value
    if (!tree) return

    const keys = tree.getCheckedKeys()
    const allKeys = getAllNodeKeys(processedMenuList.value)

    isSelectAll.value = keys.length === allKeys.length && allKeys.length > 0
  }

  onMounted(() => {
    void loadMenuTree()
  })
</script>

<style lang="scss" scoped>
  .perm-drawer-body {
    display: flex;
    flex-direction: column;
    height: 100%;
  }

  .perm-toolbar {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    align-items: center;
    justify-content: space-between;
    padding-bottom: 12px;
    margin-bottom: 12px;
    border-bottom: 1px solid var(--art-card-border);
  }

  .perm-mini-btn {
    padding: 4px 8px;
    font-size: 12px;
    color: var(--art-gray-700);
    cursor: pointer;
    background: transparent;
    border: 1px solid var(--art-card-border);
    border-radius: 6px;
    outline: none;
    transition: all 0.14s ease;

    &:hover {
      color: var(--art-gray-900);
      background: var(--art-hover-color);
      border-color: var(--default-border-dashed);
    }
  }

  .perm-tree-scroll {
    flex: 1;
    min-height: 0;
  }

  .perm-node-badge {
    padding: 1px 6px;
    font-size: 10.5px;
    font-weight: 550;
    color: var(--theme-color);
    background: var(--art-el-active-color);
    border-radius: 4px;
  }
</style>
