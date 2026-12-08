using System.Data.Common;
using Art.Core.Shared;
using Art.Domain.Enums;
using Art.Infra.Common;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Art.Tests.Services.Shared;

public class TokenServiceTests
{
    [Fact]
    public async Task IssuedTokens_AreStoredAsHashesOnly()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        await using var context = db.CreateDbContext();

        var issued = await new TokenService(context, new InMemoryAuthCache()).CreateTokenAsync(user.Id, TokenType.平台端);

        var access = await context.TokenAccess.SingleAsync();
        var refresh = await context.TokenRefresh.SingleAsync();
        Assert.Equal(TokenHelper.Hash(issued.Token), access.Token);
        Assert.Equal(TokenHelper.Hash(issued.RefreshToken), refresh.Token);
        Assert.NotEqual(issued.Token, access.Token);
        Assert.True(access.Token.Length <= 50);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndOldRefreshTokenCannotBeReused()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        string firstRefresh;
        await using (var context = db.CreateDbContext())
            firstRefresh = (await new TokenService(context, cache).CreateTokenAsync(user.Id, TokenType.平台端)).RefreshToken;

        TokenInfo? rotated;
        await using (var context = db.CreateDbContext())
            rotated = await new TokenService(context, cache).RefreshTokenAsync(firstRefresh);

        await using (var context = db.CreateDbContext())
        {
            var tokens = new TokenService(context, cache);
            Assert.NotNull(rotated);
            Assert.NotEqual(firstRefresh, rotated.RefreshToken);
            Assert.Null(await tokens.RefreshTokenAsync(firstRefresh));
            Assert.NotNull(await tokens.RefreshTokenAsync(rotated.RefreshToken));
        }
    }

    [Fact]
    public async Task Refresh_IsRejected_ForDisabledUser()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        await using var context = db.CreateDbContext();
        var tokens = new TokenService(context, cache);
        var issued = await tokens.CreateTokenAsync(user.Id, TokenType.平台端);

        await context.SysUser.Where(x => x.Id == user.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(u => u.Status, ActiveStatus.不可用));

        Assert.Null(await tokens.RefreshTokenAsync(issued.RefreshToken));
    }

    [Fact]
    public async Task Refresh_ThatReadTokenBeforeLogout_CannotRotateAfterLogout()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        var issued = await IssueAsync(db, cache, user.Id);

        // 刷新已读到有效的 RefreshToken、尚未执行条件更新时，退出登录完整执行
        var logoutBeforeRotate = new BeforeTransaction(async () =>
        {
            await using var context = db.CreateDbContext();
            await new TokenService(context, cache).RevokeSessionAsync(issued.Token);
        });

        TokenInfo? refreshed;
        await using (var context = db.CreateDbContext(logoutBeforeRotate))
            refreshed = await new TokenService(context, cache).RefreshTokenAsync(issued.RefreshToken);

        Assert.True(logoutBeforeRotate.Fired);
        Assert.Null(refreshed);
        await AssertNoUsableTokensAsync(db);
    }

    [Fact]
    public async Task Refresh_ThatReadTokenBeforeSessionsRevoked_CannotRotate()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        var issued = await IssueAsync(db, cache, user.Id);

        var revokeBeforeRotate = new BeforeTransaction(async () =>
        {
            await using var context = db.CreateDbContext();
            await new TokenService(context, cache).RevokeUserSessionsAsync(user.Id, TokenType.平台端);
        });

        TokenInfo? refreshed;
        await using (var context = db.CreateDbContext(revokeBeforeRotate))
            refreshed = await new TokenService(context, cache).RefreshTokenAsync(issued.RefreshToken);

        Assert.True(revokeBeforeRotate.Fired);
        Assert.Null(refreshed);
        await AssertNoUsableTokensAsync(db);
    }

    [Fact]
    public async Task Logout_InterleavedWithRefresh_LeavesNoUsableToken()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        var issued = await IssueAsync(db, cache, user.Id);

        // 退出登录执行第一条更新语句后，插入一次并发刷新
        var refreshMidLogout = new AfterFirstUpdate(async () =>
        {
            await using var context = db.CreateDbContext();
            await new TokenService(context, cache).RefreshTokenAsync(issued.RefreshToken);
        });

        await using (var context = db.CreateDbContext(refreshMidLogout))
            await new TokenService(context, cache).RevokeSessionAsync(issued.Token);

        Assert.True(refreshMidLogout.Fired);
        await AssertNoUsableTokensAsync(db);
    }

    private static async Task<TokenInfo> IssueAsync(TestDatabase db, InMemoryAuthCache cache, long userId)
    {
        await using var context = db.CreateDbContext();
        return await new TokenService(context, cache).CreateTokenAsync(userId, TokenType.平台端);
    }

    private static async Task AssertNoUsableTokensAsync(TestDatabase db)
    {
        await using var verify = db.CreateDbContext();
        var now = DateTime.Now;
        Assert.False(await verify.TokenAccess.AnyAsync(x => x.ExpirationTime > now));
        Assert.False(await verify.TokenRefresh.AnyAsync(x => x.ExpirationTime > now));
    }

    /// <summary>
    /// 在第一次开启事务前执行一次回调
    /// </summary>
    private sealed class BeforeTransaction(Func<Task> callback) : DbTransactionInterceptor
    {
        public bool Fired { get; private set; }

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (!Fired)
            {
                Fired = true;
                await callback();
            }

            return result;
        }
    }

    /// <summary>
    /// 在第一条 UPDATE 语句执行后执行一次回调
    /// </summary>
    private sealed class AfterFirstUpdate(Func<Task> callback) : DbCommandInterceptor
    {
        public bool Fired { get; private set; }

        public override async ValueTask<int> NonQueryExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (!Fired && command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase))
            {
                Fired = true;
                await callback();
            }

            return result;
        }
    }
}
