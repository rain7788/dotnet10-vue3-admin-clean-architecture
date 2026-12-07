# API Integration

All API requests are centralized in `src/api/`. Pages must not contain inline requests.

## Naming Convention

**`fetch` + Action + Resource**:

```ts
import request from '@/utils/http'

// List query — POST
export function fetchGetUserList(params: Api.SystemManage.UserSearchParams) {
  return request.post<Api.SystemManage.UserList>({ url: '/admin/system/user/list', params })
}

// Create/Update — POST with data
export function fetchUpdateUser(data: Api.SystemManage.UpdateUserParams) {
  return request.post<Api.SystemManage.IdResponse>({ url: '/admin/system/user/update', data })
}

// Delete — DELETE
export function fetchDeleteUser(id: string) {
  return request.del<Api.SystemManage.MessageResponse>({ url: `/admin/system/user/${id}` })
}

// GET query
export function fetchGetRoleSelect() {
  return request.get<Api.SystemManage.RoleSelectItem[]>({ url: '/admin/system/role/select' })
}
```

## Typed APIs

```ts
export interface SysLogListRequest {
  queryDate: string
  level?: string
  pageIndex?: number
  pageSize?: number
}

export interface SysLogListResponse {
  total: number
  data: SysLogItem[]
}

export function fetchLogList(params: SysLogListRequest) {
  return request.post<SysLogListResponse>({
    url: '/admin/system/log/list',
    params
  })
}
```

::: tip Type declarations
Request and response types for the system management APIs live in the `Api.SystemManage` namespace in `src/types/api/api.d.ts` (global, no import needed). Fields match the backend models: Snowflake IDs are strings, status is `0/1`, and list responses are `{ total, items }`. Update them when backend models change instead of using `any`.
:::

## URL Convention

```
/admin/module/resource/action
│       │       │        │
│       │       │        └── Action (list/save/...)
│       │       └────────── Resource name
│       └────────────────── Business module
└────────────────────────── Prefix (admin/app/common)
```
