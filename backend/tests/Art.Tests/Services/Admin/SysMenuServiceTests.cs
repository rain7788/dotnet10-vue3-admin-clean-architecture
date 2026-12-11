using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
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
    public async Task UpdateMenu_RejectsCreatingMenuWithoutId()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Name = "非法新增菜单" }));

        Assert.Equal("内置菜单由代码声明，仅支持编辑已有菜单的展示与排序", ex.Message);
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
        var menu = db.AddMenu("user");
        using var scope = new AdminScope(db, admin);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = menu.Id, ParentId = 123456 }));

        Assert.Equal("上级菜单不存在", ex.Message);
    }

    [Fact]
    public async Task UpdateMenu_CanMoveUnderSibling_AndPromoteToRoot()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        var system = db.AddMenu("system");
        var user = db.AddMenu("user", system.Id);
        var role = db.AddMenu("role", system.Id);
        using var scope = new AdminScope(db, admin);

        await scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = role.Id, ParentId = user.Id, UpdateParent = true });

        await using (var context = db.CreateDbContext())
            Assert.Equal(user.Id, (await context.SysMenu.SingleAsync(x => x.Id == role.Id)).ParentId);

        await scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = role.Id, ParentId = null, UpdateParent = true });

        await using (var context = db.CreateDbContext())
            Assert.Null((await context.SysMenu.SingleAsync(x => x.Id == role.Id)).ParentId);
    }

    [Fact]
    public async Task UpdateMenu_NonSuperWithMenuEditCanUpdateDisplayAndSortOnly()
    {
        using var db = new TestDatabase();
        var actor = db.AddUserWithGrants("operator", PermissionCodes.MenuEdit, "dashboard");
        await using var context = db.CreateDbContext();
        var dashboard = await context.SysMenu.SingleAsync(x => x.Code == "dashboard");
        dashboard.Path = "/dashboard";
        dashboard.Component = "/index/index";
        await context.SaveChangesAsync();

        using var scope = new AdminScope(db, actor);
        await scope.Menus.UpdateMenuAsync(new UpdateMenuRequest
        {
            Id = dashboard.Id,
            Name = "工作台总览",
            Icon = "ri:compass-line",
            Sort = 9,
            IsVisible = false
        });

        await using var check = db.CreateDbContext();
        var updated = await check.SysMenu.SingleAsync(x => x.Id == dashboard.Id);
        Assert.Equal("工作台总览", updated.Name);
        Assert.Equal("ri:compass-line", updated.Icon);
        Assert.Equal(9, updated.Sort);
        Assert.False(updated.IsVisible);
        Assert.Equal("dashboard", updated.Code);
        Assert.Equal("/dashboard", updated.Path);
        Assert.Equal("/index/index", updated.Component);
    }

    [Fact]
    public async Task UpdateMenu_WithoutMenuEditPermissionIsForbidden()
    {
        using var db = new TestDatabase();
        var actor = db.AddUserWithGrants("viewer", PermissionCodes.MenuPage);
        await using var context = db.CreateDbContext();
        var menu = await context.SysMenu.SingleAsync(x => x.Code == PermissionCodes.MenuPage);
        using var scope = new AdminScope(db, actor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Menus.UpdateMenuAsync(new UpdateMenuRequest { Id = menu.Id, Name = "越权修改" }));
    }
}
