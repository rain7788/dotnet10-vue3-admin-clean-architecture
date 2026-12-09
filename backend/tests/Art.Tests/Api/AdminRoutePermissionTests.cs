using Art.Api.Routes.Admin.System;
using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Infra.Extensions;
using Art.Infra.Framework;
using Art.Infra.Framework.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using System.Reflection;
using Xunit;

namespace Art.Tests.Api;

/// <summary>
/// 后台接口必须显式声明权限，避免新增接口时遗漏后端鉴权
/// </summary>
public class AdminRoutePermissionTests
{
    /// <summary>
    /// 无需登录即可访问的后台接口；新增匿名接口必须登记在这里并写明原因
    /// </summary>
    private static readonly HashSet<string> AnonymousRoutes =
    [
        "POST /admin/system/user/login",         // 登录
        "POST /admin/system/user/token/refresh", // AccessToken 过期后凭 RefreshToken 换新
        "POST /admin/system/user/logout"         // AccessToken 过期后凭 RefreshToken 吊销会话
    ];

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
    public void AdminEndpoints_DeclarePermission_OrAreExplicitlyAllowed()
    {
        var endpoints = GetAdminEndpoints();
        Assert.NotEmpty(endpoints);

        var unregisteredAnonymous = endpoints
            .Where(x => x.IsEffectivelyAnonymous && !AnonymousRoutes.Contains(x.Route))
            .Select(x => x.Route)
            .ToList();
        Assert.True(unregisteredAnonymous.Count == 0, $"以下后台接口无需登录但未登记到匿名白名单：{string.Join(", ", unregisteredAnonymous)}");

        var unregisteredLoginOnly = endpoints
            .Where(x => x.Access == AdminAccess.AnyAdmin && !LoginOnlyRoutes.Contains(x.Route))
            .Select(x => x.Route)
            .ToList();
        Assert.True(unregisteredLoginOnly.Count == 0, $"以下后台接口使用 AllowAnyAdmin 但未登记到仅需登录白名单：{string.Join(", ", unregisteredLoginOnly)}");

        var missing = endpoints
            .Where(x => !x.IsEffectivelyAnonymous && x.Access == null)
            .Select(x => x.Route)
            .ToList();
        Assert.True(missing.Count == 0, $"以下后台接口缺少访问规则：{string.Join(", ", missing)}");
    }

    [Fact]
    public void AllowLists_HaveNoStaleEntries()
    {
        var endpoints = GetAdminEndpoints().ToDictionary(x => x.Route);

        Assert.All(AnonymousRoutes, route => Assert.True(
            endpoints.TryGetValue(route, out var endpoint) && endpoint.IsEffectivelyAnonymous,
            $"{route} 不存在或已不是匿名接口"));
        Assert.All(LoginOnlyRoutes, route => Assert.True(
            endpoints.TryGetValue(route, out var endpoint) && !endpoint.IsAnonymous && endpoint.Access == AdminAccess.AnyAdmin,
            $"{route} 不存在、标记了匿名或未声明 AllowAnyAdmin"));
    }

    [Fact]
    public void AdminEndpoints_MatchMenuAndButtonCodeKinds()
    {
        var fields = typeof(PermissionCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .ToList();
        var pageCodes = fields
            .Where(f => f.Name.EndsWith("Page", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var buttonCodes = fields
            .Where(f => !f.Name.EndsWith("Page", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Empty(pageCodes.Intersect(buttonCodes, StringComparer.Ordinal));

        var mismatched = new List<string>();
        foreach (var endpoint in GetAdminEndpoints())
        {
            if (endpoint.Access is not (AdminAccess.Menu or AdminAccess.Button))
                continue;

            var expected = endpoint.Access == AdminAccess.Menu ? pageCodes : buttonCodes;
            var invalid = endpoint.Codes.Except(expected, StringComparer.Ordinal).ToList();
            if (invalid.Count > 0)
                mismatched.Add($"{endpoint.Route} ({endpoint.Access} 未登记或类型错误的编码: {string.Join(", ", invalid)})");
        }

        Assert.True(mismatched.Count == 0, $"以下后台接口权限编码无效：{string.Join("; ", mismatched)}");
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
                var permission = endpoint.Metadata.GetMetadata<PermissionMeta>();
                return new AdminEndpoint(
                    $"{method} {path}",
                    endpoint.Metadata.GetMetadata<ApiMeta>()?.AuthType is null or TokenType.无,
                    permission?.Access,
                    permission?.Codes ?? [],
                    endpoint.Metadata.GetMetadata<SkipBodyLoggingMeta>() != null);
            })
            .Where(x => x.Route.Split(' ')[1].StartsWith("/admin/", StringComparison.Ordinal))
            .ToList();
    }

    private sealed record AdminEndpoint(
        string Route,
        bool IsAnonymous,
        AdminAccess? Access,
        IReadOnlyList<string> Codes,
        bool SkipsBodyLogging)
    {
        /// <summary>
        /// 与鉴权中间件一致：未声明鉴权类型或声明为无需鉴权，且没有接口权限（声明了权限的接口一律要求登录）
        /// </summary>
        public bool IsEffectivelyAnonymous => IsAnonymous && Access == null;
    }
}
