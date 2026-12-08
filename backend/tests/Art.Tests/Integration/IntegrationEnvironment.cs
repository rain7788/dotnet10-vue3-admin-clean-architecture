using Art.Infra.Common;
using Art.Infra.Data;
using RedisClient = FreeRedis.RedisClient;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Art.Tests.Integration;

/// <summary>
/// 集成测试依赖的外部服务
/// </summary>
[Flags]
public enum IntegrationDependency
{
    MySql = 1,
    Redis = 2,
    Api = 4
}

/// <summary>
/// 集成测试环境：连接信息由环境变量提供，未配置时对应测试自动跳过。
/// backend/tests/docker-compose.integration.yml 会在容器内启动全部依赖并设置这些变量。
/// </summary>
public static class IntegrationEnvironment
{
    public const string MySqlVariable = "ART_IT_MYSQL";
    public const string RedisVariable = "ART_IT_REDIS";
    public const string ApiVariable = "ART_IT_API";

    static IntegrationEnvironment()
    {
        // 测试进程直接创建实体时需要雪花 ID；与 TestDatabase 使用同一个 WorkerId
        SnowflakeIdGenerator.Initialize(1);
    }

    public static string? MySql => Environment.GetEnvironmentVariable(MySqlVariable);
    public static string? Redis => Environment.GetEnvironmentVariable(RedisVariable);
    public static string? Api => Environment.GetEnvironmentVariable(ApiVariable);

    public static IReadOnlyList<string> Missing(IntegrationDependency dependencies)
    {
        var missing = new List<string>();
        if (dependencies.HasFlag(IntegrationDependency.MySql) && string.IsNullOrWhiteSpace(MySql))
            missing.Add(MySqlVariable);
        if (dependencies.HasFlag(IntegrationDependency.Redis) && string.IsNullOrWhiteSpace(Redis))
            missing.Add(RedisVariable);
        if (dependencies.HasFlag(IntegrationDependency.Api) && string.IsNullOrWhiteSpace(Api))
            missing.Add(ApiVariable);
        return missing;
    }

    /// <summary>
    /// 与 Program.cs 相同的 MySQL 配置（Pomelo + snake_case）
    /// </summary>
    public static ArtDbContext CreateMySqlContext(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<ArtDbContext>()
            .UseMySql(MySql, new MySqlServerVersion(new Version(8, 0, 0)))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(interceptors)
            .Options,
        new HttpContextAccessor());

    public static RedisClient CreateRedis() => new(Redis!);
}

/// <summary>
/// 依赖真实外部服务的测试：归类为 Category=Integration，缺少连接信息时跳过
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute(IntegrationDependency dependencies)
    {
        var missing = IntegrationEnvironment.Missing(dependencies);
        if (missing.Count > 0)
            Skip = $"未配置 {string.Join("、", missing)}，跳过集成测试（运行方式见 backend/tests/docker-compose.integration.yml）";
    }
}
