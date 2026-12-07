import request from '@/utils/http'
import { AppRouteRecord } from '@/types/router'

// ===================== 用户管理 =====================

// 获取用户列表
export function fetchGetUserList(params: Api.SystemManage.UserSearchParams) {
  return request.post<Api.SystemManage.UserList>({
    url: '/admin/system/user/list',
    params
  })
}

// 新增/更新用户
export function fetchUpdateUser(data: Api.SystemManage.UpdateUserParams) {
  return request.post<Api.SystemManage.IdResponse>({
    url: '/admin/system/user/update',
    data
  })
}

// 删除用户
export function fetchDeleteUser(id: string) {
  return request.del<Api.SystemManage.MessageResponse>({
    url: `/admin/system/user/${id}`
  })
}

// 修改密码
export function fetchChangePassword(data: Api.SystemManage.ChangePasswordParams) {
  return request.post<Api.SystemManage.MessageResponse>({
    url: '/admin/system/user/password',
    data
  })
}

// ===================== 角色管理 =====================

// 获取角色列表
export function fetchGetRoleList(params: Api.SystemManage.RoleSearchParams) {
  return request.post<Api.SystemManage.RoleList>({
    url: '/admin/system/role/list',
    params
  })
}

// 获取角色选择列表
export function fetchGetRoleSelect() {
  return request.get<Api.SystemManage.RoleSelectItem[]>({
    url: '/admin/system/role/select'
  })
}

// 新增/更新角色
export function fetchUpdateRole(data: Api.SystemManage.UpdateRoleParams) {
  return request.post<Api.SystemManage.IdResponse>({
    url: '/admin/system/role/update',
    data
  })
}

// 删除角色
export function fetchDeleteRole(id: string) {
  return request.del<Api.SystemManage.MessageResponse>({
    url: `/admin/system/role/${id}`
  })
}

// ===================== 菜单管理 =====================

// 获取菜单树（管理端）
export function fetchGetMenuTree() {
  return request.get<Api.SystemManage.MenuTreeItem[]>({
    url: '/admin/system/menu/tree'
  })
}

// 获取用户菜单列表
export function fetchGetMenuList() {
  return request.get<AppRouteRecord[]>({
    url: '/admin/system/menu/user'
  })
}

// 新增/更新菜单
export function fetchUpdateMenu(data: Api.SystemManage.UpdateMenuParams) {
  return request.post<Api.SystemManage.IdResponse>({
    url: '/admin/system/menu/update',
    data
  })
}

// 删除菜单
export function fetchDeleteMenu(id: string) {
  return request.del<Api.SystemManage.MessageResponse>({
    url: `/admin/system/menu/${id}`
  })
}

// 新增/更新权限
export function fetchUpdatePermission(data: Api.SystemManage.UpdatePermissionParams) {
  return request.post<Api.SystemManage.IdResponse>({
    url: '/admin/system/menu/permission/update',
    data
  })
}

// 删除权限
export function fetchDeletePermission(id: string) {
  return request.del<Api.SystemManage.MessageResponse>({
    url: `/admin/system/menu/permission/${id}`
  })
}
