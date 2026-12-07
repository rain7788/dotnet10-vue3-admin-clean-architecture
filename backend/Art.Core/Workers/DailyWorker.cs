using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Art.Infra.Data;
using Art.Infra.Framework;
using Art.Infra.Logging;

namespace Art.Core.Workers;

/// <summary>
/// 每日任务 Worker
/// </summary>
[TaskWorker]
public class DailyWorker
{
    private readonly IDbContextFactory<ArtDbContext> _contextFactory;
    private readonly ILogger<DailyWorker> _logger;

    public DailyWorker(
        IDbContextFactory<ArtDbContext> contextFactory,
        ILogger<DailyWorker> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    /// <summary>
    /// 清理日志，删除过期的日志分表
    /// </summary>
    public async Task ClearLogs(CancellationToken cancel)
    {
        try
        {
            cancel.ThrowIfCancellationRequested();
            using var context = _contextFactory.CreateDbContext();
            var connectionString = context.Database.GetConnectionString();

            if (string.IsNullOrEmpty(connectionString))
            {
                _logger.LogError("清理日志失败：无法获取数据库连接字符串");
                return;
            }

            var tableManager = new DailyLogTableManager(connectionString);

            // 删除 30 天前的日志表
            await tableManager.DropOldTablesAsync(30);

            _logger.LogInformation("日志清理完成，已删除 30 天前的日志表");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "清理日志失败");
        }
    }

    /// <summary>
    /// 清理过期令牌：删除过期超过保留期的 AccessToken 和 RefreshToken
    /// </summary>
    public async Task ClearExpiredTokens(CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        await using var context = await _contextFactory.CreateDbContextAsync(cancel);

        // 保留 7 天内过期的令牌，便于排查会话问题
        var threshold = DateTime.Now.AddDays(-7);
        var accessDeleted = await context.TokenAccess
            .Where(x => x.ExpirationTime < threshold)
            .ExecuteDeleteAsync(cancel);
        var refreshDeleted = await context.TokenRefresh
            .Where(x => x.ExpirationTime < threshold)
            .ExecuteDeleteAsync(cancel);

        _logger.LogInformation("过期令牌清理完成：AccessToken {AccessDeleted} 条，RefreshToken {RefreshDeleted} 条", accessDeleted, refreshDeleted);
    }

    /// <summary>
    /// 测试任务：用于验证优雅退出
    /// </summary>
    public async Task TestGracefulShutdown(CancellationToken cancel)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), cancel);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("测试任务被取消（优雅退出）");
        }
    }
}
