/**
 * API 接口类型定义模块
 *
 * 提供所有后端接口的类型定义
 *
 * ## 主要功能
 *
 * - 通用类型（分页参数、响应结构等）
 * - 认证类型（登录、用户信息等）
 * - 系统管理类型（用户、角色等）
 * - 全局命名空间声明
 *
 * ## 使用场景
 *
 * - API 请求参数类型约束
 * - API 响应数据类型定义
 * - 接口文档类型同步
 *
 * ## 注意事项
 *
 * - 在 .vue 文件使用需要在 eslint.config.mjs 中配置 globals: { Api: 'readonly' }
 * - 使用全局命名空间，无需导入即可使用
 *
 * ## 使用方式
 *
 * ```typescript
 * const params: Api.Auth.LoginParams = { userName: 'admin', password: '123456' }
 * const response: Api.Auth.UserInfo = await fetchUserInfo()
 * ```
 *
 * @module types/api/api
 * @author Art Admin Team
 */

declare namespace Api {
  /** 通用类型 */
  namespace Common {
    /** 分页参数 */
    interface PaginationParams {
      /** 当前页码 */
      current: number
      /** 每页条数 */
      size: number
      /** 总条数 */
      total: number
    }

    /** 通用搜索参数 */
    type CommonSearchParams = Pick<PaginationParams, 'current' | 'size'>

    /** 分页响应基础结构 */
    interface PaginatedResponse<T = any> {
      records: T[]
      current: number
      size: number
      total: number
    }

    /** 启用状态 */
    type EnableStatus = '1' | '2'
  }

  /** 认证类型 */
  namespace Auth {
    /** 登录参数 */
    interface LoginParams {
      username: string
      password: string
    }

    /** 登录响应 */
    interface LoginResponse {
      token: string
      refreshToken: string
      tokenExpiresTime: number
      userId: string
      username: string
      realName?: string
    }

    /** 用户信息 */
    interface UserInfo {
      userId: string
      username: string
      realName?: string
      phone?: string
      avatar?: string
      isSuper: boolean
      status: number
      lastLoginTime?: string
      lastActiveTime?: string
      createdTime: string
      roles?: string[]
      buttons?: string[]
    }
  }

  /** 系统管理类型（与后端 Art.Core/Services/Admin/System 下的请求/响应模型对应） */
  namespace SystemManage {
    /** 状态：0=不可用，1=正常 */
    type ActiveStatus = 0 | 1

    /** 列表响应 */
    interface ListResponse<T> {
      total: number
      items: T[]
    }

    /** 分页参数：pageIndex 从 1 开始，pageSize 最大 100 */
    interface PageParams {
      pageIndex?: number
      pageSize?: number
    }

    /** 新增/更新接口返回的 ID */
    interface IdResponse {
      id: string
    }

    /** 删除、修改密码等操作返回的提示 */
    interface MessageResponse {
      message: string
    }

    /** 用户搜索参数 */
    interface UserSearchParams extends PageParams {
      /** 用户名/姓名/手机号 */
      keyword?: string
      status?: ActiveStatus
      lastActiveTimeStart?: string
      lastActiveTimeEnd?: string
    }

    /** 用户列表项 */
    interface UserListItem {
      userId: string
      username: string
      realName?: string
      phone?: string
      avatar?: string
      isSuper: boolean
      status: ActiveStatus
      lastLoginTime?: string
      lastActiveTime?: string
      createdTime: string
      roleIds?: string[]
      roleNames?: string[]
    }

    /** 用户列表 */
    type UserList = ListResponse<UserListItem>

    /** 新增/更新用户（不传 id 为新增） */
    interface UpdateUserParams {
      id?: string
      username?: string
      /** 新增必填；编辑时传入表示重置密码 */
      password?: string
      realName?: string
      phone?: string
      avatar?: string
      status?: ActiveStatus
      roleIds?: string[]
    }

    /** 修改密码 */
    interface ChangePasswordParams {
      oldPassword: string
      newPassword: string
    }

    /** 角色搜索参数 */
    interface RoleSearchParams extends PageParams {
      name?: string
      code?: string
      status?: ActiveStatus
    }

    /** 角色列表项 */
    interface RoleListItem {
      id: string
      name: string
      code: string
      description?: string
      status: ActiveStatus
      createdTime: string
      menuIds: string[]
      permissionIds: string[]
    }

    /** 角色列表 */
    type RoleList = ListResponse<RoleListItem>

    /** 角色下拉选项 */
    interface RoleSelectItem {
      id: string
      name: string
      code: string
    }

    /** 新增/更新角色（不传 id 为新增；menuIds/permissionIds 传入时整体替换） */
    interface UpdateRoleParams {
      id?: string
      name?: string
      code?: string
      description?: string
      status?: ActiveStatus
      menuIds?: string[]
      permissionIds?: string[]
    }

    /** 按钮权限 */
    interface PermissionItem {
      id: string
      menuId: string
      name: string
      code: string
      sort: number
    }

    /** 菜单树节点 */
    interface MenuTreeItem {
      id: string
      parentId?: string
      name: string
      code: string
      path?: string
      component?: string
      icon?: string
      sort: number
      isVisible: boolean
      isExternal: boolean
      isIframe: boolean
      isFullPage: boolean
      keepAlive: boolean
      link?: string
      roles?: string
      showBadge: boolean
      showTextBadge?: string
      fixedTab: boolean
      isHideTab: boolean
      activePath?: string
      status: ActiveStatus
      createdTime: string
      updatedTime?: string
      permissions: PermissionItem[]
      children: MenuTreeItem[]
    }

    /** 新增/更新菜单（不传 id 为新增；上级菜单不能是自身或子菜单） */
    interface UpdateMenuParams {
      id?: string
      parentId?: string
      name?: string
      code?: string
      path?: string
      component?: string
      icon?: string
      sort?: number
      isVisible?: boolean
      isExternal?: boolean
      isIframe?: boolean
      isFullPage?: boolean
      keepAlive?: boolean
      link?: string
      roles?: string
      showBadge?: boolean
      showTextBadge?: string
      fixedTab?: boolean
      isHideTab?: boolean
      activePath?: string
      status?: ActiveStatus
    }

    /** 新增/更新按钮权限（不传 id 为新增） */
    interface UpdatePermissionParams {
      id?: string
      menuId?: string
      name?: string
      code?: string
      sort?: number
      description?: string
      status?: ActiveStatus
    }
  }
}
