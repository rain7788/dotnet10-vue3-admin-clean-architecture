using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class SysUserServiceTests
{
    [Fact]
    public async Task NonSuperAdmin_CannotModifySuperAdmin()
    {
        using var db = new TestDatabase();
        var root = db.AddUser("root", isSuper: true);
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = root.Id, Password = "hijacked" }));

        await using var verify = db.CreateDbContext();
        Assert.Equal(root.Password, (await verify.SysUser.SingleAsync(x => x.Id == root.Id)).Password);
    }

    [Fact]
    public async Task AddAndEdit_RequireTheirOwnButtonPermission()
    {
        using var db = new TestDatabase();
        var target = db.AddUser("target");
        var editorOnly = db.AddUserWithGrants("editor", "system:user:edit");
        using var scope = new AdminScope(db, editorOnly);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Username = "new-user", Password = "pwd" }));

        await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, RealName = "Renamed" });
        await using var verify = db.CreateDbContext();
        Assert.Equal("Renamed", (await verify.SysUser.SingleAsync(x => x.Id == target.Id)).RealName);
    }

    [Fact]
    public async Task NonSuperAdmin_CannotAssignRoleTheyDoNotHold()
    {
        using var db = new TestDatabase();
        var target = db.AddUser("target");
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        var powerful = db.AddRole("R_POWERFUL");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, RoleIds = [powerful.Id] }));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = editor.Id, RoleIds = [powerful.Id] }));
    }

    [Fact]
    public async Task NonSuperAdmin_CanAssignRoleTheyHold()
    {
        using var db = new TestDatabase();
        var target = db.AddUser("target");
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        await using var lookup = db.CreateDbContext();
        var editorRoleId = (await lookup.SysRole.SingleAsync(x => x.Code == "R_editor")).Id;
        using var scope = new AdminScope(db, editor);

        await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, RoleIds = [editorRoleId] });

        await using var verify = db.CreateDbContext();
        Assert.Equal([editorRoleId], await verify.SysUserRole.Where(x => x.UserId == target.Id).Select(x => x.RoleId).ToListAsync());
    }

    [Fact]
    public async Task UnknownRole_RejectsWholeUpdate()
    {
        using var db = new TestDatabase();
        var root = db.AddUser("root", isSuper: true);
        var target = db.AddUser("target");
        using var scope = new AdminScope(db, root);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, RealName = "Changed", RoleIds = [123456789] }));

        await using var verify = db.CreateDbContext();
        Assert.Null((await verify.SysUser.SingleAsync(x => x.Id == target.Id)).RealName);
    }

    [Fact]
    public async Task ReplacingRoles_KeepsUnchangedAssignments()
    {
        using var db = new TestDatabase();
        var root = db.AddUser("root", isSuper: true);
        var target = db.AddUser("target");
        var keep = db.AddRole("R_KEEP");
        var drop = db.AddRole("R_DROP");
        var add = db.AddRole("R_ADD");
        db.AssignRole(target, keep);
        db.AssignRole(target, drop);
        using var scope = new AdminScope(db, root);

        await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, RoleIds = [keep.Id, add.Id] });

        await using var verify = db.CreateDbContext();
        var roleIds = await verify.SysUserRole.Where(x => x.UserId == target.Id).Select(x => x.RoleId).ToListAsync();
        Assert.Equal(new[] { keep.Id, add.Id }.Order(), roleIds.Order());
    }

    [Fact]
    public async Task CurrentUser_CannotDeleteThemselves()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:user:delete");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Users.DeleteUserAsync(editor.Id));
    }

    [Fact]
    public async Task NonSuperAdmin_CannotResetPasswordOfUserWithRoleTheyDoNotHold()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        var manager = db.AddUserWithGrants("manager", "system:user:edit", "system:role:edit", "system:menu:edit");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = manager.Id, Password = "hijacked" }));

        await using var verify = db.CreateDbContext();
        Assert.Equal(manager.Password, (await verify.SysUser.SingleAsync(x => x.Id == manager.Id)).Password);
    }

    [Fact]
    public async Task NonSuperAdmin_CannotManageUserWhoseExtraRoleIsDisabled()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        var target = db.AddUser("target");
        db.AssignRole(target, db.AddRole("R_DORMANT", ActiveStatus.不可用));
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, Password = "hijacked" }));
    }

    [Fact]
    public async Task NonSuperAdmin_CannotDeleteUserWithRoleTheyDoNotHold()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:user:delete");
        var manager = db.AddUserWithGrants("manager", "system:role:delete");
        using var scope = new AdminScope(db, editor);

        await Assert.ThrowsAsync<ForbiddenException>(() => scope.Users.DeleteUserAsync(manager.Id));

        await using var verify = db.CreateDbContext();
        Assert.True(await verify.SysUser.AnyAsync(x => x.Id == manager.Id));
    }

    [Fact]
    public async Task NonSuperAdmin_CanManageUserWithinTheirRoles()
    {
        using var db = new TestDatabase();
        var editor = db.AddUserWithGrants("editor", "system:user:edit");
        var target = db.AddUser("target");
        await using (var lookup = db.CreateDbContext())
        {
            var editorRole = await lookup.SysRole.SingleAsync(x => x.Code == "R_editor");
            db.AssignRole(target, editorRole);
        }
        using var scope = new AdminScope(db, editor);

        await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = target.Id, Password = "new-password" });

        await using var verify = db.CreateDbContext();
        Assert.NotEqual(target.Password, (await verify.SysUser.SingleAsync(x => x.Id == target.Id)).Password);
    }
}
