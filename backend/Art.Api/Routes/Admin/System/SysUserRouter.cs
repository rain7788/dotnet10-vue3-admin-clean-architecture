using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Infra.Framework;
using Art.Infra.Framework.Routes;

namespace Art.Api.Routes.Admin.System;

/// <summary>
/// 后台管理 - 系统用户路由
/// </summary>
public class SysUserRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var userGroup = group.MapGroup("system/user")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("系统用户");

        // 登录（无需鉴权）
        userGroup.MapPost("login", async (LoginRequest request, SysUserService service) =>
            await service.LoginAsync(request))
            .WithMetadata(new ApiMeta { AuthType = TokenType.无 })
            .SkipBodyLogging()
            .WithSummary("登录");

        // 刷新 Token（无需鉴权）
        userGroup.MapPost("token/refresh", async (RefreshTokenRequest request, SysUserService service) =>
            await service.RefreshTokenAsync(request.RefreshToken))
            .WithMetadata(new ApiMeta { AuthType = TokenType.无 })
            .SkipBodyLogging()
            .WithSummary("刷新Token");

        // 退出登录（撤销当前会话；无需鉴权，AccessToken 过期后凭 RefreshToken 也能退出）
        userGroup.MapPost("logout", async (LogoutRequest? request, SysUserService service) =>
        {
            await service.LogoutAsync(request?.RefreshToken);
            return Results.Ok(new { message = "已退出登录" });
        })
            .WithMetadata(new ApiMeta { AuthType = TokenType.无 })
            .SkipBodyLogging()
            .WithSummary("退出登录");

        // 获取当前用户信息
        userGroup.MapGet("info", async (SysUserService service) =>
            await service.GetCurrentUserAsync())
            .WithSummary("获取当前用户信息");

        // 修改密码
        userGroup.MapPost("password", async (ChangePasswordRequest request, SysUserService service) =>
        {
            await service.ChangePasswordAsync(request);
            return Results.Ok(new { message = "密码修改成功" });
        })
            .SkipBodyLogging()
            .WithSummary("修改密码");

        // 获取用户列表
        userGroup.MapPost("list", async (UserListRequest request, SysUserService service) =>
            await service.GetUserListAsync(request))
            .RequirePermission(PermissionCodes.UserPage)
            .WithSummary("获取用户列表");

        // 新增/更新用户
        userGroup.MapPost("update", async (UpdateUserRequest request, SysUserService service) =>
            await service.UpdateUserAsync(request))
            .RequirePermission(PermissionCodes.UserAdd, PermissionCodes.UserEdit)
            .WithSummary("新增/更新用户");

        // 删除用户
        userGroup.MapDelete("{id}", async (long id, SysUserService service) =>
        {
            await service.DeleteUserAsync(id);
            return Results.Ok(new { message = "删除成功" });
        })
            .RequirePermission(PermissionCodes.UserDelete)
            .WithSummary("删除用户");
    }
}
