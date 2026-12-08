<template>
  <ElDialog
    v-model="dialogVisible"
    :title="dialogType === 'add' ? '新增用户' : '编辑用户'"
    width="500px"
    align-center
    @close="handleClose"
  >
    <ElForm ref="formRef" :model="formData" :rules="rules" label-width="80px">
      <ElFormItem label="用户名" prop="username">
        <ElInput
          v-model="formData.username"
          placeholder="请输入用户名"
          :disabled="dialogType === 'edit'"
        />
      </ElFormItem>
      <ElFormItem v-if="dialogType === 'add'" label="密码" prop="password">
        <ElInput
          v-model="formData.password"
          type="password"
          placeholder="请输入密码"
          show-password
        />
      </ElFormItem>
      <ElFormItem label="姓名" prop="realName">
        <ElInput v-model="formData.realName" placeholder="请输入真实姓名" />
      </ElFormItem>
      <ElFormItem label="手机号" prop="phone">
        <ElInput v-model="formData.phone" placeholder="请输入手机号" />
      </ElFormItem>
      <ElFormItem label="角色" prop="roleIds">
        <ElSelect v-model="formData.roleIds" multiple placeholder="请选择角色" style="width: 100%">
          <ElOption v-for="role in roleList" :key="role.id" :value="role.id" :label="role.name" />
        </ElSelect>
      </ElFormItem>
      <ElFormItem label="状态" prop="status">
        <ElSelect v-model="formData.status" placeholder="请选择状态" style="width: 100%">
          <ElOption
            v-for="item in statusOptions"
            :key="item.value"
            :value="item.value"
            :label="item.label"
          />
        </ElSelect>
      </ElFormItem>
    </ElForm>
    <template #footer>
      <div class="dialog-footer">
        <ElButton @click="handleClose">取消</ElButton>
        <ElButton type="primary" :loading="submitLoading" @click="handleSubmit">保存</ElButton>
      </div>
    </template>
  </ElDialog>
</template>

<script setup lang="ts">
  import { fetchGetRoleSelect, fetchUpdateUser } from '@/api/system-manage'
  import { getEnumOptions, type EnumOption } from '@/utils/dict'
  import type { FormInstance, FormRules } from 'element-plus'

  interface Props {
    visible: boolean
    type: string
    userData?: Api.SystemManage.UserListItem
  }

  interface Emits {
    (e: 'update:visible', value: boolean): void
    (e: 'success'): void
  }

  const props = defineProps<Props>()
  const emit = defineEmits<Emits>()

  const roleList = ref<Api.SystemManage.RoleSelectItem[]>([])
  const statusOptions = ref<EnumOption[]>([])
  const submitLoading = ref(false)

  const dialogVisible = computed({
    get: () => props.visible,
    set: (value) => emit('update:visible', value)
  })

  const dialogType = computed(() => props.type)
  const formRef = ref<FormInstance>()

  const formData = reactive({
    id: '',
    username: '',
    password: '',
    realName: '',
    phone: '',
    roleIds: [] as string[],
    status: 1 as Api.SystemManage.ActiveStatus
  })

  const rules = computed<FormRules>(() => ({
    username: [
      { required: true, message: '请输入用户名', trigger: 'blur' },
      { min: 2, max: 20, message: '长度在 2 到 20 个字符', trigger: 'blur' }
    ],
    password:
      dialogType.value === 'add'
        ? [
            { required: true, message: '请输入密码', trigger: 'blur' },
            { min: 6, max: 20, message: '长度在 6 到 20 个字符', trigger: 'blur' }
          ]
        : [],
    phone: [{ pattern: /^1[3-9]\d{9}$/, message: '请输入正确的手机号格式', trigger: 'blur' }]
  }))

  const initFormData = () => {
    const isEdit = props.type === 'edit' && props.userData
    const row = props.userData

    Object.assign(formData, {
      id: isEdit && row ? row.userId || '' : '',
      username: isEdit && row ? row.username || '' : '',
      password: '',
      realName: isEdit && row ? row.realName || '' : '',
      phone: isEdit && row ? row.phone || '' : '',
      roleIds: isEdit && row ? (Array.isArray(row.roleIds) ? [...row.roleIds] : []) : [],
      status: isEdit && row ? row.status : 1
    })
  }

  const loadRoleList = async () => {
    try {
      roleList.value = await fetchGetRoleSelect()
    } catch (error) {
      console.error('获取角色列表失败:', error)
    }
  }

  watch(
    () => [props.visible, props.type, props.userData],
    ([visible]) => {
      if (visible) {
        // 先同步回填表单，避免等待接口返回期间字段与多选标签高度跳动
        initFormData()
        nextTick(() => {
          formRef.value?.clearValidate()
        })
        void loadRoleList()
      }
    },
    { immediate: true }
  )

  const handleClose = () => {
    dialogVisible.value = false
  }

  const handleSubmit = async () => {
    if (!formRef.value || submitLoading.value) return

    try {
      const valid = await formRef.value.validate()
      if (!valid) return

      submitLoading.value = true
      await fetchUpdateUser({
        id: formData.id || undefined,
        username: formData.username,
        password: formData.password || undefined,
        realName: formData.realName || undefined,
        phone: formData.phone || undefined,
        roleIds: formData.roleIds,
        status: formData.status
      })

      ElMessage.success(dialogType.value === 'add' ? '新增成功' : '更新成功')
      emit('success')
      handleClose()
    } catch (error) {
      console.error('提交用户失败:', error)
    } finally {
      submitLoading.value = false
    }
  }

  onMounted(async () => {
    const [options] = await Promise.all([getEnumOptions('ActiveStatus'), loadRoleList()])
    statusOptions.value = options
  })
</script>
