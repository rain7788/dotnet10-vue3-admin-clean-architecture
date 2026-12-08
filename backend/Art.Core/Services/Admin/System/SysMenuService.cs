using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Constants;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 菜单管理服务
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
    /// 获取菜单树（管理端，包含所有菜单）
    /// </summary>
    public async Task<List<MenuTreeItem>> GetMenuTreeAsync()
    {
        var menus = await _context.SysMenu
            .Where(x => x.Status == ActiveStatus.正常)
            .OrderBy(x => x.Sort)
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
                IsExternal = x.IsExternal,
                IsIframe = x.IsIframe,
                IsFullPage = x.IsFullPage,
                KeepAlive = x.KeepAlive,
                Link = x.Link,
                Roles = x.Roles,
                ShowBadge = x.ShowBadge,
                ShowTextBadge = x.ShowTextBadge,
                FixedTab = x.FixedTab,
                IsHideTab = x.IsHideTab,
                ActivePath = x.ActivePath,
                Status = x.Status,
                CreatedTime = x.CreatedTime,
                UpdatedTime = x.UpdatedTime
            })
            .ToListAsync();

        // 获取每个菜单的权限列表
        var menuIds = menus.Select(x => x.Id).ToList();
        var permissions = await _context.SysPermission
            .Where(x => menuIds.Contains(x.MenuId) && x.Status == ActiveStatus.正常)
            .OrderBy(x => x.Sort)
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
        {
            menu.Permissions = permissionGroups.TryGetValue(menu.Id, out var perms) ? perms : new();
        }

        // 构建树形结构
        return BuildMenuTree(menus, null);
    }

    /// <summary>
    /// 获取用户菜单（根据用户权限过滤）
    /// </summary>
    public async Task<List<AppRouteRecord>> GetUserMenuAsync()
    {
        // 获取当前用户信息
        var currentUser = await _context.SysUser
            .Where(x => x.Id == _user.Id)
            .Select(x => new { x.Id, x.IsSuper })
            .FirstAsync();

        // 构建菜单查询
        var menuQuery = _context.SysMenu.Where(m => m.Status == ActiveStatus.正常);

        // 只统计启用角色的授权，禁用角色立即失效
        var grants = currentUser.IsSuper ? UserGrants.Empty : await _permission.GetGrantsAsync(currentUser.Id);
        if (!currentUser.IsSuper)
        {
            // 递归补全所有父级菜单ID
            var allMenuIds = await _permission.GetMenuIdsWithAncestorsAsync(grants.MenuIds);
            menuQuery = menuQuery.Where(m => allMenuIds.Contains(m.Id));
        }

        // 查询菜单
        var menus = await menuQuery
            .OrderBy(m => m.Sort)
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
                    Link = m.Link,
                    IsIframe = m.IsIframe,
                    KeepAlive = m.KeepAlive,
                    IsHide = !m.IsVisible,
                    IsHideTab = m.IsHideTab,
                    Sort = m.Sort,
                    IsFullPage = m.IsFullPage,
                    ShowBadge = m.ShowBadge,
                    ShowTextBadge = m.ShowTextBadge,
                    FixedTab = m.FixedTab,
                    ActivePath = m.ActivePath,
                    Roles = string.IsNullOrEmpty(m.Roles) ? null : m.Roles.Split(',', StringSplitOptions.RemoveEmptyEntries)
                }
            })
            .ToListAsync();

        // 获取权限
        var menuIds = menus.Select(m => m.Id).ToList();

        List<AuthItem> permissions;
        if (currentUser.IsSuper)
        {
            permissions = await _context.SysPermission
                .Where(p => menuIds.Contains(p.MenuId) && p.Status == ActiveStatus.正常)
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

        // 将权限挂载到菜单
        var permissionGroups = permissions
            .Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        foreach (var menu in menus)
        {
            menu.Meta.AuthList = menu.Id.HasValue && permissionGroups.TryGetValue(menu.Id.Value, out var perms) ? perms : new();
        }

        // 构建树形结构
        return BuildRouteTree(menus, null);
    }

    /// <summary>
    /// 新增/更新菜单
    /// </summary>
    public async Task<UpdateMenuResponse> UpdateMenuAsync(UpdateMenuRequest request)
    {
        SysMenu? menu = null;
        var codeChanged = true;

        // 新增和编辑分别校验按钮权限
        await _permission.EnsureAnyAsync(request.Id.HasValue ? PermissionCodes.MenuEdit : PermissionCodes.MenuAdd);

        if (request.Id.HasValue)
        {
            menu = await _context.SysMenu.FirstOrDefaultAsync(x => x.Id == request.Id.Value);
            if (menu == null)
                throw new BadRequestException("菜单不存在");

            codeChanged = request.Code != null && request.Code != menu.Code;
            if (codeChanged)
                EnsureCodeChangeAllowed(request.Code!);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                throw new BadRequestException("菜单名称不能为空");

            EnsureCodeNotEmpty(request.Code);

            menu = new SysMenu();
            _context.Add(menu);
        }

        if (request.ParentId.HasValue)
            await EnsureValidParentAsync(request.Id, request.ParentId.Value);

        // 更新字段
        menu.ParentId = request.ParentId;
        menu.Name = request.Name ?? menu.Name;
        menu.Code = request.Code ?? menu.Code;
        menu.Path = request.Path ?? menu.Path;
        menu.Component = request.Component ?? menu.Component;
        menu.Icon = request.Icon ?? menu.Icon;
        menu.Sort = request.Sort ?? menu.Sort;
        menu.IsVisible = request.IsVisible ?? menu.IsVisible;
        menu.IsExternal = request.IsExternal ?? menu.IsExternal;
        menu.IsIframe = request.IsIframe ?? menu.IsIframe;
        menu.IsFullPage = request.IsFullPage ?? menu.IsFullPage;
        menu.KeepAlive = request.KeepAlive ?? menu.KeepAlive;
        menu.Link = request.Link ?? menu.Link;
        menu.Roles = request.Roles ?? menu.Roles;
        menu.ShowBadge = request.ShowBadge ?? menu.ShowBadge;
        menu.ShowTextBadge = request.ShowTextBadge ?? menu.ShowTextBadge;
        menu.FixedTab = request.FixedTab ?? menu.FixedTab;
        menu.IsHideTab = request.IsHideTab ?? menu.IsHideTab;
        menu.ActivePath = request.ActivePath ?? menu.ActivePath;
        menu.Status = request.Status ?? menu.Status;
        menu.UpdatedTime = DateTime.Now;

        await SaveAsync(codeChanged ? menu.Code : null, menuId: menu.Id);

        return new UpdateMenuResponse { Id = menu.Id };
    }

    /// <summary>
    /// 删除菜单
    /// </summary>
    public async Task<bool> DeleteMenuAsync(long id)
    {
        var menu = await _context.SysMenu.FirstOrDefaultAsync(x => x.Id == id);
        if (menu == null)
            throw new BadRequestException("菜单不存在");

        // 检查是否有子菜单
        if (await _context.SysMenu.AnyAsync(x => x.ParentId == id))
            throw new BadRequestException("该菜单存在子菜单，无法删除");

        // 删除菜单权限
        var permissions = await _context.SysPermission.Where(x => x.MenuId == id).ToListAsync();
        if (permissions.Any())
        {
            var permIds = permissions.Select(x => x.Id).ToList();
            var rolePerms = await _context.SysRolePermission.Where(x => permIds.Contains(x.PermissionId)).ToListAsync();
            _context.RemoveRange(rolePerms);
            _context.RemoveRange(permissions);
        }

        // 删除角色菜单关联
        var roleMenus = await _context.SysRoleMenu.Where(x => x.MenuId == id).ToListAsync();
        if (roleMenus.Any())
            _context.RemoveRange(roleMenus);

        _context.Remove(menu);
        await _context.SaveChangesAsync();

        return true;
    }

    /// <summary>
    /// 新增/更新权限
    /// </summary>
    public async Task<UpdatePermissionResponse> UpdatePermissionAsync(UpdatePermissionRequest request)
    {
        SysPermission? permission = null;
        var codeChanged = true;

        // 按钮权限属于菜单配置：新增按钮需要菜单新增权限，编辑按钮需要菜单编辑权限
        await _permission.EnsureAnyAsync(request.Id.HasValue ? PermissionCodes.MenuEdit : PermissionCodes.MenuAdd);

        if (request.Id.HasValue)
        {
            permission = await _context.SysPermission.FirstOrDefaultAsync(x => x.Id == request.Id.Value);
            if (permission == null)
                throw new BadRequestException("权限不存在");

            codeChanged = request.Code != null && request.Code != permission.Code;
            if (codeChanged)
                EnsureCodeChangeAllowed(request.Code!);
        }
        else
        {
            if (!request.MenuId.HasValue)
                throw new BadRequestException("所属菜单不能为空");

            if (string.IsNullOrWhiteSpace(request.Name))
                throw new BadRequestException("权限名称不能为空");

            EnsureCodeNotEmpty(request.Code);

            permission = new SysPermission();
            _context.Add(permission);
        }

        if (request.MenuId.HasValue && !await _context.SysMenu.AnyAsync(x => x.Id == request.MenuId.Value))
            throw new BadRequestException("所属菜单不存在");

        permission.MenuId = request.MenuId ?? permission.MenuId;
        permission.Name = request.Name ?? permission.Name;
        permission.Code = request.Code ?? permission.Code;
        permission.Sort = request.Sort ?? permission.Sort;
        permission.Description = request.Description ?? permission.Description;
        permission.Status = request.Status ?? permission.Status;

        await SaveAsync(codeChanged ? permission.Code : null, permissionId: permission.Id);

        return new UpdatePermissionResponse { Id = permission.Id };
    }

    /// <summary>
    /// 删除权限
    /// </summary>
    public async Task<bool> DeletePermissionAsync(long id)
    {
        var permission = await _context.SysPermission.FirstOrDefaultAsync(x => x.Id == id);
        if (permission == null)
            throw new BadRequestException("权限不存在");

        // 删除角色权限关联
        var rolePerms = await _context.SysRolePermission.Where(x => x.PermissionId == id).ToListAsync();
        if (rolePerms.Any())
            _context.RemoveRange(rolePerms);

        _context.Remove(permission);
        await _context.SaveChangesAsync();

        return true;
    }

    #region 私有方法

    /// <summary>
    /// 修改已有菜单/按钮的编码：编码就是后端授权标识，改名会让所有已分配该项的角色获得新的权限，
    /// 因此只允许超级管理员操作
    /// </summary>
    private void EnsureCodeChangeAllowed(string code)
    {
        if (!_user.IsSuper)
            throw new ForbiddenException("只有超级管理员可以修改权限编码");

        EnsureCodeNotEmpty(code);
    }

    private static void EnsureCodeNotEmpty(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new BadRequestException("编码不能为空");
    }

    /// <summary>
    /// SQL 标准的序列化失败状态码（MySQL 死锁同样返回该状态码）
    /// </summary>
    private const string SerializationFailure = "40001";

    /// <summary>
    /// 保存菜单或按钮；编码有变化（新增或改编码）时，在可串行化事务中检查编码并保存。
    /// 页面编码（sys_menu.code）与按钮编码（sys_permission.code）合并为同一个权限标识集合，
    /// 必须跨两张表唯一，否则菜单可以借用按钮的编码获得按钮权限，反之亦然。
    /// 两张表各自的唯一索引防不住跨表重复：可串行化事务中的检查查询会对该编码加共享锁（含间隙锁），
    /// 并发写入同一编码时其他事务无法插入，最多只有一个能提交，另一个被数据库以序列化失败回滚。
    /// </summary>
    private async Task SaveAsync(string? changedCode, long? menuId = null, long? permissionId = null)
    {
        if (changedCode == null)
        {
            await _context.SaveChangesAsync();
            return;
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await EnsureCodeAvailableAsync(changedCode, menuId, permissionId);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex) when (IsSerializationFailure(ex))
        {
            throw new BadRequestException("编码正在被其他操作占用，请刷新后重试");
        }
    }

    /// <summary>
    /// 数据库驱动异常会被 EF 包装（DbUpdateException，MySQL 执行策略还会再包一层 InvalidOperationException），
    /// 沿内部异常查找序列化失败
    /// </summary>
    private static bool IsSerializationFailure(Exception? ex)
    {
        for (; ex != null; ex = ex.InnerException)
        {
            if (ex is DbException { SqlState: SerializationFailure })
                return true;
        }

        return false;
    }

    private async Task EnsureCodeAvailableAsync(string code, long? menuId, long? permissionId)
    {
        if (await _context.SysMenu.AnyAsync(x => x.Code == code && (menuId == null || x.Id != menuId)))
            throw new BadRequestException("编码已被菜单使用");

        if (await _context.SysPermission.AnyAsync(x => x.Code == code && (permissionId == null || x.Id != permissionId)))
            throw new BadRequestException("编码已被按钮权限使用");
    }

    /// <summary>
    /// 校验上级菜单：必须存在，且不能是自身或自身的子孙菜单（否则菜单树会形成环）
    /// </summary>
    private async Task EnsureValidParentAsync(long? menuId, long parentId)
    {
        var parents = await _context.SysMenu
            .Select(x => new { x.Id, x.ParentId })
            .ToDictionaryAsync(x => x.Id, x => x.ParentId);

        if (!parents.ContainsKey(parentId))
            throw new BadRequestException("上级菜单不存在");

        if (!menuId.HasValue)
            return;

        // 从目标上级向根节点回溯，途经当前菜单即说明形成环
        var visited = new HashSet<long>();
        long? current = parentId;
        while (current.HasValue && visited.Add(current.Value))
        {
            if (current.Value == menuId.Value)
                throw new BadRequestException("上级菜单不能是自身或其子菜单");

            current = parents.GetValueOrDefault(current.Value);
        }
    }

    /// <summary>
    /// 构建菜单树
    /// </summary>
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

    /// <summary>
    /// 构建路由树
    /// </summary>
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
    public bool IsExternal { get; set; }
    public bool IsIframe { get; set; }
    public bool IsFullPage { get; set; }
    public bool KeepAlive { get; set; }
    public string? Link { get; set; }
    public string? Roles { get; set; }
    public bool ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool FixedTab { get; set; }
    public bool IsHideTab { get; set; }
    public string? ActivePath { get; set; }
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
    public string? Link { get; set; }
    public bool? IsIframe { get; set; }
    public bool? KeepAlive { get; set; }
    public bool? IsHide { get; set; }
    public bool? IsHideTab { get; set; }
    public bool? IsFullPage { get; set; }
    public bool? ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool? FixedTab { get; set; }
    public string? ActivePath { get; set; }
    public string[]? Roles { get; set; }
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
/// 新增/更新菜单请求
/// </summary>
public class UpdateMenuRequest
{
    public long? Id { get; set; }
    public long? ParentId { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }
    public string? Path { get; set; }
    public string? Component { get; set; }
    public string? Icon { get; set; }
    public int? Sort { get; set; }
    public bool? IsVisible { get; set; }
    public bool? IsExternal { get; set; }
    public bool? IsIframe { get; set; }
    public bool? IsFullPage { get; set; }
    public bool? KeepAlive { get; set; }
    public string? Link { get; set; }
    public string? Roles { get; set; }
    public bool? ShowBadge { get; set; }
    public string? ShowTextBadge { get; set; }
    public bool? FixedTab { get; set; }
    public bool? IsHideTab { get; set; }
    public string? ActivePath { get; set; }
    public ActiveStatus? Status { get; set; }
}

/// <summary>
/// 更新菜单响应
/// </summary>
public class UpdateMenuResponse
{
    public long Id { get; set; }
}

/// <summary>
/// 新增/更新权限请求
/// </summary>
public class UpdatePermissionRequest
{
    public long? Id { get; set; }
    public long? MenuId { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }
    public int? Sort { get; set; }
    public string? Description { get; set; }
    public ActiveStatus? Status { get; set; }
}

/// <summary>
/// 更新权限响应
/// </summary>
public class UpdatePermissionResponse
{
    public long Id { get; set; }
}

#endregion
