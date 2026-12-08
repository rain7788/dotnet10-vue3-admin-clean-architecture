using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class SysRoleServiceTests
{
    [Fact]
    public async Task NonSuperAdmin_CannotGrantPermissionTheyDoNotHave()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:role:edit");
        var role = db.AddRole("R_TARGET");
        var menu = db.AddMenu("user");
        var delete = db.AddPermission(menu.Id, "system:user:delete");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Id = role.Id, PermissionIds = [delete.Id] }));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Id = role.Id, MenuIds = [menu.Id] }));
    }

    [Fact]
    public async Task NonSuperAdmin_CanGrantOwnPermissionAndParentMenus()
    {
        using var db = new TestDatabase();
        var editor = db.AddUser("editor");
        var editorRole = db.AddRole("R_EDITOR");
        var system = db.AddMenu("system");
        var roleMenu = db.AddMenu("role", system.Id);
        var roleEdit = db.AddPermission(roleMenu.Id, "system:role:edit");
        db.AssignRole(editor, editorRole);
        db.GrantMenu(editorRole, roleMenu);
        db.GrantPermission(editorRole, roleEdit);
        var target = db.AddRole("R_TARGET");
        using var scope = new AdminScope(db, editor);

        await scope.Roles.UpdateRoleAsync(new UpdateRoleRequest
        {
            Id = target.Id,
            MenuIds = [system.Id, roleMenu.Id],
            PermissionIds = [roleEdit.Id]
        });

        await using var verify = db.CreateDbContext();
        Assert.Equal(2, await verify.SysRoleMenu.CountAsync(x => x.RoleId == target.Id));
        Assert.Equal(1, await verify.SysRolePermission.CountAsync(x => x.RoleId == target.Id));
    }

    [Fact]
    public async Task NonSuperAdmin_CannotEditRoleWithGrantsTheyDoNotHold()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:role:edit");
        var target = db.AddRole("R_TARGET");
        var logMenu = db.AddMenu("log");
        db.GrantMenu(target, logMenu);
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Id = target.Id, Status = ActiveStatus.不可用, MenuIds = [] }));

        await using var verify = db.CreateDbContext();
        Assert.Equal(ActiveStatus.正常, (await verify.SysRole.SingleAsync(x => x.Id == target.Id)).Status);
        Assert.True(await verify.SysRoleMenu.AnyAsync(x => x.RoleId == target.Id && x.MenuId == logMenu.Id));
    }

    [Fact]
    public async Task NonSuperAdmin_CannotDeleteRoleWithGrantsTheyDoNotHold()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:role:delete");
        var target = db.AddRole("R_TARGET");
        var userMenu = db.AddMenu("user");
        db.GrantPermission(target, db.AddPermission(userMenu.Id, "system:user:delete"));
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() => scope.Roles.DeleteRoleAsync(target.Id));

        await using var verify = db.CreateDbContext();
        Assert.True(await verify.SysRole.AnyAsync(x => x.Id == target.Id));
    }

    [Fact]
    public async Task NonSuperAdmin_CanEditRoleWithinTheirGrants()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:role:edit", "log");
        var target = db.AddRole("R_TARGET");
        await using (var lookup = db.CreateDbContext())
            db.GrantMenu(target, await lookup.SysMenu.SingleAsync(x => x.Code == "log"));
        using var scope = new AdminScope(db, editor);

        await scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Id = target.Id, Name = "Renamed" });

        await using var verify = db.CreateDbContext();
        Assert.Equal("Renamed", (await verify.SysRole.SingleAsync(x => x.Id == target.Id)).Name);
    }

    [Fact]
    public async Task NewRole_RequiresAddPermission_AndSavesGrantsTogether()
    {
        using var db = new TestDatabase();
        var root = db.AddUser("root", isSuper: true);
        var editorOnly = db.AddUserWithGrants("editor", "system:role:edit");
        var menu = db.AddMenu("user");

        using (var denied = new AdminScope(db, editorOnly))
        {
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                denied.Roles.UpdateRoleAsync(new UpdateRoleRequest { Name = "New", Code = "R_NEW" }));
        }

        using var scope = new AdminScope(db, root);
        var response = await scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Name = "New", Code = "R_NEW", MenuIds = [menu.Id] });

        await using var verify = db.CreateDbContext();
        Assert.True(await verify.SysRoleMenu.AnyAsync(x => x.RoleId == response.Id && x.MenuId == menu.Id));
    }

    [Fact]
    public async Task UnknownMenu_RejectsWholeUpdate()
    {
        using var db = new TestDatabase();
        var root = db.AddUser("root", isSuper: true);
        var target = db.AddRole("R_TARGET");
        using var scope = new AdminScope(db, root);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Roles.UpdateRoleAsync(new UpdateRoleRequest { Id = target.Id, Status = ActiveStatus.不可用, MenuIds = [987654321] }));

        await using var verify = db.CreateDbContext();
        Assert.Equal(ActiveStatus.正常, (await verify.SysRole.SingleAsync(x => x.Id == target.Id)).Status);
    }
}
