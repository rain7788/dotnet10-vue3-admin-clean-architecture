using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 菜单管理服务（Code-First 模式：路由/组件/权限编码由代码清单同步，后台仅允许调整展示与编排属性）
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class SysMenuService
{
    private readonly ArtDbContext _context;
    private readonly RequestContext _user;
    private readonly PermissionChecker _permission;

    public SysMenuService(ArtDbContext context, RequestContext user, PermissionChecker permission)
    {
        _context = context;
        _user = user;
        _permission = permission;
    }

    /// <summary>
    /// 获取菜单树（管理端，包含所有菜单及其关联按钮权限）
    /// </summary>
    public async Task<List<MenuTreeItem>> GetMenuTreeAsync()
    {
        var menus = await _context.SysMenu
            .Where(x => x.Status == ActiveStatus.正常)
            .OrderBy(x => x.Sort)
            .ThenBy(x => x.Id)
            .Select(x => new MenuTreeItem
            {
                Id = x.Id,
                ParentId = x.ParentId,
                Name = x.Name,
                Code = x.Code,
                Path = x.Path,
                Component = x.Component,
                Icon = x.Icon,
                Sort = x.Sort,
                IsVisible = x.IsVisible,
                KeepAlive = x.KeepAlive,
                ShowBadge = x.ShowBadge,
                ShowTextBadge = x.ShowTextBadge,
                FixedTab = x.FixedTab,
                IsHideTab = x.IsHideTab,
                Status = x.Status,
                CreatedTime = x.CreatedTime,
                UpdatedTime = x.UpdatedTime
            })
            .ToListAsync();

        var menuIds = menus.Select(x => x.Id).ToList();
        var permissions = await _context.SysPermission
            .Where(x => menuIds.Contains(x.MenuId) && x.Status == ActiveStatus.正常)
            .OrderBy(x => x.Sort)
            .ThenBy(x => x.Id)
            .Select(x => new PermissionItem
            {
                Id = x.Id,
                MenuId = x.MenuId,
                Name = x.Name,
                Code = x.Code,
                Sort = x.Sort
            })
            .ToListAsync();

        var permissionGroups = permissions.GroupBy(x => x.MenuId).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var menu in menus)
            menu.Permissions = permissionGroups.TryGetValue(menu.Id, out var perms) ? perms : new();

        return BuildMenuTree(menus, null);
    }

    /// <summary>
    /// 获取用户菜单（根据用户权限过滤）
    /// </summary>
    public async Task<List<AppRouteRecord>> GetUserMenuAsync()
    {
        var currentUser = await _context.SysUser
            .Where(x => x.Id == _user.Id)
            .Select(x => new { x.Id, x.IsSuper })
            .FirstAsync();

        var menuQuery = _context.SysMenu.Where(m => m.Status == ActiveStatus.正常);

        // 只统计启用角色的授权，禁用角色立即失效
        var grants = currentUser.IsSuper ? UserGrants.Empty : await _permission.GetGrantsAsync(currentUser.Id);
        if (!currentUser.IsSuper)
        {
            var allMenuIds = await _permission.GetMenuIdsWithAncestorsAsync(grants.MenuIds);
            menuQuery = menuQuery.Where(m => allMenuIds.Contains(m.Id));
        }

        var menus = await menuQuery
            .OrderBy(m => m.Sort)
            .ThenBy(m => m.Id)
            .Select(m => new AppRouteRecord
            {
                Id = m.Id,
                ParentId = m.ParentId,
                Name = m.Code,
                Path = m.Path,
                Component = m.Component,
                Meta = new RouteMeta
                {
                    Title = m.Name,
                    Icon = m.Icon,
                    KeepAlive = m.KeepAlive,
                    IsHide = !m.IsVisible,
                    IsHideTab = m.IsHideTab,
                    Sort = m.Sort,
                    ShowBadge = m.ShowBadge,
                    ShowTextBadge = m.ShowTextBadge,
                    FixedTab = m.FixedTab
                }
            })
            .ToListAsync();

        var menuIds = menus.Select(m => m.Id).ToList();

        List<AuthItem> permissions;
        if (currentUser.IsSuper)
        {
            permissions = await _context.SysPermission
                .Where(p => menuIds.Contains(p.MenuId) && p.Status == ActiveStatus.正常)
                .OrderBy(p => p.Sort)
                .Select(x => new AuthItem
                {
                    Id = x.Id,
                    ParentId = x.MenuId,
                    Title = x.Name,
                    AuthMark = x.Code,
                    Sort = x.Sort
                })
                .ToListAsync();
        }
        else
        {
            var userPermIds = grants.PermissionIds.ToList();

            permissions = await _context.SysPermission
                .Where(p => menuIds.Contains(p.MenuId) && userPermIds.Contains(p.Id) && p.Status == ActiveStatus.正常)
                .OrderBy(p => p.Sort)
                .Select(x => new AuthItem
                {
                    Id = x.Id,
                    ParentId = x.MenuId,
                    Title = x.Name,
                    AuthMark = x.Code,
                    Sort = x.Sort
                })
                .ToListAsync();
        }

        var permissionGroups = permissions
            .Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        foreach (var menu in menus)
            menu.Meta.AuthList = menu.Id.HasValue && permissionGroups.TryGetValue(menu.Id.Value, out var perms) ? perms : new();

        return BuildRouteTree(menus, null);
    }

    /// <summary>
    /// 更新已有菜单的展示与编排配置（名称、图标、上级分组、排序、可见性等）
    /// </summary>
    public async Task<UpdateMenuResponse> UpdateMenuAsync(UpdateMenuRequest request)
    {
        await _permission.EnsureAnyAsync(PermissionCodes.MenuEdit);

        if (!request.Id.HasValue)
            throw new BadRequestException("内置菜单由代码声明，仅支持编辑已有菜单的展示与排序");

        var menu = await _context.SysMenu.FirstOrDefaultAsync(x => x.Id == request.Id.Value);
        if (menu == null)
            throw new BadRequestException("菜单不存在");

        if (request.Name != null && string.IsNullOrWhiteSpace(request.Name))
            throw new BadRequestException("菜单名称不能为空");

        if (request.ParentId.HasValue)
            await EnsureValidParentAsync(menu.Id, request.ParentId.Value);

        if (request.UpdateParent || request.ParentId.HasValue)
            menu.ParentId = request.ParentId;

        menu.Name = request.Name?.Trim() ?? menu.Name;
        menu.Icon = request.Icon ?? menu.Icon;
        menu.Sort = request.Sort ?? menu.Sort;
        menu.IsVisible = request.IsVisible ?? menu.IsVisible;
        menu.KeepAlive = request.KeepAlive ?? menu.KeepAlive;
        menu.ShowBadge = request.ShowBadge ?? menu.ShowBadge;
        menu.ShowTextBadge = request.ShowTextBadge ?? menu.ShowTextBadge;
        menu.FixedTab = request.FixedTab ?? menu.FixedTab;
        menu.IsHideTab = request.IsHideTab ?? menu.IsHideTab;
        menu.UpdatedTime = DateTime.Now;

        await _context.SaveChangesAsync();

        return new UpdateMenuResponse { Id = menu.Id };
    }

    #region 私有方法

    /// <summary>
    /// 校验上级菜单：必须存在，且不能是自身或自身的子孙菜单（否则菜单树会形成环）
    /// </summary>
    private async Task EnsureValidParentAsync(long menuId, long parentId)
    {
        var parents = await _context.SysMenu
            .Select(x => new { x.Id, x.ParentId })
            .ToDictionaryAsync(x => x.Id, x => x.ParentId);

        if (!parents.ContainsKey(parentId))
            throw new BadRequestException("上级菜单不存在");

        var visited = new HashSet<long>();
        long? current = parentId;
        while (current.HasValue && visited.Add(current.Value))
        {
            if (current.Value == menuId)
                throw new BadRequestException("上级菜单不能是自身或其子菜单");

            current = parents.GetValueOrDefault(current.Value);
        }
    }

    private List<MenuTreeItem> BuildMenuTree(List<MenuTreeItem> menus, long? parentId)
    {
        return menus
            .Where(x => x.ParentId == parentId)
            .Select(x =>
            {
                x.Children = BuildMenuTree(menus, x.Id);
                return x;
            })
            .ToList();
    }

    private List<AppRouteRecord> BuildRouteTree(List<AppRouteRecord> routes, long? parentId)
    {
        return routes
            .Where(x => x.ParentId == parentId)
            .Select(x =>
            {
                x.Children = BuildRouteTree(routes, x.Id);
                return x;
            })
            .ToList();
    }

    #endregion
}

