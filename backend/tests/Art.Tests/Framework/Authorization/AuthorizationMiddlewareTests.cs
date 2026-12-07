using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Xunit;

namespace Art.Tests.Framework.Authorization;

public class AuthorizationMiddlewareTests
{
    private static readonly ApiMeta AdminGroup = new() { AuthType = TokenType.平台端 };

    [Fact]
    public async Task UserWithoutPermission_IsForbidden()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUserWithGrants("viewer", "user"));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.InvokeAsync(token, AdminGroup, new PermissionMeta("system:user:delete")));
    }

    [Fact]
    public async Task UserWithAnyRequiredPermission_PassesThrough()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUserWithGrants("editor", "system:user:edit"));

        var result = await harness.InvokeAsync(token, AdminGroup, new PermissionMeta("system:user:add", "system:user:edit"));

        Assert.True(result.NextCalled);
    }

    [Fact]
    public async Task SuperAdmin_BypassesPermissionCheck()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("root", isSuper: true));

        var result = await harness.InvokeAsync(token, AdminGroup, new PermissionMeta("system:user:delete"));

        Assert.True(result.NextCalled);
        Assert.True(result.RequestContext.IsSuper);
    }

    [Fact]
    public async Task DisabledRole_IsRejectedImmediately()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var user = db.AddUserWithGrants("editor", "system:user:edit");
        var token = await harness.LoginAsync(user);
        var meta = new PermissionMeta("system:user:edit");

        Assert.True((await harness.InvokeAsync(token, AdminGroup, meta)).NextCalled);

        await using (var context = db.CreateDbContext())
        {
            var role = context.SysRole.Single(x => x.Code == "R_editor");
            role.Status = ActiveStatus.不可用;
            await context.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(token, AdminGroup, meta));
    }

    [Fact]
    public async Task PermissionEndpoint_RequiresLogin_EvenIfMarkedAnonymous()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            harness.InvokeAsync(null, new ApiMeta { AuthType = TokenType.无 }, new PermissionMeta("user")));
    }

    [Fact]
    public async Task LoginOnlyEndpoint_AllowsAnyAdmin()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("plain"));

        var result = await harness.InvokeAsync(token, AdminGroup);

        Assert.True(result.NextCalled);
    }
}
