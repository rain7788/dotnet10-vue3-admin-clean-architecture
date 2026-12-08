using Art.Api.Routes.Admin.System;
using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Infra.Extensions;
using Art.Infra.Framework;
using Art.Infra.Framework.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Art.Tests.Api;

/// <summary>
/// 后台接口必须显式声明权限，避免新增接口时遗漏后端鉴权
/// </summary>
public class AdminRoutePermissionTests
{
    /// <summary>
    /// 只要求登录、不要求具体权限的后台接口（个人信息、修改自己的密码、当前用户菜单等）
    /// </summary>
    private static readonly HashSet<string> LoginOnlyRoutes =
    [
        "GET /admin/system/user/info",
        "POST /admin/system/user/password",
        "GET /admin/system/menu/user"
    ];

    [Fact]
    public void AdminEndpoints_DeclarePermission_OrAreExplicitlyLoginOnly()
    {
        var endpoints = GetAdminEndpoints();
        Assert.NotEmpty(endpoints);

        var missing = endpoints
            .Where(x => !x.IsAnonymous && !x.HasPermission && !LoginOnlyRoutes.Contains(x.Route))
            .Select(x => x.Route)
            .ToList();

        Assert.True(missing.Count == 0, $"以下后台接口缺少 RequirePermission：{string.Join(", ", missing)}");
    }

    [Fact]
    public void LoginOnlyAllowList_HasNoStaleEntries()
    {
        var routes = GetAdminEndpoints().Select(x => x.Route).ToHashSet();

        Assert.All(LoginOnlyRoutes, route => Assert.Contains(route, routes));
    }

    [Fact]
    public void Logout_IsAnonymous_AndSkipsBodyLogging()
    {
        // AccessToken 过期后也要能退出；请求体携带 RefreshToken，不能写入日志
        var logout = GetAdminEndpoints().Single(x => x.Route == "POST /admin/system/user/logout");

        Assert.True(logout.IsAnonymous);
        Assert.True(logout.SkipsBodyLogging);
    }

    private static List<AdminEndpoint> GetAdminEndpoints()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Services.AutoDependencyInjection(typeof(SysUserService).Assembly, typeof(ServiceAttribute).Assembly);
        builder.Services.AddApiRouters(typeof(SysUserRouter).Assembly);
        var app = builder.Build();
        app.ConfigureApiGroups();

        return ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint =>
            {
                var path = "/" + endpoint.RoutePattern.RawText!.TrimStart('/');
                var method = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Single() ?? "ANY";
                return new AdminEndpoint(
                    $"{method} {path}",
                    endpoint.Metadata.GetMetadata<ApiMeta>()?.AuthType == TokenType.无,
                    endpoint.Metadata.GetMetadata<PermissionMeta>() != null,
                    endpoint.Metadata.GetMetadata<SkipBodyLoggingMeta>() != null);
            })
            .Where(x => x.Route.Split(' ')[1].StartsWith("/admin/", StringComparison.Ordinal))
            .ToList();
    }

    private sealed record AdminEndpoint(string Route, bool IsAnonymous, bool HasPermission, bool SkipsBodyLogging);
}
