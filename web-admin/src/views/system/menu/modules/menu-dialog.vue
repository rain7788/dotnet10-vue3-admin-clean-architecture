<!-- 菜单编排弹窗（只允许调整名称、分组位置、图标、排序与可见性；代码路由/编码只读展示） -->
<template>
  <ElDialog
    title="编排菜单"
    :model-value="visible"
    width="540px"
    align-center
    class="menu-dialog"
    @update:model-value="handleCancel"
    @closed="handleClosed"
  >
    <!-- 代码托管只读契约条 -->
    <div v-if="editData" class="menu-contract-box mb-5">
      <div class="contract-row">
        <span class="contract-key">权限编码</span>
        <span class="contract-val art-mono">{{ editData.code }}</span>
      </div>
      <div class="contract-row">
        <span class="contract-key">路由地址</span>
        <span class="contract-val art-mono">{{ editData.path || '-' }}</span>
      </div>
      <div class="contract-row">
        <span class="contract-key">组件路径</span>
        <span class="contract-val art-mono">{{ editData.component || '-' }}</span>
      </div>
    </div>

    <ElForm ref="formRef" :model="form" :rules="rules" label-width="84px">
      <ElFormItem label="菜单名称" prop="name">
        <ElInput v-model.trim="form.name" placeholder="输入显示名称" maxlength="20" />
      </ElFormItem>

      <ElFormItem label="所属分组" prop="parentId">
        <ElTreeSelect
          v-model="form.parentId"
          :data="parentOptions"
          node-key="id"
          :props="{ label: 'name', children: 'children', disabled: 'disabled' }"
          check-strictly
          clearable
          placeholder="留空则为顶级分组"
          style="width: 100%"
        />
      </ElFormItem>

      <div class="grid grid-cols-2 gap-4">
        <ElFormItem label="菜单图标" prop="icon">
          <ArtIconSelect v-model="form.icon" placeholder="选择图标" />
        </ElFormItem>

        <ElFormItem label="显示排序" prop="sort">
          <ElInputNumber
            v-model="form.sort"
            :min="0"
            :max="9999"
            controls-position="right"
            style="width: 100%"
          />
        </ElFormItem>
      </div>

      <ElFormItem label="文本徽章" prop="showTextBadge">
        <ElInput
          v-model.trim="form.showTextBadge"
          placeholder="可选，如：New、Beta"
          clearable
          maxlength="12"
        />
      </ElFormItem>

      <ElFormItem label="展示控制">
        <div class="flex flex-wrap gap-x-6 gap-y-2">
          <label class="flex-c gap-2 text-xs text-g-700 cursor-pointer">
            <ElSwitch v-model="form.isVisible" size="small" />
            <span>侧栏显示</span>
          </label>
          <label class="flex-c gap-2 text-xs text-g-700 cursor-pointer">
            <ElSwitch v-model="form.keepAlive" size="small" />
            <span>页面缓存</span>
          </label>
          <label class="flex-c gap-2 text-xs text-g-700 cursor-pointer">
            <ElSwitch v-model="form.fixedTab" size="small" />
            <span>固定标签</span>
          </label>
          <label class="flex-c gap-2 text-xs text-g-700 cursor-pointer">
            <ElSwitch v-model="form.showBadge" size="small" />
            <span>徽章圆点</span>
          </label>
        </div>
      </ElFormItem>
    </ElForm>

    <template #footer>
      <div class="flex justify-end gap-2">
        <ElButton @click="handleCancel">取 消</ElButton>
        <ElButton type="primary" :loading="submitLoading" @click="handleSubmit">保存编排</ElButton>
      </div>
    </template>
  </ElDialog>
</template>

