using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Common;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 将代码声明的内置菜单与按钮权限幂等同步到数据库：
/// - 新增代码定义但库中缺失的菜单与权限；
/// - 同步已有菜单的路由/组件等技术字段，保留管理员在后台自定义的显示名称、图标、排序、分组与可见性；
/// - 清理已从代码移除的过期菜单、权限及其角色关联；
/// - 确保超级管理员角色自动拥有全部内置菜单与权限绑定。
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class BuiltinMenuSyncService
{
    private readonly ArtDbContext _context;

    public BuiltinMenuSyncService(ArtDbContext context)
    {
        _context = context;
    }

    public async Task<BuiltinMenuSyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        var manifestMenus = BuiltinMenuManifest.Menus;
        var manifestPerms = BuiltinMenuManifest.Permissions;
        var manifestMenuCodes = manifestMenus.Select(x => x.Code).ToHashSet(StringComparer.Ordinal);
        var manifestPermCodes = manifestPerms.Select(x => x.Code).ToHashSet(StringComparer.Ordinal);

        var existingMenus = await _context.SysMenu.ToListAsync(cancellationToken);
        var existingPerms = await _context.SysPermission.ToListAsync(cancellationToken);

        var menuByCode = existingMenus.ToDictionary(x => x.Code, StringComparer.Ordinal);
        var usedMenuIds = existingMenus.Select(x => x.Id).ToHashSet();
        var permByCode = existingPerms.ToDictionary(x => x.Code, StringComparer.Ordinal);
        var usedPermIds = existingPerms.Select(x => x.Id).ToHashSet();

        var obsoleteMenuIds = existingMenus
            .Where(x => !manifestMenuCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToHashSet();

        var insertedMenus = 0;
        var updatedMenus = 0;

        // 1. 按父级优先顺序幂等同步内置菜单
        foreach (var def in manifestMenus)
        {
            long? resolvedParentId = def.ParentCode == null
                ? null
                : menuByCode[def.ParentCode].Id;

            if (!menuByCode.TryGetValue(def.Code, out var menu))
            {
                menu = new SysMenu
                {
                    ParentId = resolvedParentId,
                    Name = def.DefaultName,
                    Code = def.Code,
                    Path = def.Path,
                    Component = def.Component,
                    Icon = def.DefaultIcon,
                    Sort = def.DefaultSort,
                    IsVisible = def.DefaultIsVisible,
                    KeepAlive = true,
                    FixedTab = def.FixedTab,
                    Status = ActiveStatus.正常
                };
                if (usedMenuIds.Add(def.Id))
                    menu.Id = def.Id;
                else
                    usedMenuIds.Add(menu.Id);
                _context.SysMenu.Add(menu);
                menuByCode[def.Code] = menu;
                insertedMenus++;
                continue;
            }

            var changed = false;
            if (menu.Path != def.Path)
            {
                menu.Path = def.Path;
                changed = true;
            }

            if (menu.Component != def.Component)
            {
                menu.Component = def.Component;
                changed = true;
            }

            if (menu.Status != ActiveStatus.正常)
            {
                menu.Status = ActiveStatus.正常;
                changed = true;
            }

            // 如果原父菜单已被移除，自动回正到代码声明的默认父级，避免成为孤立节点
            if (menu.ParentId.HasValue && obsoleteMenuIds.Contains(menu.ParentId.Value))
            {
                menu.ParentId = resolvedParentId;
                changed = true;
            }

            if (changed)
            {
                menu.UpdatedTime = DateTime.Now;
                updatedMenus++;
            }
        }

        // 2. 幂等同步内置按钮权限
        var insertedPerms = 0;
        var updatedPerms = 0;
        foreach (var def in manifestPerms)
        {
            var menuId = menuByCode[def.MenuCode].Id;
            if (!permByCode.TryGetValue(def.Code, out var perm))
            {
                perm = new SysPermission
                {
                    MenuId = menuId,
                    Name = def.Name,
                    Code = def.Code,
                    Sort = def.Sort,
                    Status = ActiveStatus.正常
                };
                if (usedPermIds.Add(def.Id))
                    perm.Id = def.Id;
                else
                    usedPermIds.Add(perm.Id);
                _context.SysPermission.Add(perm);
                permByCode[def.Code] = perm;
                insertedPerms++;
                continue;
            }

            var changed = false;
            if (perm.MenuId != menuId)
            {
                perm.MenuId = menuId;
                changed = true;
            }

            if (perm.Name != def.Name)
            {
                perm.Name = def.Name;
                changed = true;
            }

            if (perm.Sort != def.Sort)
            {
                perm.Sort = def.Sort;
                changed = true;
            }

            if (perm.Status != ActiveStatus.正常)
            {
                perm.Status = ActiveStatus.正常;
                changed = true;
            }

            if (changed)
                updatedPerms++;
        }

        // 3. 清理代码清单之外的过期权限与菜单（含角色关联）
        var obsoletePerms = existingPerms.Where(x => !manifestPermCodes.Contains(x.Code)).ToList();
        var obsoletePermIds = obsoletePerms.Select(x => x.Id).ToList();
        if (obsoletePermIds.Count > 0)
        {
            var staleRolePerms = await _context.SysRolePermission
                .Where(x => obsoletePermIds.Contains(x.PermissionId))
                .ToListAsync(cancellationToken);
            if (staleRolePerms.Count > 0)
                _context.SysRolePermission.RemoveRange(staleRolePerms);

            _context.SysPermission.RemoveRange(obsoletePerms);
        }

        var obsoleteMenus = existingMenus.Where(x => obsoleteMenuIds.Contains(x.Id)).ToList();
        if (obsoleteMenus.Count > 0)
        {
            var staleRoleMenus = await _context.SysRoleMenu
                .Where(x => obsoleteMenuIds.Contains(x.MenuId))
                .ToListAsync(cancellationToken);
            if (staleRoleMenus.Count > 0)
                _context.SysRoleMenu.RemoveRange(staleRoleMenus);

            _context.SysMenu.RemoveRange(obsoleteMenus);
        }

        // 4. 确保超级管理员角色绑定全部内置菜单与权限
        var superRole = await _context.SysRole
            .FirstOrDefaultAsync(x => x.Code == BuiltinMenuManifest.SuperAdminRoleCode, cancellationToken);
        if (superRole != null)
        {
            var currentMenuIds = await _context.SysRoleMenu
                .Where(x => x.RoleId == superRole.Id)
                .Select(x => x.MenuId)
                .ToListAsync(cancellationToken);
            var currentMenuSet = currentMenuIds.ToHashSet();

            foreach (var def in manifestMenus)
            {
                var menuId = menuByCode[def.Code].Id;
                if (currentMenuSet.Add(menuId))
                    _context.SysRoleMenu.Add(new SysRoleMenu { RoleId = superRole.Id, MenuId = menuId });
            }

            var currentPermIds = await _context.SysRolePermission
                .Where(x => x.RoleId == superRole.Id)
                .Select(x => x.PermissionId)
                .ToListAsync(cancellationToken);
            var currentPermSet = currentPermIds.ToHashSet();

            foreach (var def in manifestPerms)
            {
                var permId = permByCode[def.Code].Id;
                if (currentPermSet.Add(permId))
                    _context.SysRolePermission.Add(new SysRolePermission { RoleId = superRole.Id, PermissionId = permId });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new BuiltinMenuSyncResult(
            insertedMenus,
            updatedMenus,
            obsoleteMenus.Count,
            insertedPerms,
            updatedPerms,
            obsoletePerms.Count);
    }
}

public sealed record BuiltinMenuSyncResult(
    int InsertedMenus,
    int UpdatedMenus,
    int PrunedMenus,
    int InsertedPermissions,
    int UpdatedPermissions,
    int PrunedPermissions);
