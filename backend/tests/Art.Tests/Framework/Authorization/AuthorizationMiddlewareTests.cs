using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Cache;
using Art.Infra.Common;
using Art.Infra.Framework;
using Art.Infra.Framework.Routes;
using Art.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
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
            harness.InvokeAsync(token, AdminGroup, PermissionMeta.Button("system:user:delete")));
    }

    [Fact]
    public async Task UserWithAnyRequiredPermission_PassesThrough()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUserWithGrants("editor", "system:user:edit"));

        var result = await harness.InvokeAsync(token, AdminGroup, PermissionMeta.Button("system:user:add", "system:user:edit"));

        Assert.True(result.NextCalled);
    }

    [Fact]
    public async Task SuperAdmin_BypassesPermissionCheck()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("root", isSuper: true));

        var result = await harness.InvokeAsync(token, AdminGroup, PermissionMeta.Button("system:user:delete"));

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
        var meta = PermissionMeta.Button("system:user:edit");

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
            harness.InvokeAsync(null, new ApiMeta { AuthType = TokenType.无 }, PermissionMeta.Menu("user")));
    }

    [Fact]
    public async Task LoginOnlyEndpoint_AllowsAnyAdmin()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("plain"));

        var result = await harness.InvokeAsync(token, AdminGroup, PermissionMeta.AnyAdmin);

        Assert.True(result.NextCalled);
    }

    [Fact]
    public async Task MissingRuleAndSuperAdminOnly_RejectOrdinaryAdmins()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var ordinary = await harness.LoginAsync(db.AddUserWithGrants("viewer", "user"));
        var super = await harness.LoginAsync(db.AddUser("root", isSuper: true));

        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(ordinary, AdminGroup));
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(ordinary, AdminGroup, PermissionMeta.SuperAdmin));
        Assert.True((await harness.InvokeAsync(super, AdminGroup)).NextCalled);
        Assert.True((await harness.InvokeAsync(super, AdminGroup, PermissionMeta.SuperAdmin)).NextCalled);
        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(null, AdminGroup, PermissionMeta.AnyAdmin));
    }

    [Fact]
    public async Task MenuAndButtonCodes_CannotGrantEachOther()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUserWithGrants("viewer", "user", "system:user:edit"));

        Assert.True((await harness.InvokeAsync(token, AdminGroup, PermissionMeta.Menu("role", "user"))).NextCalled);
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(token, AdminGroup, PermissionMeta.Button("user")));
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(token, AdminGroup, PermissionMeta.Menu("system:user:edit")));
    }

    [Fact]
    public async Task PermissionEndpoint_RequiresPlatformToken_EvenOnClientGroup()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var adminToken = await harness.LoginAsync(db.AddUserWithGrants("viewer", "user"));
        var clientToken = "sc_client_token";
        harness.Cache.TrySetUser(TokenHelper.Hash(clientToken), new CachedUserInfo
        {
            PlayerId = 99,
            TokenType = TokenType.玩家端,
            ExpiresAt = DateTime.Now.AddHours(1)
        }, TimeSpan.FromMinutes(5));
        var appGroup = new ApiMeta { AuthType = TokenType.玩家端 };

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            harness.InvokeAsync(null, appGroup, PermissionMeta.Menu("user")));
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            harness.InvokeAsync(clientToken, appGroup, PermissionMeta.Menu("user")));
        Assert.True((await harness.InvokeAsync(adminToken, appGroup, PermissionMeta.Menu("user"))).NextCalled);
    }

    [Fact]
    public async Task ForbiddenRequest_LogsDetailsAndPopulatesDiagnosticContext()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db)
        {
            Method = HttpMethods.Delete,
            Path = "/admin/system/user/42"
        };
        var user = db.AddUserWithGrants("viewer", "user");
        var ordinaryToken = await harness.LoginAsync(user);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.InvokeAsync(ordinaryToken, AdminGroup, PermissionMeta.Button("system:user:delete")));

        Assert.Equal(user.Id.ToString(), harness.Diagnostics.Get("UserId"));
        Assert.Equal("viewer", harness.Diagnostics.Get("UserName"));
        var denied = Assert.Single(harness.Logs);
        Assert.Equal(LogLevel.Warning, denied.Level);
        Assert.Equal("DELETE", denied.Properties["RequestMethod"]);
        Assert.Equal("/admin/system/user/42", denied.Properties["RequestPath"]?.ToString());
        Assert.Equal(user.Id, denied.Properties["UserId"]);
        Assert.Equal("default", denied.Properties["TenantId"]?.ToString());
        Assert.Equal("Button", denied.Properties["Access"]?.ToString());
        Assert.Equal("system:user:delete", denied.Properties["Codes"]?.ToString());

        harness.Logs.Clear();
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(ordinaryToken, AdminGroup));
        var undeclared = Assert.Single(harness.Logs);
        Assert.Equal(LogLevel.Warning, undeclared.Level);
        Assert.Equal("未声明", undeclared.Properties["Access"]?.ToString());
        Assert.Equal(string.Empty, undeclared.Properties["Codes"]?.ToString());
    }

    [Fact]
    public async Task EndpointRule_OverridesGroupRule()
    {
        var app = WebApplication.CreateBuilder().Build();
        var group = app.MapGroup("admin/sample")
            .WithMetadata(AdminGroup)
            .RequireMenu("user");
        group.MapGet("list", () => Results.Ok());
        group.MapPost("edit", () => Results.Ok()).RequirePermission("system:user:edit");
        group.MapPost("danger", () => Results.Ok()).RequireSuperAdmin();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(x => x.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(x => "/" + x.RoutePattern.RawText!.TrimStart('/'), x => x.Metadata);

        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var menuOnly = await harness.LoginAsync(db.AddUserWithGrants("viewer", "user"));
        var buttonOnly = await harness.LoginAsync(db.AddUserWithGrants("editor", "system:user:edit"));
        var super = await harness.LoginAsync(db.AddUser("root", isSuper: true));

        Assert.True((await harness.InvokeAsync(menuOnly, endpoints["/admin/sample/list"])).NextCalled);
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(menuOnly, endpoints["/admin/sample/edit"]));
        Assert.True((await harness.InvokeAsync(buttonOnly, endpoints["/admin/sample/edit"])).NextCalled);
        await Assert.ThrowsAsync<ForbiddenException>(() => harness.InvokeAsync(buttonOnly, endpoints["/admin/sample/danger"]));
        Assert.True((await harness.InvokeAsync(super, endpoints["/admin/sample/danger"])).NextCalled);
    }

    [Fact]
    public async Task AllowAnonymous_WorksOnBothEndpointAndGroup()
    {
        var app = WebApplication.CreateBuilder().Build();
        var admin = app.MapGroup("admin").WithMetadata(AdminGroup);
        admin.MapGet("single", () => Results.Ok()).AllowAnonymous();
        var publicGroup = admin.MapGroup("public").AllowAnonymous();
        publicGroup.MapGet("ping", () => Results.Ok());

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(x => x.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(x => "/" + x.RoutePattern.RawText!.TrimStart('/'), x => x.Metadata);

        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);

        Assert.True((await harness.InvokeAsync(null, endpoints["/admin/single"])).NextCalled);
        Assert.True((await harness.InvokeAsync(null, endpoints["/admin/public/ping"])).NextCalled);
    }
}
