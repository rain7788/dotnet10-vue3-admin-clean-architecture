using System.Reflection;
using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class BuiltinMenuSyncTests
{
    [Fact]
    public void Manifest_CoversEveryDeclaredPermissionCode_WithNoCollisions()
    {
        var fields = typeof(PermissionCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .ToList();

        var declaredPageCodes = fields
            .Where(f => f.Name.EndsWith("Page", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var declaredButtonCodes = fields
            .Where(f => !f.Name.EndsWith("Page", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var menuCodes = BuiltinMenuManifest.Menus.Select(x => x.Code).ToList();
        var permCodes = BuiltinMenuManifest.Permissions.Select(x => x.Code).ToList();

        Assert.Equal(menuCodes.Count, menuCodes.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(permCodes.Count, permCodes.Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(menuCodes.Intersect(permCodes, StringComparer.Ordinal));

        Assert.Equal(BuiltinMenuManifest.Menus.Count, BuiltinMenuManifest.Menus.Select(x => x.Id).Distinct().Count());
        Assert.Equal(BuiltinMenuManifest.Permissions.Count, BuiltinMenuManifest.Permissions.Select(x => x.Id).Distinct().Count());

        var menuCodeSet = menuCodes.ToHashSet(StringComparer.Ordinal);
        var permCodeSet = permCodes.ToHashSet(StringComparer.Ordinal);

        Assert.Subset(menuCodeSet, declaredPageCodes);
        Assert.Subset(permCodeSet, declaredButtonCodes);
        Assert.All(BuiltinMenuManifest.Permissions, p => Assert.Contains(p.MenuCode, menuCodeSet));
        Assert.All(BuiltinMenuManifest.Menus.Where(m => m.ParentCode != null), m => Assert.Contains(m.ParentCode!, menuCodeSet));
    }

    [Fact]
    public async Task Sync_EmptyDatabase_InsertsAllBuiltinMenusPermissionsAndBindsSuperAdmin()
    {
        using var db = new TestDatabase();
        var superRole = db.AddRole(BuiltinMenuManifest.SuperAdminRoleCode);

        await using (var context = db.CreateDbContext())
        {
            var result = await new BuiltinMenuSyncService(context).SyncAsync();
            Assert.Equal(BuiltinMenuManifest.Menus.Count, result.InsertedMenus);
            Assert.Equal(BuiltinMenuManifest.Permissions.Count, result.InsertedPermissions);
            Assert.Equal(0, result.PrunedMenus);
            Assert.Equal(0, result.PrunedPermissions);
        }

        await using var verify = db.CreateDbContext();
        Assert.Equal(BuiltinMenuManifest.Menus.Count, await verify.SysMenu.CountAsync());
        Assert.Equal(BuiltinMenuManifest.Permissions.Count, await verify.SysPermission.CountAsync());
        Assert.Equal(BuiltinMenuManifest.Menus.Count, await verify.SysRoleMenu.CountAsync(x => x.RoleId == superRole.Id));
        Assert.Equal(BuiltinMenuManifest.Permissions.Count, await verify.SysRolePermission.CountAsync(x => x.RoleId == superRole.Id));
    }

    [Fact]
    public async Task Sync_PreservesAdminLayoutCustomizations_WhileSyncingCodeOwnedFields()
    {
        using var db = new TestDatabase();
        await using (var init = db.CreateDbContext())
            await new BuiltinMenuSyncService(init).SyncAsync();

        // 模拟管理员在后台调整了显示名称、图标、排序与可见性，同时库中旧路由已过时
        await using (var mutate = db.CreateDbContext())
        {
            var userMenu = await mutate.SysMenu.SingleAsync(x => x.Code == PermissionCodes.UserPage);
            userMenu.Name = "成员账户";
            userMenu.Icon = "ri:team-line";
            userMenu.Sort = 88;
            userMenu.IsVisible = false;
            userMenu.Path = "/stale/path";
            userMenu.Component = "/stale/component";
            await mutate.SaveChangesAsync();
        }

        await using (var resync = db.CreateDbContext())
        {
            var result = await new BuiltinMenuSyncService(resync).SyncAsync();
            Assert.Equal(0, result.InsertedMenus);
            Assert.Equal(1, result.UpdatedMenus);
        }

        await using var verify = db.CreateDbContext();
        var synced = await verify.SysMenu.SingleAsync(x => x.Code == PermissionCodes.UserPage);
        Assert.Equal("成员账户", synced.Name);
        Assert.Equal("ri:team-line", synced.Icon);
        Assert.Equal(88, synced.Sort);
        Assert.False(synced.IsVisible);
        Assert.Equal("/system/user", synced.Path);
        Assert.Equal("/system/user", synced.Component);
    }

    [Fact]
    public async Task Sync_PrunesObsoleteMenusAndPermissions_AndReparentsOrphans()
    {
        using var db = new TestDatabase();
        var role = db.AddRole("R_CUSTOM");
        var obsoleteDir = db.AddMenu("legacy-template");
        var obsoletePerm = db.AddPermission(obsoleteDir.Id, "system:menu:add");
        db.GrantMenu(role, obsoleteDir);
        db.GrantPermission(role, obsoletePerm);

        await using (var setup = db.CreateDbContext())
        {
            // 模拟某个内置菜单此前被拖到了过期目录下
            setup.SysMenu.Add(new SysMenu
            {
                Id = 1000000000002001,
                ParentId = obsoleteDir.Id,
                Name = "用户管理",
                Code = PermissionCodes.UserPage,
                Path = "user",
                Component = "/system/user",
                Status = ActiveStatus.正常
            });
            await setup.SaveChangesAsync();
        }

        await using (var sync = db.CreateDbContext())
        {
            var result = await new BuiltinMenuSyncService(sync).SyncAsync();
            Assert.Equal(1, result.PrunedMenus);
            Assert.Equal(1, result.PrunedPermissions);
        }

        await using var verify = db.CreateDbContext();
        Assert.False(await verify.SysMenu.AnyAsync(x => x.Code == "legacy-template"));
        Assert.False(await verify.SysPermission.AnyAsync(x => x.Code == "system:menu:add"));
        Assert.False(await verify.SysRoleMenu.AnyAsync(x => x.MenuId == obsoleteDir.Id));
        Assert.False(await verify.SysRolePermission.AnyAsync(x => x.PermissionId == obsoletePerm.Id));

        var accessDir = await verify.SysMenu.SingleAsync(x => x.Code == "system-access");
        var userMenu = await verify.SysMenu.SingleAsync(x => x.Code == PermissionCodes.UserPage);
        Assert.Equal(accessDir.Id, userMenu.ParentId);
    }
}
