using Art.Core.Shared;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Common;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Art.Tests.Integration.IntegrationEnvironment;

namespace Art.Tests.Integration;

/// <summary>
/// 会话吊销与刷新在真实 MySQL（InnoDB 行锁、独立连接）下的并发行为
/// </summary>
[Trait("Category", "Integration")]
public class MySqlSessionTests
{
    private readonly InMemoryAuthCache _cache = new();

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task RefreshThatReadTokenBeforeLogout_CannotRotateAfterLogout()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user.Id);

        var logoutBeforeRotate = new OnceBeforeTransaction(async () =>
        {
            await using var context = CreateMySqlContext();
            await new TokenService(context, _cache).RevokeSessionAsync(issued.Token);
        });

        TokenInfo? refreshed;
        await using (var context = CreateMySqlContext(logoutBeforeRotate))
            refreshed = await new TokenService(context, _cache).RefreshTokenAsync(issued.RefreshToken);

        Assert.True(logoutBeforeRotate.Fired);
        Assert.Null(refreshed);
        await using var verify = CreateMySqlContext();
        var refreshRow = await verify.TokenRefresh.SingleAsync(x => x.UserId == user.Id);
        Assert.Equal($"revoked:{refreshRow.Id}", refreshRow.Token);
        Assert.Equal((0, 0), await CountUsableAsync(user.Id));
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task LogoutInterleavedWithRefresh_LeavesNoUsableToken()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user.Id);

        var refreshMidLogout = new OnceAfterUpdate(async () =>
        {
            await using var context = CreateMySqlContext();
            await new TokenService(context, _cache).RefreshTokenAsync(issued.RefreshToken);
        });

        await using (var context = CreateMySqlContext(refreshMidLogout))
            await new TokenService(context, _cache).RevokeSessionAsync(issued.Token);

        Assert.True(refreshMidLogout.Fired);
        Assert.Equal((0, 0), await CountUsableAsync(user.Id));
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task ConcurrentLogoutAndRefresh_NeverLeaveUsableTokens()
    {
        // 两个独立连接同时发起退出和刷新，随机错开几毫秒，覆盖各种交错顺序
        const int rounds = 200;
        var random = new Random(20261208);
        var leaked = new List<int>();

        for (var round = 0; round < rounds; round++)
        {
            var user = await AddUserAsync();
            var issued = await IssueAsync(user.Id);
            var refreshDelay = random.Next(0, 4);
            var logoutDelay = random.Next(0, 4);
            using var start = new ManualResetEventSlim();

            var refresh = Task.Run(async () =>
            {
                await using var context = CreateMySqlContext();
                await context.Database.OpenConnectionAsync();
                start.Wait();
                await Task.Delay(refreshDelay);
                await new TokenService(context, _cache).RefreshTokenAsync(issued.RefreshToken);
            });
            var logout = Task.Run(async () =>
            {
                await using var context = CreateMySqlContext();
                await context.Database.OpenConnectionAsync();
                start.Wait();
                await Task.Delay(logoutDelay);
                await new TokenService(context, _cache).RevokeSessionAsync(issued.Token);
            });

            start.Set();
            await Task.WhenAll(refresh, logout);

            if (await CountUsableAsync(user.Id) != (0, 0))
                leaked.Add(round);
        }

        Assert.True(leaked.Count == 0, $"{leaked.Count}/{rounds} 轮退出后仍有可用 Token");
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task RevokeUserSessions_InsideTransaction_RevokesEverything()
    {
        var user = await AddUserAsync();
        await IssueAsync(user.Id);
        await IssueAsync(user.Id);

        // 禁用用户、重置密码时在业务事务内吊销会话
        await using (var context = CreateMySqlContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await new TokenService(context, _cache).RevokeUserSessionsAsync(user.Id, TokenType.平台端);
            await transaction.CommitAsync();
        }

        Assert.Equal((0, 0), await CountUsableAsync(user.Id));
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task ChangePasswordTransaction_AlsoRevokesCacheOfTokenRefreshedAfterSnapshot()
    {
        var user = await AddUserAsync();
        var current = await IssueAsync(user.Id);
        var otherDevice = await IssueAsync(user.Id);
        TokenInfo? refreshed = null;

        // 改密事务已读取当前会话（建立可重复读快照）、尚未吊销时，另一台设备完成一次刷新
        var refreshAfterSnapshot = new OnceBeforeWrite(async () =>
        {
            await using var context = CreateMySqlContext();
            refreshed = await new TokenService(context, _cache).RefreshTokenAsync(otherDevice.RefreshToken);
        });

        await using (var context = CreateMySqlContext(refreshAfterSnapshot))
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await new TokenService(context, _cache).RevokeUserSessionsAsync(user.Id, TokenType.平台端, current.Token);
            await transaction.CommitAsync();
        }

        Assert.True(refreshAfterSnapshot.Fired);
        Assert.NotNull(refreshed);
        // 快照之后签发的 AccessToken 不仅在数据库中失效，也要写入撤销标记、清除缓存
        Assert.True(_cache.IsRevoked(TokenHelper.Hash(refreshed.Token)));
        Assert.False(_cache.IsRevoked(TokenHelper.Hash(current.Token)));
        Assert.Equal((1, 1), await CountUsableAsync(user.Id));
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task ExpiredAccessToken_LogoutByRefreshToken()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user.Id);
        await using (var context = CreateMySqlContext())
            await context.TokenAccess.Where(x => x.UserId == user.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpirationTime, DateTime.Now.AddMinutes(-1)));

        await using (var context = CreateMySqlContext())
            await new TokenService(context, _cache).RevokeSessionAsync(issued.Token, issued.RefreshToken);

        Assert.Equal((0, 0), await CountUsableAsync(user.Id));
    }

    private static async Task<SysUser> AddUserAsync()
    {
        await using var context = CreateMySqlContext();
        var user = new SysUser { Username = $"it_{Guid.NewGuid():N}"[..20], Password = "unused", Status = ActiveStatus.正常 };
        context.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<TokenInfo> IssueAsync(long userId)
    {
        await using var context = CreateMySqlContext();
        return await new TokenService(context, _cache).CreateTokenAsync(userId, TokenType.平台端);
    }

    private static async Task<(int Access, int Refresh)> CountUsableAsync(long userId)
    {
        await using var context = CreateMySqlContext();
        var now = DateTime.Now;
        return (await context.TokenAccess.CountAsync(x => x.UserId == userId && x.ExpirationTime > now),
            await context.TokenRefresh.CountAsync(x => x.UserId == userId && x.ExpirationTime > now));
    }
}