#region 请求/响应模型

/// <summary>
/// 菜单树项
/// </summary>
public class MenuTreeItem
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
    public string? Path { get; set; }
    public string? Component { get; set; }
    public string? Icon { get; set; }
    public int Sort { get; set; }
    public bool IsVisible { get; set; }
    public bool KeepAlive { get; set; }
    public bool ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool FixedTab { get; set; }
    public bool IsHideTab { get; set; }
    public ActiveStatus Status { get; set; }
    public string StatusText => Status.ToString();
    public DateTime CreatedTime { get; set; }
    public DateTime? UpdatedTime { get; set; }
    public List<PermissionItem> Permissions { get; set; } = new();
    public List<MenuTreeItem> Children { get; set; } = new();
}

/// <summary>
/// 权限项
/// </summary>
public class PermissionItem
{
    public long Id { get; set; }
    public long MenuId { get; set; }
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
    public int Sort { get; set; }
}

/// <summary>
/// 路由记录（前端格式）
/// </summary>
public class AppRouteRecord
{
    public long? Id { get; set; }
    public long? ParentId { get; set; }
    public string? Name { get; set; }
    public string? Path { get; set; }
    public string? Component { get; set; }
    public RouteMeta Meta { get; set; } = new();
    public List<AppRouteRecord>? Children { get; set; }
}