<script setup lang="ts">
  import type { FormInstance, FormRules } from 'element-plus'
  import { ElMessage } from 'element-plus'
  import ArtIconSelect from '@/components/core/forms/art-icon-select/index.vue'
  import { fetchUpdateMenu } from '@/api/system-manage'

  interface Props {
    visible: boolean
    editData?: Api.SystemManage.MenuTreeItem | null
    menuTree?: Api.SystemManage.MenuTreeItem[]
  }

  interface Emits {
    (e: 'update:visible', value: boolean): void
    (e: 'success'): void
  }

  const props = withDefaults(defineProps<Props>(), {
    visible: false,
    editData: null,
    menuTree: () => []
  })

  const emit = defineEmits<Emits>()

  const formRef = ref<FormInstance>()
  const submitLoading = ref(false)

  const form = reactive({
    id: '',
    name: '',
    parentId: '' as string | null,
    icon: '',
    sort: 1,
    isVisible: true,
    keepAlive: true,
    fixedTab: false,
    showBadge: false,
    showTextBadge: ''
  })

  const rules: FormRules = {
    name: [
      { required: true, message: '请输入菜单名称', trigger: 'blur' },
      { min: 1, max: 20, message: '长度在 1 到 20 个字符', trigger: 'blur' }
    ]
  }

  interface ParentTreeOption {
    id: string
    name: string
    disabled?: boolean
    children?: ParentTreeOption[]
  }

  // 构建可选父级菜单树，禁用当前节点及其所有子孙节点，防止成环
  const buildParentOptions = (
    nodes: Api.SystemManage.MenuTreeItem[],
    blockedId: string,
    ancestorBlocked = false
  ): ParentTreeOption[] => {
    return nodes.map((node) => {
      const isBlocked = ancestorBlocked || node.id === blockedId
      return {
        id: node.id,
        name: node.name,
        disabled: isBlocked,
        children: node.children?.length
          ? buildParentOptions(node.children, blockedId, isBlocked)
          : undefined
      }
    })
  }

  const parentOptions = computed<ParentTreeOption[]>(() =>
    buildParentOptions(props.menuTree || [], form.id)
  )

  const loadFormData = (): void => {
    const row = props.editData
    if (!row) return
    form.id = row.id
    form.name = row.name || ''
    form.parentId = row.parentId || null
    form.icon = row.icon || ''
    form.sort = row.sort ?? 1
    form.isVisible = row.isVisible ?? true
    form.keepAlive = row.keepAlive ?? true
    form.fixedTab = row.fixedTab ?? false
    form.showBadge = row.showBadge ?? false
    form.showTextBadge = row.showTextBadge || ''
  }

  const handleSubmit = async (): Promise<void> => {
    if (!formRef.value || submitLoading.value || !form.id) return

    try {
      await formRef.value.validate()
    } catch {
      return
    }

    submitLoading.value = true
    try {
      await fetchUpdateMenu({
        id: form.id,
        name: form.name,
        parentId: form.parentId || null,
        updateParent: true,
        icon: form.icon,
        sort: form.sort,
        isVisible: form.isVisible,
        keepAlive: form.keepAlive,
        fixedTab: form.fixedTab,
        showBadge: form.showBadge,
        showTextBadge: form.showTextBadge
      })
      ElMessage.success('菜单编排已保存，刷新后生效到左侧导航')
      emit('success')
      handleCancel()
    } catch (error) {
      console.error('保存菜单编排失败:', error)
    } finally {
      submitLoading.value = false
    }
  }

  const handleCancel = (): void => {
    emit('update:visible', false)
  }

  const handleClosed = (): void => {
    formRef.value?.clearValidate()
  }

  watch(
    () => props.visible,
    (newVal) => {
      if (newVal) {
        loadFormData()
        nextTick(() => {
          formRef.value?.clearValidate()
        })
      }
    }
  )
</script>

<style lang="scss" scoped>
  .menu-contract-box {
    display: flex;
    flex-direction: column;
    gap: 6px;
    padding: 10px 14px;
    background: var(--art-surface-subtle);
    border: 1px solid var(--art-card-border);
    border-radius: 8px;
  }

  .contract-row {
    display: flex;
    gap: 12px;
    align-items: center;
    font-size: 12px;
  }

  .contract-key {
    flex-shrink: 0;
    width: 60px;
    color: var(--art-gray-500);
  }

  .contract-val {
    overflow: hidden;
    color: var(--art-gray-800);
    text-overflow: ellipsis;
    white-space: nowrap;
  }
</style>
