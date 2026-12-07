using Art.Core.Shared;
using Art.Domain.Enums;
using Art.Infra.Common;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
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
}
