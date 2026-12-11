using System.Diagnostics;
using Art.Core.Services.Admin.System;
using Art.Domain.Constants;
using Art.Infra.Cache;
using FreeRedis;

namespace Art.Api.Hosting;

/// <summary>
/// 应用启动时在 Redis 分布式锁保护下执行一次内置菜单与权限清单的幂等同步。
/// </summary>
internal sealed class BuiltinMenuSyncHostedService(
    IServiceScopeFactory scopes,
    RedisClient redis,
    ILogger<BuiltinMenuSyncHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timer = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            using var locker = await redis.LockAsync(
                CacheKeys.BuiltinMenuSyncLock,
                TimeSpan.FromSeconds(15),
                TimeSpan.FromSeconds(10));
            if (locker == null)
            {
                logger.LogWarning("获取内置菜单同步锁超时，跳过本次启动同步");
                return;
            }

            await using var scope = scopes.CreateAsyncScope();
            var syncService = scope.ServiceProvider.GetRequiredService<BuiltinMenuSyncService>();
            var result = await syncService.SyncAsync(timeout.Token);

            logger.LogInformation(
                "内置菜单同步完成 ({ElapsedMs} ms)：菜单 +{InsertedMenus}/~{UpdatedMenus}/-{PrunedMenus}，权限 +{InsertedPerms}/~{UpdatedPerms}/-{PrunedPerms}",
                timer.ElapsedMilliseconds,
                result.InsertedMenus,
                result.UpdatedMenus,
                result.PrunedMenus,
                result.InsertedPermissions,
                result.UpdatedPermissions,
                result.PrunedPermissions);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "内置菜单启动同步失败 ({ElapsedMs} ms)，继续启动", timer.ElapsedMilliseconds);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
