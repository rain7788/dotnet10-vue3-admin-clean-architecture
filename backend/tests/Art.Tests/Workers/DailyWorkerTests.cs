using Art.Core.Workers;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Art.Tests.Workers;

public class DailyWorkerTests
{
    [Fact]
    public async Task ClearExpiredTokens_RemovesOnlyTokensExpiredBeyondRetention()
    {
        using var db = new TestDatabase();
        await using (var context = db.CreateDbContext())
        {
            var oldRefresh = NewRefresh(DateTime.Now.AddDays(-30));
            var recentRefresh = NewRefresh(DateTime.Now.AddDays(-1));
            var activeRefresh = NewRefresh(DateTime.Now.AddDays(30));
            context.AddRange(oldRefresh, recentRefresh, activeRefresh);
            context.Add(NewAccess(oldRefresh, DateTime.Now.AddDays(-30)));
            context.Add(NewAccess(activeRefresh, DateTime.Now.AddHours(1)));
            await context.SaveChangesAsync();
        }

        await new DailyWorker(db, NullLogger<DailyWorker>.Instance).ClearExpiredTokens(CancellationToken.None);

        await using var verify = db.CreateDbContext();
        Assert.Equal(2, await verify.TokenRefresh.CountAsync());
        Assert.Equal(1, await verify.TokenAccess.CountAsync());
    }

    private static TokenRefresh NewRefresh(DateTime expiration) => new()
    {
        UserId = 1,
        Type = TokenType.平台端,
        Token = Guid.NewGuid().ToString("N"),
        ExpirationTime = expiration
    };

    private static TokenAccess NewAccess(TokenRefresh refresh, DateTime expiration) => new()
    {
        UserId = 1,
        Type = TokenType.平台端,
        Token = Guid.NewGuid().ToString("N"),
        ExpirationTime = expiration,
        TokenRefresh = refresh
    };
}
