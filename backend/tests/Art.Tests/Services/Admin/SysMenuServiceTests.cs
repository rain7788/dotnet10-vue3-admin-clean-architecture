using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class SysMenuServiceTests
{
    [Fact]
    public async Task UserMenu_ExcludesMenusFromDisabledRoles()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var active = db.AddRole("R_ACTIVE");
        var disabled = db.AddRole("R_DISABLED", ActiveStatus.不可用);
        var system = db.AddMenu("system");
        var userMenu = db.AddMenu("user", system.Id);
        var logMenu = db.AddMenu("log", system.Id);
        db.AssignRole(user, active);
        db.AssignRole(user, disabled);
        db.GrantMenu(active, userMenu);
        db.GrantMenu(disabled, logMenu);
        using var scope = new AdminScope(db, user);

        var menus = await scope.Menus.GetUserMenuAsync();

        var root = Assert.Single(menus);
        Assert.Equal("system", root.Name);
        Assert.Equal(["user"], root.Children!.Select(x => x.Name));
    }

    [Fact]
    public async Task UpdateMenu_ParentCannotBeSelf()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var menu = db.AddMenu("system");
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = menu.Id, ParentId = menu.Id }));

        Assert.Equal("上级菜单不能是自身或其子菜单", ex.Message);
    }

    [Fact]
    public async Task UpdateMenu_ParentCannotBeDescendant()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var system = db.AddMenu("system");
        var user = db.AddMenu("user", system.Id);
        var detail = db.AddMenu("user-detail", user.Id);
        using var scope = new AdminScope(db, admin);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = system.Id, ParentId = detail.Id }));

        await using var context = db.CreateDbContext();
        Assert.Null((await context.SysMenu.SingleAsync(x => x.Id == system.Id)).ParentId);
    }

    [Fact]
    public async Task UpdateMenu_ParentMustExist()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Name = "新菜单", Code = "new-menu", ParentId = 123456 }));

        Assert.Equal("上级菜单不存在", ex.Message);
    }

    [Fact]
    public async Task UpdateMenu_CanMoveUnderSibling()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var system = db.AddMenu("system");
        var user = db.AddMenu("user", system.Id);
        var role = db.AddMenu("role", system.Id);
        using var scope = new AdminScope(db, admin);

        await scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = role.Id, ParentId = user.Id });

        await using var context = db.CreateDbContext();
        Assert.Equal(user.Id, (await context.SysMenu.SingleAsync(x => x.Id == role.Id)).ParentId);
    }

    [Fact]
    public async Task UpdatePermission_MenuMustExist()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdatePermissionAsync(new UpdatePermissionRequest { MenuId = 123456, Name = "新增", Code = "system:x:add" }));

        Assert.Equal("所属菜单不存在", ex.Message);
    }

    [Fact]
    public async Task UpdateMenu_NonSuperCannotRenameCodeToGainButtonPermission()
    {
        using var db = new TestDatabase();
        var userMenu = db.AddMenu(PermissionCodes.UserPage);
        db.AddPermission(userMenu.Id, PermissionCodes.UserDelete);
        var actor = db.AddUserWithGrants("operator", PermissionCodes.MenuEdit, "dashboard");
        await using (var context = db.CreateDbContext())
        {
            var dashboard = await context.SysMenu.SingleAsync(x => x.Code == "dashboard");
            using var scope = new AdminScope(db, actor);

            await Assert.ThrowsAsync<ForbiddenException>(() =>
                scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = dashboard.Id, Code = PermissionCodes.UserDelete }));
        }

        using var verify = new AdminScope(db, actor);
        Assert.False(await verify.Permission.HasAnyAsync([PermissionCodes.UserDelete]));
        await using var check = db.CreateDbContext();
        Assert.True(await check.SysMenu.AnyAsync(x => x.Code == "dashboard"));
    }

    [Fact]
    public async Task UpdatePermission_NonSuperCannotRenameCodeToGainPagePermission()
    {
        using var db = new TestDatabase();
        db.AddMenu(PermissionCodes.UserPage);
        var actor = db.AddUserWithGrants("operator", PermissionCodes.MenuEdit, "system:report:export");
        await using var context = db.CreateDbContext();
        var export = await context.SysPermission.SingleAsync(x => x.Code == "system:report:export");
        using var scope = new AdminScope(db, actor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Menus.UpdatePermissionAsync(new UpdatePermissionRequest { Id = export.Id, Code = PermissionCodes.UserPage }));

        Assert.False(await scope.Permission.AllowsAsync(PermissionMeta.Menu(PermissionCodes.UserPage)));
    }

    [Fact]
    public async Task UpdateMenu_NonSuperCanEditOtherFieldsWithUnchangedCode()
    {
        using var db = new TestDatabase();
        var actor = db.AddUserWithGrants("operator", PermissionCodes.MenuEdit, "dashboard");
        await using var context = db.CreateDbContext();
        var dashboard = await context.SysMenu.SingleAsync(x => x.Code == "dashboard");
        using var scope = new AdminScope(db, actor);

        await scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = dashboard.Id, Code = "dashboard", Name = "工作台" });

        await using var check = db.CreateDbContext();
        Assert.Equal("工作台", (await check.SysMenu.SingleAsync(x => x.Id == dashboard.Id)).Name);
    }

    [Fact]
    public async Task UpdateMenu_CodeMustNotCollideWithButtonCode()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var userMenu = db.AddMenu(PermissionCodes.UserPage);
        db.AddPermission(userMenu.Id, PermissionCodes.UserDelete);
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Name = "伪装菜单", Code = PermissionCodes.UserDelete }));

        Assert.Equal("编码已被按钮权限使用", ex.Message);
    }

    [Fact]
    public async Task UpdatePermission_CodeMustNotCollideWithMenuCode()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var userMenu = db.AddMenu(PermissionCodes.UserPage);
        var button = db.AddPermission(userMenu.Id, PermissionCodes.UserDelete);
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdatePermissionAsync(new UpdatePermissionRequest { Id = button.Id, Code = PermissionCodes.UserPage }));

        Assert.Equal("编码已被菜单使用", ex.Message);
    }
}
