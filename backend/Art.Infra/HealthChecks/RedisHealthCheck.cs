using FreeRedis;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Art.Infra.HealthChecks;

/// <summary>
/// Redis 连通性检查
/// </summary>
public sealed class RedisHealthCheck : IHealthCheck
{
    private readonly RedisClient _redis;

    public RedisHealthCheck(RedisClient redis)
    {
        _redis = redis;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // FreeRedis 没有异步 Ping，放到线程池执行，超时取消时不再等待
            await Task.Run(() => _redis.Ping(), cancellationToken).WaitAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "无法连接 Redis", ex);
        }
    }
}
