using Art.Domain.Constants;
using Art.Infra.Framework.Routes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Art.Api.Routes.Common;

/// <summary>
/// 健康检查路由（探针高频访问，成功请求不写请求日志）
/// </summary>
public class HealthRouter : ICommonRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var health = group.MapGroup("health")
            .WithGroupName(ApiGroups.Common)
            .WithTags("健康检查")
            .SkipRequestLogging();

        health.MapGet("", () => Results.Ok(new { status = "healthy", time = DateTime.Now }))
            .WithSummary("健康检查");

        health.MapGet("ping", () => "pong")
            .WithSummary("Ping");

        health.MapGet("live", () => Results.Ok(new { status = nameof(HealthStatus.Healthy) }))
            .WithSummary("存活检查（不检查外部依赖，用于 livenessProbe）");

        health.MapGet("ready", async ([FromServices] HealthCheckService healthChecks, CancellationToken cancel) =>
                ToResult(await healthChecks.CheckHealthAsync(cancel)))
            .WithSummary("就绪检查（MySQL、Redis，用于 readinessProbe）");
    }

    /// <summary>
    /// 任一依赖不可用时返回 503，只输出状态，不输出异常详情
    /// </summary>
    internal static IResult ToResult(HealthReport report)
    {
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(
                x => x.Key,
                x => new { status = x.Value.Status.ToString(), description = x.Value.Description })
        };

        return report.Status == HealthStatus.Unhealthy
            ? Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable)
            : Results.Ok(body);
    }
}
