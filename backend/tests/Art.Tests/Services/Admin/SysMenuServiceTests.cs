using Art.Domain.Enums;
using Art.Tests.TestSupport;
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
}
