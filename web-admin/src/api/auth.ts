import request from '@/utils/http'

/**
 * 登录
 * @param params 登录参数
 * @returns 登录响应
 */
export function fetchLogin(params: Api.Auth.LoginParams) {
  return request.post<Api.Auth.LoginResponse>({
    url: '/admin/system/user/login',
    params
    // showSuccessMessage: true // 显示成功消息
    // showErrorMessage: false // 不显示错误消息
  })
}

/**
 * 获取用户信息
 * @returns 用户信息
 */
export function fetchGetUserInfo() {
  return request.get<Api.Auth.UserInfo>({
    url: '/admin/system/user/info'
    // 自定义请求头
    // headers: {
    //   'X-Custom-Header': 'your-custom-value'
    // }
  })
}

/**
 * 退出登录：服务端吊销当前会话（访问令牌和对应的刷新令牌）
 * 接口无需登录态，访问令牌过期时凭刷新令牌吊销会话；不触发刷新令牌和全局错误提示
 * @param refreshToken 刷新令牌
 */
export function fetchLogout(refreshToken?: string) {
  return request.post<{ message: string }>({
    url: '/admin/system/user/logout',
    params: { refreshToken },
    timeout: 5000,
    skipAuthRefresh: true,
    showErrorMessage: false
  })
}
