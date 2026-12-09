using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Constants;
using Art.Domain.Enums;

namespace Art.Infra.Framework.Routes;

/// <summary>
/// 路由配置扩展
/// </summary>
public static class RouteExtensions
{
    /// <summary>
    /// 配置 API 分组
    /// </summary>
    public static void ConfigureApiGroups(this WebApplication app)
    {
        var api = app.MapGroup(string.Empty);

        // 应用 API - 需要客户端 Token
        var appGroup = api.MapGroup(ApiGroups.App)
            .WithGroupName(ApiGroups.App)
            .WithMetadata(new ApiMeta { AuthType = TokenType.玩家端 })
            .WithTags("应用");

        // 管理 API - 需要平台端 Token
        var adminGroup = api.MapGroup(ApiGroups.Admin)
            .WithGroupName(ApiGroups.Admin)
            .WithMetadata(new ApiMeta { AuthType = TokenType.平台端 })
            .WithTags("管理");

        // 公共 API - 无需鉴权
        var commonGroup = api.MapGroup(ApiGroups.Common)
            .WithGroupName(ApiGroups.Common)
            .WithTags("公共");

        // 注册应用路由
        var appRouters = app.Services.GetServices<IAppRouterBase>();
        foreach (var router in appRouters)
        {
            router.AddRoutes(appGroup);
        }

        // 注册管理路由
        var adminRouters = app.Services.GetServices<IAdminRouterBase>();
        foreach (var router in adminRouters)
        {
            router.AddRoutes(adminGroup);
        }

        // 注册公共路由
        var commonRouters = app.Services.GetServices<ICommonRouterBase>();
        foreach (var router in commonRouters)
        {
            router.AddRoutes(commonGroup);
        }
    }

    /// <summary>
    /// 设置接口无需鉴权（具体类型重载，优先于 ASP.NET Core 内置泛型 AllowAnonymous）
    /// </summary>
    public static RouteHandlerBuilder AllowAnonymous(this RouteHandlerBuilder builder)
        => builder.WithMetadata(new ApiMeta { AuthType = TokenType.无 });

    /// <summary>
    /// 设置分组无需鉴权（具体类型重载，优先于 ASP.NET Core 内置泛型 AllowAnonymous）
    /// </summary>
    public static RouteGroupBuilder AllowAnonymous(this RouteGroupBuilder builder)
        => builder.WithMetadata(new ApiMeta { AuthType = TokenType.无 });

    /// <summary>
    /// 允许任意已登录的平台端用户访问（同一接口或分组重复声明访问规则时，后者覆盖前者，非组合条件）
    /// </summary>
    public static TBuilder AllowAnyAdmin<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
        => builder.WithMetadata(PermissionMeta.AnyAdmin);

    /// <summary>
    /// 仅允许超级管理员访问（同一接口或分组重复声明访问规则时，后者覆盖前者，非组合条件）
    /// </summary>
    public static TBuilder RequireSuperAdmin<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
        => builder.WithMetadata(PermissionMeta.SuperAdmin);

    /// <summary>
    /// 要求任一页面权限（sys_menu.code；重复声明访问规则时后者覆盖前者，非组合条件）
    /// </summary>
    public static TBuilder RequireMenu<TBuilder>(this TBuilder builder, params string[] codes)
        where TBuilder : IEndpointConventionBuilder
        => builder.WithMetadata(PermissionMeta.Menu(codes));

    /// <summary>
    /// 要求任一按钮权限（sys_permission.code；重复声明访问规则时后者覆盖前者，非组合条件）
    /// </summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, params string[] codes)
        where TBuilder : IEndpointConventionBuilder
        => builder.WithMetadata(PermissionMeta.Button(codes));

    /// <summary>
    /// 不记录请求体和响应体（用于包含密码、令牌等凭据的接口）
    /// </summary>
    public static TBuilder SkipBodyLogging<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.WithMetadata(SkipBodyLoggingMeta.Instance);
    }

    /// <summary>
    /// 成功请求不写请求日志（用于健康检查等高频探针接口），失败仍会记录
    /// </summary>
    public static TBuilder SkipRequestLogging<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.WithMetadata(SkipRequestLoggingMeta.Instance);
    }
}
