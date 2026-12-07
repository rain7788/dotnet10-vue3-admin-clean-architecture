using System.Text.Encodings.Web;
using System.Text.Json;
using Art.Api.Routes.Common;
using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Infra.Data;
using Art.Infra.Extensions;
using Art.Infra.Framework;
using Art.Infra.Framework.Routes;
using Art.Infra.HealthChecks;
using Art.Infra.Logging;
using Art.Tests.TestSupport;
using FreeRedis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Serilog.Events;
using Xunit;

namespace Art.Tests.Framework.Health;

public class HealthCheckTests
{
    [Fact]
    public async Task Database_Reachable_IsHealthy()
    {
        using var db = new TestDatabase();
        var check = new DatabaseHealthCheck(db);

        var result = await check.CheckHealthAsync(ContextFor("mysql", check));

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task Database_Unreachable_IsUnhealthy()
    {
        var check = new DatabaseHealthCheck(new ThrowingContextFactory());

        var result = await check.CheckHealthAsync(ContextFor("mysql", check));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("无法连接数据库", result.Description);
    }

    [Fact]
    public async Task Redis_Unreachable_IsUnhealthy()
    {
        using var redis = new RedisClient("127.0.0.1:1,connectTimeout=200,retry=0");
        var check = new RedisHealthCheck(redis);

        var result = await check.CheckHealthAsync(ContextFor("redis", check));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public void Ready_AnyUnhealthy_Returns503WithoutExceptionDetails()
    {
        var report = Report(
            ("mysql", HealthStatus.Healthy, null, null),
            ("redis", HealthStatus.Unhealthy, "无法连接 Redis", new InvalidOperationException("password=secret")));

        var result = HealthRouter.ToResult(report);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, ((IStatusCodeHttpResult)result).StatusCode);
        var json = JsonSerializer.Serialize(((IValueHttpResult)result).Value,
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Assert.Contains("无法连接 Redis", json);
        Assert.DoesNotContain("secret", json);
    }

    [Fact]
    public void Ready_AllHealthy_Returns200()
    {
        var report = Report(("mysql", HealthStatus.Healthy, null, null), ("redis", HealthStatus.Healthy, null, null));

        var result = HealthRouter.ToResult(report);

        Assert.Equal(StatusCodes.Status200OK, ((IStatusCodeHttpResult)result).StatusCode);
    }

    [Fact]
    public void HealthRoutes_AreAnonymousAndSkipRequestLogging()
    {
        var endpoints = GetEndpoints()
            .Where(x => x.RoutePattern.RawText!.TrimStart('/').StartsWith("common/health", StringComparison.Ordinal))
            .ToDictionary(x => "/" + x.RoutePattern.RawText!.TrimStart('/').TrimEnd('/'));

        Assert.Contains("/common/health/live", endpoints.Keys);
        Assert.Contains("/common/health/ready", endpoints.Keys);
        Assert.All(endpoints.Values, endpoint =>
        {
            var authType = endpoint.Metadata.GetMetadata<ApiMeta>()?.AuthType;
            Assert.True(authType is null or TokenType.无, $"{endpoint.RoutePattern.RawText} 不应要求登录");
            Assert.NotNull(endpoint.Metadata.GetMetadata<SkipRequestLoggingMeta>());
        });
    }

    [Theory]
    [InlineData(true, 200, false, LogEventLevel.Verbose)]
    [InlineData(true, 503, false, LogEventLevel.Error)]
    [InlineData(true, 200, true, LogEventLevel.Error)]
    [InlineData(false, 200, false, LogEventLevel.Information)]
    [InlineData(false, 500, false, LogEventLevel.Error)]
    public void RequestLogLevel_SkipsOnlySuccessfulProbeRequests(bool skipLogging, int statusCode, bool throws, LogEventLevel expected)
    {
        var context = new DefaultHttpContext();
        context.Response.StatusCode = statusCode;
        var metadata = skipLogging ? new EndpointMetadataCollection(SkipRequestLoggingMeta.Instance) : EndpointMetadataCollection.Empty;
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, metadata, "test"));

        var level = RequestLogLevel.Resolve(context, 1, throws ? new InvalidOperationException() : null);

        Assert.Equal(expected, level);
    }

    private static HealthCheckContext ContextFor(string name, IHealthCheck check)
        => new() { Registration = new HealthCheckRegistration(name, check, HealthStatus.Unhealthy, null) };

    private static HealthReport Report(params (string Name, HealthStatus Status, string? Description, Exception? Exception)[] entries)
        => new(entries.ToDictionary(
            x => x.Name,
            x => new HealthReportEntry(x.Status, x.Description, TimeSpan.Zero, x.Exception, null)), TimeSpan.Zero);

    private static List<RouteEndpoint> GetEndpoints()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Services.AutoDependencyInjection(typeof(SysUserService).Assembly, typeof(ServiceAttribute).Assembly);
        builder.Services.AddApiRouters(typeof(HealthRouter).Assembly);
        var app = builder.Build();
        app.ConfigureApiGroups();

        return ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();
    }

    private sealed class ThrowingContextFactory : IDbContextFactory<ArtDbContext>
    {
        public ArtDbContext CreateDbContext() => throw new InvalidOperationException("Unable to connect to any of the specified MySQL hosts.");
    }
}
