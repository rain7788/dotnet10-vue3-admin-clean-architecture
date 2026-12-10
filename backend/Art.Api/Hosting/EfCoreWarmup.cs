using System.Diagnostics;
using Art.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Art.Api.Hosting;

/// <summary>
/// 启动时通过请求使用的 DbContext 池执行一次只读查询，预热模型和查询管道。
/// </summary>
internal sealed class EfCoreWarmup(IServiceScopeFactory scopes, ILogger<EfCoreWarmup> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timer = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ArtDbContext>();
            _ = db.Model;
            var modelMs = timer.ElapsedMilliseconds;
            await db.SysMenu.OrderBy(menu => menu.Id)
                .Select(menu => menu.Id)
                .FirstOrDefaultAsync(timeout.Token);
            logger.LogInformation("EF Core 预热完成，模型初始化 {ModelMs} ms，总耗时 {TotalMs} ms",
                modelMs, timer.ElapsedMilliseconds);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "EF Core 预热失败，耗时 {TotalMs} ms，继续启动", timer.ElapsedMilliseconds);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
