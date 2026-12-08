using Art.Domain.Enums;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Xunit;

namespace Art.Tests.Framework.Authorization;

public class PermissionCheckerTests
{
    [Fact]
    public async Task Grants_IncludeMenuAndButtonCodesFromEnabledRoles()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var role = db.AddRole("R_OPERATOR");
        var menu = db.AddMenu("user");
        var permission = db.AddPermission(menu.Id, "system:user:add");
        db.AssignRole(user, role);
        db.GrantMenu(role, menu);
        db.GrantPermission(role, permission);

        await using var context = db.CreateDbContext();
        var grants = await new PermissionChecker(context, new RequestContext()).GetGrantsAsync(user.Id);

        Assert.Equal(["system:user:add", "user"], grants.Codes.Order());
        Assert.Contains(role.Id, grants.RoleIds);
    }

    [Fact]
    public async Task DisabledRole_GrantsNothing()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var role = db.AddRole("R_DISABLED", ActiveStatus.不可用);
        var menu = db.AddMenu("user");
        db.AssignRole(user, role);
        db.GrantMenu(role, menu);
        db.GrantPermission(role, db.AddPermission(menu.Id, "system:user:add"));

        await using var context = db.CreateDbContext();
        var grants = await new PermissionChecker(context, new RequestContext()).GetGrantsAsync(user.Id);

        Assert.Empty(grants.RoleIds);
        Assert.Empty(grants.Codes);
    }

    [Fact]
    public async Task DisabledMenuAndPermission_AreExcluded()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var role = db.AddRole("R_OPERATOR");
        var disabledMenu = db.AddMenu("log", status: ActiveStatus.不可用);
        var enabledMenu = db.AddMenu("user");
        db.AssignRole(user, role);
        db.GrantMenu(role, disabledMenu);
        db.GrantMenu(role, enabledMenu);
        db.GrantPermission(role, db.AddPermission(enabledMenu.Id, "system:user:delete", ActiveStatus.不可用));

        await using var context = db.CreateDbContext();
        var grants = await new PermissionChecker(context, new RequestContext()).GetGrantsAsync(user.Id);

        Assert.Equal(["user"], grants.Codes);
    }

    [Fact]
    public async Task ButtonUnderDisabledMenu_IsExcluded()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var role = db.AddRole("R_OPERATOR");
        var userMenu = db.AddMenu("user", status: ActiveStatus.不可用);
        db.AssignRole(user, role);
        db.GrantPermission(role, db.AddPermission(userMenu.Id, "system:user:delete"));
        await using var context = db.CreateDbContext();
        var checker = new PermissionChecker(context, new RequestContext { Id = user.Id });

        var grants = await checker.GetGrantsAsync(user.Id);

        Assert.Empty(grants.Codes);
        Assert.Empty(grants.PermissionIds);
        Assert.False(await checker.HasAnyAsync(["system:user:delete"]));
    }

    [Fact]
    public async Task MenusAndButtonsUnderDisabledParent_AreExcluded()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("operator");
        var role = db.AddRole("R_OPERATOR");
        var system = db.AddMenu("system", status: ActiveStatus.不可用);
        var userMenu = db.AddMenu("user", system.Id);
        var other = db.AddMenu("dashboard");
        db.AssignRole(user, role);
        db.GrantMenu(role, userMenu);
        db.GrantMenu(role, other);
        db.GrantPermission(role, db.AddPermission(userMenu.Id, "system:user:add"));

        await using var context = db.CreateDbContext();
        var grants = await new PermissionChecker(context, new RequestContext()).GetGrantsAsync(user.Id);

        Assert.Equal(["dashboard"], grants.Codes);
    }

    [Fact]
    public async Task HasAny_SuperAdminAlwaysPasses_AnonymousNeverPasses()
    {
        using var db = new TestDatabase();
        await using var context = db.CreateDbContext();

        var super = new PermissionChecker(context, new RequestContext { Id = 1, IsSuper = true });
        var anonymous = new PermissionChecker(context, new RequestContext());

        Assert.True(await super.HasAnyAsync(["system:user:delete"]));
        Assert.False(await anonymous.HasAnyAsync(["system:user:delete"]));
    }

    [Fact]
    public async Task MenuAncestors_AreIncluded()
    {
        using var db = new TestDatabase();
        var root = db.AddMenu("system");
        var child = db.AddMenu("user", root.Id);
        var grandChild = db.AddMenu("user-detail", child.Id);

        await using var context = db.CreateDbContext();
        var ids = await new PermissionChecker(context, new RequestContext()).GetMenuIdsWithAncestorsAsync([grandChild.Id]);

        Assert.Equal(new[] { root.Id, child.Id, grandChild.Id }.Order(), ids.Order());
    }
}