/// <summary>
/// 路由元数据
/// </summary>
public class RouteMeta
{
    public string Title { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public bool? KeepAlive { get; set; }
    public bool? IsHide { get; set; }
    public bool? IsHideTab { get; set; }
    public bool? ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool? FixedTab { get; set; }
    public int Sort { get; set; }
    public List<AuthItem>? AuthList { get; set; }
}

/// <summary>
/// 权限项（前端格式）
/// </summary>
public class AuthItem
{
    public long? Id { get; set; }
    public long? ParentId { get; set; }
    public string? Title { get; set; }
    public string? AuthMark { get; set; }
    public int Sort { get; set; }
}

/// <summary>
/// 更新菜单编排配置请求（仅允许编辑展示与位置字段，不允许篡改路由、组件与权限编码）
/// </summary>
public class UpdateMenuRequest
{
    public long? Id { get; set; }
    public long? ParentId { get; set; }
    /// <summary>
    /// 是否显式更新上级菜单（支持传 true + ParentId=null 将菜单提升为顶级分组）
    /// </summary>
    public bool UpdateParent { get; set; }
    public string? Name { get; set; }
    public string? Icon { get; set; }
    public int? Sort { get; set; }
    public bool? IsVisible { get; set; }
    public bool? KeepAlive { get; set; }
    public bool? ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool? FixedTab { get; set; }
    public bool? IsHideTab { get; set; }
}

/// <summary>
/// 更新菜单响应
/// </summary>
public class UpdateMenuResponse
{
    public long Id { get; set; }
}

#endregion
