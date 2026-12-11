using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Infra.Framework.Routes;

namespace Art.Api.Routes.Admin.System;

/// <summary>
/// 后台管理 - 菜单编排路由（内置路由与权限由代码声明并启动自动同步，后台仅支持调整展示与排序）
/// </summary>
public class SysMenuRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var menuGroup = group.MapGroup("system/menu")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("菜单管理");

        // 获取菜单树（管理端）
        menuGroup.MapGet("tree", async (SysMenuService service) =>
            await service.GetMenuTreeAsync())
            .RequireMenu(PermissionCodes.MenuPage, PermissionCodes.RolePage)
            .WithSummary("获取菜单树");

        // 获取用户菜单（根据权限过滤）
        menuGroup.MapGet("user", async (SysMenuService service) =>
            await service.GetUserMenuAsync())
            .AllowAnyAdmin()
            .WithSummary("获取用户菜单");

        // 更新已有菜单的展示名称、图标、分组、排序与可见性
        menuGroup.MapPost("update", async (UpdateMenuRequest request, SysMenuService service) =>
            await service.UpdateMenuAsync(request))
            .RequirePermission(PermissionCodes.MenuEdit)
            .WithSummary("更新菜单编排配置");
    }
}
